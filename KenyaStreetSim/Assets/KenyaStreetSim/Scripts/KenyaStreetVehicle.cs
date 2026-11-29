using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim
{
    /// <summary>
    /// ETS2 + BUSSID Pro Tuned Kenyan Long-Distance Coach Controller (Scania MF 1200 & MAN Lion's Coach):
    /// - Real 8-Speed + Reverse + Neutral Gearbox with Automatic OR Manual Mode (Shift 1–8, R, N on keyboard or on-screen!)
    /// - Responsive steering, nimble lively diesel torque & progressive gradual pneumatic air-brakes with pressure release hiss!
    /// - 3-Stage Headlights (OFF -> DIM -> FULL BEAM) + Momentary PASS LIGHT High-Beam Flash!
    /// - Working Bright HDR Brake Lights + real red rear tarmac brake glow lights!
    /// - Functional Plush Air-Ride Bus Suspension Springs (tuned WheelColliders + dynamic chassis pitch/roll/squat/boarding rock!)
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class KenyaStreetVehicle : MonoBehaviour
    {
        [System.Serializable]
        public class WheelEntry
        {
            public WheelCollider collider;
            public Transform visualMesh;
            public bool isSteer;
            public bool isDrive;
            public bool isLeft;
        }

        public enum VehicleJobRole
        {
            BusPassenger,
            PolicePatrol,
            CargoParcel
        }

        [Header("Vehicle Identity")]
        public string displayName = "Scania MF 1200 (KDK 057M)";
        public string plateNumber = "KDK 057M";
        public bool isCoach = true;
        public VehicleJobRole jobRole = VehicleJobRole.BusPassenger;

        public bool IsPoliceSirenActive
        {
            get
            {
                if (policeEmergency == null) policeEmergency = GetComponent<KenyaPoliceEmergencySystem>();
                return policeEmergency != null && policeEmergency.SirenActive;
            }
        }
        private KenyaPoliceEmergencySystem policeEmergency;

        [Header("Powertrain & Nimble Handling")]
        public float motorTorque = 4200f;
        public float reverseTorque = 2400f;
        public float brakeTorque = 6200f;
        public float handbrakeTorque = 9200f;
        public float maxSteerAngle = 36f;
        public float highSpeedSteerAngle = 16f;
        public float maxSpeedKmh = 122f;
        public float antiRollStiffness = 7800f;
        public Vector3 centerOfMassOffset = new Vector3(0f, -0.58f, 0.15f);

        [Header("References")]
        public WheelEntry[] wheels;
        public Transform cockpitCameraAnchor;
        public Transform bumperCameraAnchor;
        public Transform axleCameraAnchor;
        public Transform steeringWheelVisual;
        public Vector3 steeringWheelSpinAxis = Vector3.forward;
        public Renderer[] brakeLightRenderers;
        public Renderer[] headlightRenderers;
        public Light[] headlightSpots;
        public Renderer[] leftIndicatorRenderers;
        public Renderer[] rightIndicatorRenderers;
        public Light[] leftIndicatorLights;
        public Light[] rightIndicatorLights;
        public Renderer[] reverseLightRenderers;
        public Light reverseLightPoint;

        public Rigidbody Rb { get; private set; }
        public float SpeedKmh { get; private set; }
        public float ForwardSpeedMs { get; private set; }
        public bool IsReversingActive => (IsManualTransmission && CurrentGear == -1) || wantsReverseFromStop || ForwardSpeedMs < -0.35f;
        public float EngineRpm { get; private set; } = 650f;
        public float RpmNormalized => EngineRunning ? Mathf.InverseLerp(620f, 2450f, EngineRpm) : Mathf.InverseLerp(0f, 2450f, EngineRpm);
        public string GearLabel { get; private set; } = "N";
        public float ThrottleInput { get; private set; }
        public float SteerInput { get; private set; }
        public bool IsBraking { get; private set; }
        public float BrakePressure01 { get; private set; }
        public float FuelPedal01 { get; private set; }
        public float ExternalFuelPedal01 { get; private set; }
        public float ExternalBrakePedal01 { get; private set; }
        public bool ParkingBrakeOn { get; private set; }
        public float AirPressureBar { get; private set; } = 8.4f;

        // Real Bus Engine Ignition Switch ON / OFF ([U] key or HUD ENGINE button!)
        public bool EngineRunning { get; private set; } = true;
        public bool IsCranking { get; private set; }
        private float engineCrankTimer;
        private float engineOffRemindCooldown;
        public string EngineStatusLabel => IsCranking ? "CRANKING..." : (EngineRunning ? "ENGINE: ON" : "ENGINE: OFF");

        // 8-Speed + Reverse + Neutral Transmission (AUTO or Real Sequential MANUAL via [M] UP / [N] DOWN!)
        public bool IsManualTransmission { get; private set; }
        public int CurrentGear { get; private set; } = 1; // -1 = R, 0 = N, 1..8 = Forward Gears 1..8!
        public string TransmissionLabel => IsManualTransmission ? "MANUAL" : "AUTO";

        // 3-Stage Headlights (0 = OFF, 1 = DIM/LOW, 2 = FULL/HIGH) + Momentary PASS Flash!
        public int HeadlightMode { get; private set; }
        public bool HeadlightsOn => HeadlightMode > 0 || PassFlashActive;
        public bool PassFlashActive => passFlashTimer > 0f;
        public string HeadlightModeLabel => PassFlashActive ? "PASS!" : (HeadlightMode == 2 ? "FULL" : (HeadlightMode == 1 ? "DIM" : "OFF"));

        public bool LeftSignalOn { get; private set; }
        public bool RightSignalOn { get; private set; }
        public bool HazardsOn { get; private set; }
        public bool BlinkPhaseOn { get; private set; }

        public bool CruiseControlOn { get; private set; }
        public float CruiseTargetKmh { get; private set; } = 80f;
        public int RetarderStage { get; private set; }

        // Real 8-Speed Scania Opticruise Gear Speed Limits (km/h) & Torque Multipliers!
        private static readonly float[] GearMaxKmh   = { 0f, 19f, 32f, 46f, 62f, 79f, 96f, 112f, 128f };
        private static readonly float[] GearMinKmh   = { 0f,  0f, 10f, 22f, 36f, 50f, 66f,  82f,  96f };
        private static readonly float[] GearTorqueM  = { 0f, 2.35f, 1.92f, 1.58f, 1.32f, 1.12f, 0.96f, 0.84f, 0.74f };

        private float baseMotorTorque;
        private float baseBrakeTorque;
        private float baseFuelBurnPerKm;
        private bool savedBaseSpecs;

        [Header("Diesel Fuel System")]
        [Range(0f, 1f)] public float fuelNormalized = 0.88f;
        public float fuelBurnPerKm = 0.045f;
        public float FuelPercent => Mathf.Round(Mathf.Clamp01(fuelNormalized) * 100f);
        public float EstimatedRangeKm => Mathf.Round(Mathf.Clamp01(fuelNormalized) / Mathf.Max(0.005f, fuelBurnPerKm) * 16f);

        private float currentSteerAngle;
        private float smoothedSteerInput;
        private float smoothedThrottleInput;
        private float prevBrakePressure;
        private bool wasBrakingPedal;
        private float peakBrakeInPress;
        private bool brakeToStopLatched;
        private bool wantsReverseFromStop;
        private float lastCollisionTime = -10f;
        private float blinkTimer;
        private float passFlashTimer;
        private float shiftCutTimer;
        private float prevSpeedKmh;
        private int lastAutoGear = 1;
        private Quaternion steeringWheelRestRot = Quaternion.identity;
        private bool hasSteerRest;
        private MaterialPropertyBlock lightMpb;
        private Light[] brakeGlowLights;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            Rb = GetComponent<Rigidbody>();
            Rb.centerOfMass = centerOfMassOffset;
            Rb.interpolation = RigidbodyInterpolation.Interpolate;
            Rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            lightMpb = new MaterialPropertyBlock();
            policeEmergency = GetComponent<KenyaPoliceEmergencySystem>();
            if (plateNumber == "KCP 380D" || (displayName != null && displayName.IndexOf("Police", System.StringComparison.OrdinalIgnoreCase) >= 0))
                jobRole = VehicleJobRole.PolicePatrol;
            else if (isCoach)
                jobRole = VehicleJobRole.BusPassenger;
            else
                jobRole = VehicleJobRole.CargoParcel;

            // Boost nimble highway specs if prefab serialized old heavier values
            motorTorque = Mathf.Max(motorTorque, 4200f);
            maxSpeedKmh = Mathf.Max(maxSpeedKmh, 120f);
            maxSteerAngle = Mathf.Max(maxSteerAngle, 36f);
            highSpeedSteerAngle = Mathf.Max(highSpeedSteerAngle, 16f);

            ConfigureFunctionalAirRideSprings();
            DiscoverAndEnsureBrakeLights();
            EnsureEmissionKeywordsEnabled();
            SetHeadlightMode(0, silent: true);
            UpdateIndicatorsVisual();
            UpdateBrakeLights();
        }

        private void EnsureEmissionKeywordsEnabled()
        {
            EnableEmissionOnArray(headlightRenderers);
            EnableEmissionOnArray(brakeLightRenderers);
            EnableEmissionOnArray(leftIndicatorRenderers);
            EnableEmissionOnArray(rightIndicatorRenderers);
            EnableEmissionOnArray(reverseLightRenderers);
        }

        private static bool IsStockLampMaterialSlot(string matName)
        {
            if (string.IsNullOrEmpty(matName)) return false;
            string ml = matName.ToLowerInvariant();
            return ml.Contains("headlight") || ml.Contains("foglight") || ml.Contains("taillight") ||
                   ml.Contains("brake") || ml.Contains("hatchlight") || ml.Contains("indicator") ||
                   ml.Contains("m_orange") || ml.Contains("bulb") || ml.Contains("led") ||
                   ml.Contains("lamp") || ml.Contains("reverse") || ml.Contains("drl");
        }

        private static void EnableEmissionOnArray(Renderer[] list)
        {
            if (list == null) return;
            for (int i = 0; i < list.Length; i++)
            {
                var r = list[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null) continue;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null) continue;
                    if (mats.Length == 1 || IsStockLampMaterialSlot(mats[m].name))
                        mats[m].EnableKeyword("_EMISSION");
                }
            }
        }

        private static bool IsInsideCockpitRig(Transform t)
        {
            var cur = t;
            while (cur != null)
            {
                if (cur.name == "Ets2PanoramicCockpitRig" || cur.name == "ModCockpitDashboardRig") return true;
                cur = cur.parent;
            }
            return false;
        }

        private void ConfigureFunctionalAirRideSprings()
        {
            if (wheels == null || wheels.Length == 0 || Rb == null) return;
            // Balanced plush real Kenyan coach air-ride springs:
            // Computes exact static load per wheel so static sag sits cleanly at 50% travel (never bottoms out on braking!).
            float perWheelMass = Rb.mass / Mathf.Max(4f, wheels.Length);
            float perWheelWeightN = perWheelMass * 9.81f;
            for (int i = 0; i < wheels.Length; i++)
            {
                var wc = wheels[i]?.collider;
                if (wc == null) continue;
                float suspDist = Mathf.Clamp(wc.suspensionDistance > 0.05f ? wc.suspensionDistance : 0.24f, 0.22f, 0.28f);
                wc.suspensionDistance = suspDist;
                float balancedSpring = Mathf.Max(48000f, perWheelWeightN / (suspDist * 0.45f));
                float balancedDamper = balancedSpring * 0.115f;
                var js = wc.suspensionSpring;
                js.spring = balancedSpring;
                js.damper = balancedDamper;
                js.targetPosition = 0.50f;
                wc.suspensionSpring = js;

                // Crisp grippy radial coach tires + ultra-low bearing damping so bus coasts smoothly when releasing gas!
                wc.wheelDampingRate = 0.04f;
                var sf = wc.sidewaysFriction;
                sf.stiffness = Mathf.Max(sf.stiffness, 1.65f);
                wc.sidewaysFriction = sf;

                var ff = wc.forwardFriction;
                ff.stiffness = Mathf.Max(ff.stiffness, 1.55f);
                wc.forwardFriction = ff;
            }
        }

        private void DiscoverAndEnsureBrakeLights()
        {
            var found = new List<Renderer>();
            if (brakeLightRenderers != null)
            {
                for (int i = 0; i < brakeLightRenderers.Length; i++)
                {
                    if (brakeLightRenderers[i] != null && !IsInsideCockpitRig(brakeLightRenderers[i].transform))
                        found.Add(brakeLightRenderers[i]);
                }
            }
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || found.Contains(r) || IsInsideCockpitRig(r.transform)) continue;
                string nm = r.gameObject.name.ToLowerInvariant();
                if (nm.Contains("tail") || nm.Contains("brakelight") || nm.Contains("brakeglow") || nm.Contains("topbrake"))
                {
                    found.Add(r);
                }
            }
            brakeLightRenderers = found.ToArray();

            // Real twin crimson rear brake point lights behind rear bumper so tarmac glows vivid red when braking!
            var bc = GetComponent<BoxCollider>();
            float rearZ = bc != null ? (bc.center.z - bc.size.z * 0.5f - 0.18f) : -6.95f;
            float frontZ = bc != null ? (bc.center.z + bc.size.z * 0.5f + 0.16f) : 6.95f;
            float halfW = bc != null ? Mathf.Clamp(bc.size.x * 0.5f + 0.14f, 1.15f, 1.50f) : 1.38f;
            brakeGlowLights = new Light[2];
            for (int s = 0; s < 2; s++)
            {
                var lg = new GameObject($"RearBrakeGlow_{s}");
                lg.transform.SetParent(transform, false);
                lg.transform.localPosition = new Vector3(s == 0 ? -0.95f : 0.95f, 1.15f, rearZ);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.08f, 0.04f);
                l.range = 8.5f;
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                l.enabled = false;
                brakeGlowLights[s] = l;
            }

            // Ensure exterior pulsing amber indicator lights exist on ALL 4 corners (front/rear left & right) so turn signals are unmistakably visible outside!
            if (leftIndicatorLights == null || leftIndicatorLights.Length == 0)
            {
                leftIndicatorLights = new[]
                {
                    CreateCornerIndicatorLight("ExtIndLight_FL", new Vector3(-halfW, 1.18f, frontZ)),
                    CreateCornerIndicatorLight("ExtIndLight_RL", new Vector3(-halfW, 1.18f, rearZ))
                };
            }
            if (rightIndicatorLights == null || rightIndicatorLights.Length == 0)
            {
                rightIndicatorLights = new[]
                {
                    CreateCornerIndicatorLight("ExtIndLight_FR", new Vector3( halfW, 1.18f, frontZ)),
                    CreateCornerIndicatorLight("ExtIndLight_RR", new Vector3( halfW, 1.18f, rearZ))
                };
            }
            if (reverseLightPoint == null)
            {
                var revGo = new GameObject("ExtReverseLightPoint");
                revGo.transform.SetParent(transform, false);
                revGo.transform.localPosition = new Vector3(0f, 1.05f, rearZ - 0.12f);
                reverseLightPoint = revGo.AddComponent<Light>();
                reverseLightPoint.type = LightType.Point;
                reverseLightPoint.color = new Color(0.95f, 0.98f, 1.0f);
                reverseLightPoint.range = 10.5f;
                reverseLightPoint.intensity = 0f;
                reverseLightPoint.shadows = LightShadows.None;
                reverseLightPoint.enabled = false;
            }
        }

        private Light CreateCornerIndicatorLight(string goName, Vector3 localPos)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.58f, 0.04f);
            l.range = 7.5f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        public void PulseBoardingSpring(float strength = 1f)
        {
            if (Rb == null || Rb.isKinematic) return;
            // Gentle authentic air-ride settle rock on left curb side when passengers step on/off!
            Rb.AddForceAtPosition(Vector3.down * (Rb.mass * 1.1f * strength), transform.position - transform.right * 1.2f + transform.forward * 3.5f, ForceMode.Impulse);
        }

        public void ApplyPerformanceUpgrades(bool turboEngine, bool heavyBrakes, bool longRangeTank)
        {
            if (!savedBaseSpecs)
            {
                baseMotorTorque = motorTorque;
                baseBrakeTorque = brakeTorque;
                baseFuelBurnPerKm = fuelBurnPerKm;
                savedBaseSpecs = true;
            }
            motorTorque = baseMotorTorque * (turboEngine ? 1.24f : 1.0f);
            brakeTorque = baseBrakeTorque * (heavyBrakes ? 1.26f : 1.0f);
            fuelBurnPerKm = baseFuelBurnPerKm * (longRangeTank ? 0.62f : 1.0f);
        }

        public void ApplySaccoPaintLivery(Color primaryPaint)
        {
            var mpb = new MaterialPropertyBlock();
            int baseColorId = Shader.PropertyToID("_BaseColor");
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.sharedMaterial == null) continue;
                string mn = r.sharedMaterial.name.ToLowerInvariant();
                string on = r.gameObject.name.ToLowerInvariant();
                if (mn.Contains("red") || mn.Contains("skirt") || mn.Contains("body") || mn.Contains("paint") ||
                    mn.Contains("blue") || on.Contains("skirt") || on.Contains("cab") || on.Contains("stripe"))
                {
                    if (mn.Contains("glass") || mn.Contains("tire") || mn.Contains("chrome") || mn.Contains("tail") ||
                        mn.Contains("head") || mn.Contains("plate") || mn.Contains("led") || on.Contains("glass") ||
                        on.Contains("mirror") || on.Contains("wheel") || on.Contains("tail") || on.Contains("ind"))
                        continue;
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor(baseColorId, primaryPaint);
                    r.SetPropertyBlock(mpb);
                }
            }
        }

        // =========================================================================
        // REAL BUS ENGINE IGNITION SWITCH (ON / OFF WITH STARTER CRANK!)
        // =========================================================================
        public void ToggleEngineIgnition()
        {
            if (IsCranking) return;
            SetEngineIgnition(!EngineRunning, silent: false);
        }

        public void SetEngineIgnition(bool on, bool silent = false)
        {
            if (on)
            {
                if (EngineRunning && !IsCranking) return;
                if (silent)
                {
                    EngineRunning = true;
                    IsCranking = false;
                    engineCrankTimer = 0f;
                    EngineRpm = 650f;
                    return;
                }
                IsCranking = true;
                EngineRunning = false;
                engineCrankTimer = 1.90f;
                KenyaStreetAudio.Instance?.PlayEngineStartup();
                StreetGameLoop.Instance?.hud?.ShowToast("IGNITION ON [U] — CRANKING VOLVO TURBO DIESEL...");
            }
            else
            {
                if (!EngineRunning && !IsCranking) return;
                EngineRunning = false;
                IsCranking = false;
                engineCrankTimer = 0f;
                CruiseControlOn = false;
                FuelPedal01 = 0f;
                smoothedThrottleInput = 0f;
                ThrottleInput = 0f;
                if (!silent)
                {
                    KenyaStreetAudio.Instance?.PlayEngineShutdown();
                    StreetGameLoop.Instance?.hud?.ShowToast("ENGINE SWITCHED OFF [U] — PRESS [U] TO START ENGINE");
                }
            }
        }

        // =========================================================================
        // 8-SPEED + REVERSE + NEUTRAL TRANSMISSION CONTROLS (AUTO / SEQUENTIAL M/N)
        // =========================================================================
        public void ToggleTransmissionMode()
        {
            IsManualTransmission = !IsManualTransmission;
            if (IsManualTransmission)
            {
                // Start cleanly in best matching gear for current speed (Neutral if stopped!)
                CurrentGear = SpeedKmh < 1.5f ? 0 : (ForwardSpeedMs < -0.5f ? -1 : Mathf.Clamp(ComputeAutoGearForSpeed(SpeedKmh), 1, 8));
                GearLabel = FormatGear(CurrentGear);
                StreetGameLoop.Instance?.hud?.ShowToast($"SEQUENTIAL BUS GEARBOX: GEAR {GearLabel}  ([M] GEAR UP • [N] GEAR DOWN)");
            }
            else
            {
                StreetGameLoop.Instance?.hud?.ShowToast("AUTOMATIC 8-SPEED OPTICRUISE ACTIVE  (TAP [M]/[N] ANYTIME TO SHIFT)");
            }
            KenyaStreetAudio.Instance?.PlayUiClick();
        }

        public void SetManualGear(int gear)
        {
            if (!IsManualTransmission) IsManualTransmission = true;
            int clamped = Mathf.Clamp(gear, -1, 8);
            if (clamped == CurrentGear) return;
            // Prevent accidental Reverse while moving forward!
            float liveFwdSpeed = Rb != null
#if UNITY_6000_0_OR_NEWER
                ? Vector3.Dot(Rb.linearVelocity, transform.forward)
#else
                ? Vector3.Dot(Rb.velocity, transform.forward)
#endif
                : ForwardSpeedMs;
            if (clamped == -1 && liveFwdSpeed > 1.4f)
            {
                StreetGameLoop.Instance?.hud?.ShowToast("STOP THE BUS BEFORE SHIFTING INTO REVERSE (R)!");
                return;
            }
            int prev = CurrentGear;
            CurrentGear = clamped;
            shiftCutTimer = 0.18f;
            // Authentic bus shift feedback: RPM drop on upshift, crisp rev-match blip on downshift!
            if (clamped > prev)
            {
                EngineRpm = Mathf.Max(EngineRunning ? 720f : 0f, EngineRpm * 0.76f);
                if (clamped >= 2 && SpeedKmh > 10f && EngineRunning)
                    KenyaStreetAudio.Instance?.PlayTurboFlutter();
                else
                    KenyaStreetAudio.Instance?.PlayUiClick();
            }
            else
            {
                if (clamped >= 1 && SpeedKmh > 8f && EngineRunning)
                    EngineRpm = Mathf.Min(2300f, EngineRpm * 1.22f + 220f);
                KenyaStreetAudio.Instance?.PlayUiClick();
            }
            GearLabel = FormatGear(CurrentGear);
            if (StreetGameLoop.Instance != null && StreetGameLoop.Instance.ActiveVehicle == this)
            {
                string gDesc = CurrentGear == -1 ? "REVERSE (R)" : (CurrentGear == 0 ? "NEUTRAL (N)" : $"GEAR {CurrentGear}");
                StreetGameLoop.Instance.hud?.ShowToast($"SHIFTED TO {gDesc}  ([M] UP • [N] DOWN)");
            }
        }

        public void ShiftGearUp()
        {
            if (!IsManualTransmission)
            {
                IsManualTransmission = true;
                CurrentGear = SpeedKmh < 1.5f ? 0 : (ForwardSpeedMs < -0.5f ? -1 : Mathf.Clamp(ComputeAutoGearForSpeed(SpeedKmh), 1, 8));
            }
            SetManualGear(CurrentGear + 1);
        }

        public void ShiftGearDown()
        {
            if (!IsManualTransmission)
            {
                IsManualTransmission = true;
                CurrentGear = SpeedKmh < 1.5f ? 0 : (ForwardSpeedMs < -0.5f ? -1 : Mathf.Clamp(ComputeAutoGearForSpeed(SpeedKmh), 1, 8));
            }
            SetManualGear(CurrentGear - 1);
        }

        private static string FormatGear(int g) => g < 0 ? "R" : (g == 0 ? "N" : g.ToString());

        private static int ComputeAutoGearForSpeed(float kmh)
        {
            for (int g = 1; g <= 8; g++)
                if (kmh <= GearMaxKmh[g] - 2.5f) return g;
            return 8;
        }

        // =========================================================================
        // 3-STAGE HEADLIGHTS (OFF -> DIM -> FULL) + MOMENTARY PASS LIGHT FLASH!
        // =========================================================================
        public void SetHeadlightMode(int mode, bool silent = false)
        {
            HeadlightMode = Mathf.Clamp(mode, 0, 2);
            ApplyHeadlightVisuals();
            if (!silent)
            {
                KenyaStreetAudio.Instance?.PlayUiClick();
                string msg = HeadlightMode == 2 ? "HEADLIGHTS: FULL HIGH BEAM [L]"
                           : (HeadlightMode == 1 ? "HEADLIGHTS: DIM LOW BEAM [L]" : "HEADLIGHTS: OFF [L]");
                StreetGameLoop.Instance?.hud?.ShowToast(msg);
            }
        }

        public void SetHeadlights(bool on) => SetHeadlightMode(on ? 1 : 0, silent: true);

        public void CycleHeadlights() => SetHeadlightMode((HeadlightMode + 1) % 3, silent: false);

        public void ToggleHeadlights() => CycleHeadlights();

        public void TriggerPassFlash()
        {
            passFlashTimer = 0.45f;
            ApplyHeadlightVisuals();
            KenyaStreetAudio.Instance?.PlayUiClick();
            StreetGameLoop.Instance?.hud?.ShowToast("PASS LIGHT FLASH!");
        }

        private void ApplyHeadlightVisuals()
        {
            bool fullBeam = PassFlashActive || HeadlightMode == 2;
            bool dimBeam  = !fullBeam && HeadlightMode == 1;
            bool anyOn    = fullBeam || dimBeam;

            if (headlightSpots != null)
            {
                for (int i = 0; i < headlightSpots.Length; i++)
                {
                    var sp = headlightSpots[i];
                    if (sp == null) continue;
                    sp.enabled = anyOn;
                    if (fullBeam)
                    {
                        sp.range = 175f;
                        sp.intensity = 46f;
                        sp.spotAngle = 68f;
                        sp.color = new Color(1.0f, 0.98f, 0.92f);
                    }
                    else if (dimBeam)
                    {
                        sp.range = 68f;
                        sp.intensity = 18f;
                        sp.spotAngle = 54f;
                        sp.color = new Color(1.0f, 0.93f, 0.80f);
                    }
                }
            }
            Color emissive = fullBeam ? Palette.HeadlightWarm * 6.5f
                           : (dimBeam ? Palette.HeadlightWarm * 2.8f : Palette.HeadlightWarm * 0.35f);
            ApplyEmission(headlightRenderers, emissive);
        }

        public void ToggleCruiseControl()
        {
            if (CruiseControlOn)
            {
                CruiseControlOn = false;
                StreetGameLoop.Instance?.hud?.ShowToast("CRUISE CONTROL: OFF");
            }
            else
            {
                CruiseTargetKmh = Mathf.Clamp(Mathf.Round(Mathf.Max(40f, SpeedKmh) / 5f) * 5f, 40f, Mathf.Min(110f, maxSpeedKmh));
                CruiseControlOn = true;
                StreetGameLoop.Instance?.hud?.ShowToast($"ETS2 CRUISE CONTROL: {CruiseTargetKmh:0} KM/H  ([-] / [=] ADJUST)");
            }
            KenyaStreetAudio.Instance?.PlayUiClick();
        }

        public void AdjustCruiseSpeed(float deltaKmh)
        {
            CruiseTargetKmh = Mathf.Clamp(CruiseTargetKmh + deltaKmh, 30f, Mathf.Min(115f, maxSpeedKmh));
            if (CruiseControlOn) StreetGameLoop.Instance?.hud?.ShowToast($"CRUISE TARGET: {CruiseTargetKmh:0} KM/H");
        }

        public void CycleRetarderStage()
        {
            RetarderStage = (RetarderStage + 1) % 3;
            string lbl = RetarderStage == 0 ? "OFF" : (RetarderStage == 1 ? "STAGE 1 (GENTLE HILL HOLD)" : "STAGE 2 (MAX ESCARPMENT BRAKE)");
            StreetGameLoop.Instance?.hud?.ShowToast($"EXHAUST RETARDER: {lbl}");
            KenyaStreetAudio.Instance?.PlayAirBrakeHiss();
        }

        public void SetExternalFuelPedal(float value01) => ExternalFuelPedal01 = Mathf.Clamp01(value01);
        public void SetExternalBrakePedal(float value01) => ExternalBrakePedal01 = Mathf.Clamp01(value01);

        public void ToggleParkingBrake() => SetParkingBrake(!ParkingBrakeOn, silent: false);

        public void SetParkingBrake(bool on, bool silent = false)
        {
            if (ParkingBrakeOn == on) return;
            ParkingBrakeOn = on;
            if (on) CruiseControlOn = false;
            if (!silent)
            {
                KenyaStreetAudio.Instance?.PlayAirBrakeHiss();
                StreetGameLoop.Instance?.hud?.ShowToast(on ? "PARKING AIR BRAKE: ENGAGED" : "PARKING AIR BRAKE: RELEASED");
            }
        }

        public void RefuelStep(float amount01) => fuelNormalized = Mathf.Clamp01(fuelNormalized + Mathf.Max(0f, amount01));
        public void RefuelFull() => fuelNormalized = 1f;

        public void ResetToPose(Vector3 position, Quaternion rotation)
        {
            if (Rb == null) Rb = GetComponent<Rigidbody>();
            var prevInterp = Rb.interpolation;
            Rb.interpolation = RigidbodyInterpolation.None;

            if (!Rb.isKinematic)
            {
#if UNITY_6000_0_OR_NEWER
                Rb.linearVelocity = Vector3.zero;
#else
                Rb.velocity = Vector3.zero;
#endif
                Rb.angularVelocity = Vector3.zero;
            }

            Rb.isKinematic = true;
            transform.SetPositionAndRotation(position, rotation);
            Rb.position = position;
            Rb.rotation = rotation;
            Physics.SyncTransforms();
            Rb.isKinematic = false;

#if UNITY_6000_0_OR_NEWER
            Rb.linearVelocity = Vector3.zero;
#else
            Rb.velocity = Vector3.zero;
#endif
            Rb.angularVelocity = Vector3.zero;
            Rb.Sleep();
            Rb.WakeUp();
            Rb.interpolation = prevInterp;

            if (wheels != null)
            {
                for (int i = 0; i < wheels.Length; i++)
                {
                    if (wheels[i] != null && wheels[i].collider != null)
                    {
                        wheels[i].collider.steerAngle = 0f;
                        wheels[i].collider.motorTorque = 0f;
                        wheels[i].collider.brakeTorque = handbrakeTorque;
                        if (wheels[i].visualMesh != null)
                        {
                            wheels[i].collider.GetWorldPose(out Vector3 wp, out Quaternion wr);
                            wheels[i].visualMesh.SetPositionAndRotation(wp, wr);
                        }
                    }
                }
            }

            currentSteerAngle = 0f;
            smoothedSteerInput = 0f;
            smoothedThrottleInput = 0f;
            BrakePressure01 = 0f;
            FuelPedal01 = 0f;
            ExternalFuelPedal01 = 0f;
            ExternalBrakePedal01 = 0f;
            brakeToStopLatched = false;
            wantsReverseFromStop = false;
            wasBrakingPedal = false;
            peakBrakeInPress = 0f;
            ParkingBrakeOn = false;
            prevBrakePressure = 0f;
            ThrottleInput = 0f;
            SteerInput = 0f;
            prevSpeedKmh = 0f;
            SpeedKmh = 0f;
            ForwardSpeedMs = 0f;
            CurrentGear = 1;
            lastAutoGear = 1;
        }

        public void ToggleLeftSignal()
        {
            HazardsOn = false;
            LeftSignalOn = !LeftSignalOn;
            if (LeftSignalOn) RightSignalOn = false;
            blinkTimer = 0f;
            BlinkPhaseOn = LeftSignalOn;
            UpdateIndicatorsVisual();
        }

        public void ToggleRightSignal()
        {
            HazardsOn = false;
            RightSignalOn = !RightSignalOn;
            if (RightSignalOn) LeftSignalOn = false;
            blinkTimer = 0f;
            BlinkPhaseOn = RightSignalOn;
            UpdateIndicatorsVisual();
        }

        public void ToggleHazards()
        {
            HazardsOn = !HazardsOn;
            LeftSignalOn = HazardsOn;
            RightSignalOn = HazardsOn;
            blinkTimer = 0f;
            BlinkPhaseOn = HazardsOn;
            UpdateIndicatorsVisual();
        }

        private void Update()
        {
            bool walkingOut = KenyaDriverWalkAround.Instance != null && KenyaDriverWalkAround.Instance.IsWalkingOutside;
            bool inGarage = KenyaBussidGarageUI.Instance != null && KenyaBussidGarageUI.Instance.IsGarageOpen;
            bool canDrive = StreetGameLoop.Instance != null && StreetGameLoop.Instance.State == StreetGameLoop.RunState.Running && !walkingOut && !inGarage;

            if (passFlashTimer > 0f)
            {
                passFlashTimer -= Time.deltaTime;
                if (passFlashTimer <= 0f) ApplyHeadlightVisuals();
            }
            if (shiftCutTimer > 0f) shiftCutTimer -= Time.deltaTime;
            if (engineOffRemindCooldown > 0f) engineOffRemindCooldown -= Time.deltaTime;

            // Real starter motor crank countdown -> diesel catch!
            if (IsCranking)
            {
                engineCrankTimer -= Time.deltaTime;
                if (engineCrankTimer <= 0f)
                {
                    IsCranking = false;
                    EngineRunning = true;
                    EngineRpm = 780f;
                    StreetGameLoop.Instance?.hud?.ShowToast("ENGINE RUNNING — VOLVO TURBO DIESEL READY!");
                }
            }

            if (!canDrive)
            {
                ThrottleInput = 0f;
                SteerInput = 0f;
                FuelPedal01 = 0f;
                ExternalFuelPedal01 = 0f;
                ExternalBrakePedal01 = 0f;
                brakeToStopLatched = false;
                wantsReverseFromStop = false;
                IsBraking = true;
                BrakePressure01 = 0.6f;
                EngineRpm = Mathf.Lerp(EngineRpm, EngineRunning ? 650f : 0f, Time.unscaledDeltaTime * 5f);
                UpdateSteeringWheelVisual();
                UpdateBrakeLights();
                return;
            }

            HandleTransmissionAndTeloletKeys();

            ReadInputs(
                out float accel, out float steer, out bool handbrake,
                out bool hornPressed, out bool resetPressed,
                out bool leftSig, out bool rightSig, out bool hazardSig,
                out bool lightCycle, out bool passPressed,
                out bool cruiseToggle, out float cruiseDelta, out bool retarderCycle);

            // Combine keyboard pedals (W/Up = Fuel, S/Down/Space = Brake) with holdable on-screen real bus pedals!
            float rawFuel = Mathf.Clamp01(Mathf.Max(accel > 0f ? accel : 0f, ExternalFuelPedal01));
            float rawBrakeKey = accel < 0f ? -accel : 0f;
            bool dedicatedBrake = handbrake || ExternalBrakePedal01 > 0.05f;

            // Engine OFF / Cranking safety: gas pedal will NOT move the bus until you switch ignition ON ([U])!
            if (!EngineRunning)
            {
                if ((rawFuel > 0.15f || (wantsReverseFromStop && rawBrakeKey > 0.15f)) && !IsCranking && engineOffRemindCooldown <= 0f)
                {
                    engineOffRemindCooldown = 3.2f;
                    StreetGameLoop.Instance?.hud?.ShowToast("ENGINE IS SWITCHED OFF — PRESS [U] OR CLICK ENGINE ON TO START!");
                }
                rawFuel = 0f;
                CruiseControlOn = false;
            }

            if (cruiseToggle) ToggleCruiseControl();
            if (Mathf.Abs(cruiseDelta) > 0.1f) AdjustCruiseSpeed(cruiseDelta);
            if (retarderCycle) CycleRetarderStage();
            if (passPressed) TriggerPassFlash();

            if (CruiseControlOn && (rawBrakeKey > 0.1f || dedicatedBrake || ParkingBrakeOn)) CruiseControlOn = false;
            if (CruiseControlOn && rawFuel < 0.05f && !dedicatedBrake && rawBrakeKey < 0.05f)
            {
                float err = CruiseTargetKmh - SpeedKmh;
                rawFuel = Mathf.Clamp(err * 0.10f, 0f, 0.85f);
            }

            // REAL BUS BRAKE-TO-STOP LATCH:
            // Pressing Brake while moving forward smoothly stops the bus all the way to 0.0 km/h and HOLDS STOP!
            // It NEVER jerks straight into Reverse — release S/Down at 0 km/h and press S/Down again to reverse!
            if (rawFuel > 0.05f && !dedicatedBrake)
            {
                brakeToStopLatched = false;
                wantsReverseFromStop = false;
                if (ParkingBrakeOn)
                {
                    SetParkingBrake(false, silent: false);
                }
            }
            else if (dedicatedBrake)
            {
                brakeToStopLatched = true;
                wantsReverseFromStop = false;
            }
            else if (rawBrakeKey > 0.05f)
            {
                if (ForwardSpeedMs > 0.25f)
                {
                    brakeToStopLatched = true;
                    wantsReverseFromStop = false;
                }
                else if (!brakeToStopLatched && !IsManualTransmission)
                {
                    wantsReverseFromStop = true;
                }
            }
            else
            {
                if (SpeedKmh < 1.2f) brakeToStopLatched = false;
                wantsReverseFromStop = false;
            }

            // RESPONSIVE, LIGHT, NIMBLE STEERING & SMOOTH DIESEL FUEL PEDAL
            float dt = Time.deltaTime;
            float steerSpeedFactor = Mathf.Clamp01(SpeedKmh / Mathf.Max(40f, maxSpeedKmh));
            float steerTurnRate   = Mathf.Lerp(6.8f, 3.8f, steerSpeedFactor);
            float steerReturnRate = Mathf.Lerp(7.8f, 9.8f, steerSpeedFactor);
            if (Mathf.Abs(steer) > 0.04f)
            {
                bool reversingSteer = (steer * smoothedSteerInput) < -0.02f;
                float rate = reversingSteer ? steerTurnRate * 2.2f : steerTurnRate;
                smoothedSteerInput = Mathf.MoveTowards(smoothedSteerInput, steer, rate * dt);
            }
            else
            {
                smoothedSteerInput = Mathf.MoveTowards(smoothedSteerInput, 0f, steerReturnRate * dt);
            }
            float curvedSteer = Mathf.Sign(smoothedSteerInput) * Mathf.Pow(Mathf.Abs(smoothedSteerInput), 1.12f);

            // Smooth progressive real diesel fuel pedal travel (gentle takeoff -> strong climb, smooth lift-off)
            float effectiveFuelTarget = (dedicatedBrake || ParkingBrakeOn) ? 0f : rawFuel;
            float fuelRate = effectiveFuelTarget > FuelPedal01 ? 3.2f : 5.5f;
            FuelPedal01 = Mathf.MoveTowards(FuelPedal01, effectiveFuelTarget, fuelRate * dt);

            float signedAccelTarget = wantsReverseFromStop ? -rawBrakeKey : effectiveFuelTarget;
            float pedalRate = Mathf.Abs(signedAccelTarget) > Mathf.Abs(smoothedThrottleInput) ? 5.2f : 7.5f;
            smoothedThrottleInput = Mathf.MoveTowards(smoothedThrottleInput, signedAccelTarget, pedalRate * dt);

            ThrottleInput = smoothedThrottleInput;
            SteerInput = curvedSteer;

            if (hornPressed) KenyaStreetAudio.Instance?.PlayStockHorn(isCoach);
            if (leftSig) ToggleLeftSignal();
            if (rightSig) ToggleRightSignal();
            if (hazardSig) ToggleHazards();
            if (lightCycle) CycleHeadlights();

            if (resetPressed)
            {
                if (KenyaNetworkData.FindNearestRoadPoint(transform.position, out Vector3 roadPt, out Vector3 roadFwd, out _))
                {
                    Vector3 left = Vector3.Cross(roadFwd, Vector3.up).normalized;
                    Vector3 spawnPos = roadPt + left * 3.4f;
                    spawnPos.y = KenyaNetworkData.GetElevationAt(spawnPos.x, spawnPos.z) + 0.35f;
                    ResetToPose(spawnPos, Quaternion.LookRotation(roadFwd, Vector3.up));
                }
                else
                {
                    float groundY = KenyaNetworkData.GetElevationAt(transform.position.x, transform.position.z);
                    ResetToPose(new Vector3(transform.position.x, groundY + 0.35f, transform.position.z), Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
                }
            }

            if (SpeedKmh > 1.5f)
            {
                float kmStep = (SpeedKmh / 3600f) * dt;
                fuelNormalized = Mathf.Max(0.05f, fuelNormalized - kmStep * fuelBurnPerKm);
            }

            // SMOOTH PROGRESSIVE PNEUMATIC AIR-BRAKE PRESSURE (Velvet smooth stop all the way to 0.0 km/h!)
            bool brakingPedal = ParkingBrakeOn
                || dedicatedBrake
                || brakeToStopLatched
                || (IsManualTransmission && rawBrakeKey > 0.05f)
                || (!IsManualTransmission && rawFuel > 0.05f && ForwardSpeedMs < -0.45f);

            IsBraking = brakingPedal;
            if (brakingPedal)
            {
                float targetPress = ParkingBrakeOn ? 1f : Mathf.Max(dedicatedBrake ? 1f : 0f, Mathf.Max(rawBrakeKey, ExternalBrakePedal01, rawFuel > 0.05f && ForwardSpeedMs < -0.45f ? rawFuel : 0f));
                if (targetPress < 0.25f) targetPress = 1f;
                float buildRate = (handbrake || ExternalBrakePedal01 > 0.05f || ParkingBrakeOn) ? 2.8f : 2.3f;
                BrakePressure01 = Mathf.MoveTowards(BrakePressure01, targetPress, buildRate * dt);
                peakBrakeInPress = Mathf.Max(peakBrakeInPress, BrakePressure01);
                AirPressureBar = Mathf.MoveTowards(AirPressureBar, 7.6f, dt * 0.28f);
            }
            else
            {
                // Play ONE single clean, subtle pneumatic air-valve exhale strictly on brake-pedal release (zero spamming or clanking!)
                if (wasBrakingPedal && peakBrakeInPress >= 0.42f && !ParkingBrakeOn)
                {
                    KenyaStreetAudio.Instance?.PlayAirBrakeHiss();
                }
                peakBrakeInPress = 0f;
                BrakePressure01 = Mathf.MoveTowards(BrakePressure01, 0f, 4.6f * dt);
                AirPressureBar = Mathf.MoveTowards(AirPressureBar, 8.5f, dt * 0.22f);
            }
            wasBrakingPedal = brakingPedal;
            prevBrakePressure = BrakePressure01;
            prevSpeedKmh = Mathf.Lerp(prevSpeedKmh, SpeedKmh, dt * 1.5f);

            UpdateBlinkers();
            UpdateSteeringWheelVisual();
            UpdateBrakeLights();
            UpdateRpmAndAudio();
            SyncWheelVisuals();
        }

        private void HandleTransmissionAndTeloletKeys()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.uKey.wasPressedThisFrame) ToggleEngineIgnition();
            if (kb.gKey.wasPressedThisFrame) ToggleTransmissionMode();
            // Real Bus Sequential Shifting: [M] = GEAR UP, [N] = GEAR DOWN (replaces 1/2/3/4 keys!)
            if (kb.mKey.wasPressedThisFrame) ShiftGearUp();
            else if (kb.nKey.wasPressedThisFrame) ShiftGearDown();
            if (kb.f5Key.wasPressedThisFrame) KenyaStreetAudio.Instance?.PlayCustomParariraHorn();
            if (kb.f6Key.wasPressedThisFrame) KenyaStreetAudio.Instance?.CycleCustomHornProfile();
            if (kb.f7Key.wasPressedThisFrame) KenyaBusMusicPlayer.Instance?.CycleGenre();
            if (kb.leftBracketKey.wasPressedThisFrame) KenyaBusMusicPlayer.Instance?.PrevTrack();
            if (kb.rightBracketKey.wasPressedThisFrame) KenyaBusMusicPlayer.Instance?.NextTrack();
#else
            if (Input.GetKeyDown(KeyCode.U)) ToggleEngineIgnition();
            if (Input.GetKeyDown(KeyCode.G)) ToggleTransmissionMode();
            if (Input.GetKeyDown(KeyCode.M)) ShiftGearUp();
            else if (Input.GetKeyDown(KeyCode.N)) ShiftGearDown();
            if (Input.GetKeyDown(KeyCode.F5)) KenyaStreetAudio.Instance?.PlayCustomParariraHorn();
            if (Input.GetKeyDown(KeyCode.F6)) KenyaStreetAudio.Instance?.CycleCustomHornProfile();
            if (Input.GetKeyDown(KeyCode.F7)) KenyaBusMusicPlayer.Instance?.CycleGenre();
            if (Input.GetKeyDown(KeyCode.LeftBracket)) KenyaBusMusicPlayer.Instance?.PrevTrack();
            if (Input.GetKeyDown(KeyCode.RightBracket)) KenyaBusMusicPlayer.Instance?.NextTrack();
#endif
        }

        private void SyncWheelVisuals()
        {
            if (wheels == null) return;
            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                if (w != null && w.collider != null && w.visualMesh != null)
                {
                    w.collider.GetWorldPose(out Vector3 pos, out Quaternion rot);
                    w.visualMesh.SetPositionAndRotation(pos, rot);
                }
            }
        }

        private void UpdateBlinkers()
        {
            bool anySignal = LeftSignalOn || RightSignalOn || HazardsOn;
            if (!anySignal)
            {
                if (BlinkPhaseOn) { BlinkPhaseOn = false; UpdateIndicatorsVisual(); }
                return;
            }
            blinkTimer += Time.deltaTime;
            if (blinkTimer >= 0.42f)
            {
                blinkTimer = 0f;
                BlinkPhaseOn = !BlinkPhaseOn;
                UpdateIndicatorsVisual();
                KenyaStreetAudio.Instance?.PlayIndicatorTick(BlinkPhaseOn);
            }
        }

        private void UpdateIndicatorsVisual()
        {
            bool leftLit  = BlinkPhaseOn && (LeftSignalOn  || HazardsOn);
            bool rightLit = BlinkPhaseOn && (RightSignalOn || HazardsOn);
            Color onEmissive  = new Color(9.5f, 4.9f, 0.14f);
            Color onBase      = new Color(1.0f, 0.68f, 0.08f, 1f);
            Color offBase     = new Color(0.45f, 0.24f, 0.04f, 1f);

            ApplyLampColorAndEmission(leftIndicatorRenderers,  leftLit  ? onBase : offBase, leftLit  ? onEmissive : Color.black);
            ApplyLampColorAndEmission(rightIndicatorRenderers, rightLit ? onBase : offBase, rightLit ? onEmissive : Color.black);

            if (leftIndicatorLights != null)
            {
                for (int i = 0; i < leftIndicatorLights.Length; i++)
                {
                    if (leftIndicatorLights[i] == null) continue;
                    leftIndicatorLights[i].enabled = leftLit;
                    leftIndicatorLights[i].intensity = leftLit ? 6.2f : 0f;
                }
            }
            if (rightIndicatorLights != null)
            {
                for (int i = 0; i < rightIndicatorLights.Length; i++)
                {
                    if (rightIndicatorLights[i] == null) continue;
                    rightIndicatorLights[i].enabled = rightLit;
                    rightIndicatorLights[i].intensity = rightLit ? 6.2f : 0f;
                }
            }
        }

        private void UpdateRpmAndAudio()
        {
            if (IsCranking)
            {
                // Starter motor crank oscillation ramping up to diesel fire catch!
                float crankT = 1f - Mathf.Clamp01(engineCrankTimer / 1.90f);
                float crankRpm = crankT < 0.68f
                    ? 230f + Mathf.Sin(Time.time * 28f) * 45f
                    : Mathf.Lerp(280f, 880f, (crankT - 0.68f) / 0.32f);
                EngineRpm = Mathf.Lerp(EngineRpm, crankRpm, Time.deltaTime * 14f);
                KenyaStreetAudio.Instance?.UpdateEngine(SpeedKmh, 0f, false, RpmNormalized, 0, IsBraking);
                return;
            }
            if (!EngineRunning)
            {
                EngineRpm = Mathf.Lerp(EngineRpm, 0f, Time.deltaTime * 4.5f);
                KenyaStreetAudio.Instance?.UpdateEngine(SpeedKmh, 0f, false, 0f, 0, IsBraking);
                return;
            }

            int activeG = IsManualTransmission ? CurrentGear : lastAutoGear;
            float targetRpm;
            if (activeG == 0)
            {
                // Free-rev sweet Volvo/Scania diesel in Neutral!
                targetRpm = Mathf.Lerp(650f, 2250f, Mathf.Max(0f, ThrottleInput));
            }
            else if (activeG < 0)
            {
                float revFrac = Mathf.Clamp01(SpeedKmh / 24f);
                targetRpm = Mathf.Lerp(720f, 2150f, revFrac * 0.78f + Mathf.Abs(ThrottleInput) * 0.28f);
            }
            else
            {
                int g = Mathf.Clamp(activeG, 1, 8);
                float gMin = GearMinKmh[g];
                float gMax = GearMaxKmh[g];
                float inBand = Mathf.InverseLerp(Mathf.Max(0f, gMin - 8f), gMax, SpeedKmh);
                float loadAdd = Mathf.Max(0f, ThrottleInput) * (shiftCutTimer > 0f ? 0.05f : 0.34f);
                targetRpm = Mathf.Lerp(680f, 2380f, Mathf.Clamp01(inBand * 0.80f + loadAdd));
            }

            EngineRpm = Mathf.Lerp(EngineRpm, targetRpm, Time.deltaTime * (shiftCutTimer > 0f ? 11f : 6.5f));
            float audioThrottle = shiftCutTimer > 0f ? 0.08f : Mathf.Max(FuelPedal01, Mathf.Max(0f, IsManualTransmission ? ThrottleInput : Mathf.Abs(ThrottleInput)));
            KenyaStreetAudio.Instance?.UpdateEngine(SpeedKmh, audioThrottle, true, RpmNormalized, RetarderStage, IsBraking);
        }

        private void FixedUpdate()
        {
            if (Rb == null || wheels == null || wheels.Length == 0) return;

#if UNITY_6000_0_OR_NEWER
            Vector3 vel = Rb.linearVelocity;
#else
            Vector3 vel = Rb.velocity;
#endif
            ForwardSpeedMs = Vector3.Dot(vel, transform.forward);
            SpeedKmh = vel.magnitude * 3.6f;

            bool walkingOut = KenyaDriverWalkAround.Instance != null && KenyaDriverWalkAround.Instance.IsWalkingOutside;
            bool inGarage = KenyaBussidGarageUI.Instance != null && KenyaBussidGarageUI.Instance.IsGarageOpen;
            bool canDrive = StreetGameLoop.Instance != null && StreetGameLoop.Instance.State == StreetGameLoop.RunState.Running && !walkingOut && !inGarage;

            float speedFactor = Mathf.Clamp01(SpeedKmh / maxSpeedKmh);
            float allowedSteer = Mathf.Lerp(maxSteerAngle, highSpeedSteerAngle, speedFactor);
            float targetSteer = canDrive ? SteerInput * allowedSteer : 0f;
            currentSteerAngle = Mathf.Lerp(currentSteerAngle, targetSteer, 1f - Mathf.Exp(-18f * Time.fixedDeltaTime));

            int driveCount = 0;
            for (int i = 0; i < wheels.Length; i++)
                if (wheels[i] != null && wheels[i].isDrive) driveCount++;
            float perDriveShare = driveCount > 0 ? 1f / driveCount : 0.25f;

            // Mass-scaled pneumatic air-brake capacity so even a 14.5t double-decker stops smoothly & predictably!
            float wheelCount = Mathf.Max(4f, wheels.Length);
            float perWheelMaxBrake = Mathf.Max(brakeTorque, (Rb.mass * 1.95f) * (6f / wheelCount));
            float smoothBrakeCurve = Mathf.SmoothStep(0f, 1f, BrakePressure01);

            float appliedMotor = 0f;
            float appliedBrake = 0f;
            bool smoothStopDamp = false;

            if (!canDrive)
            {
                appliedBrake = Mathf.Max(handbrakeTorque, perWheelMaxBrake * 1.2f);
            }
            else if (ParkingBrakeOn)
            {
                appliedBrake = Mathf.Max(handbrakeTorque, perWheelMaxBrake * 1.25f);
                smoothStopDamp = SpeedKmh < 6f;
            }
            else if (IsBraking)
            {
                // Smooth S-curved pneumatic air braking down to a complete 0.0 km/h stop (NEVER slams into reverse!)
                appliedBrake = perWheelMaxBrake * Mathf.Lerp(0.16f, 1.0f, smoothBrakeCurve);
                smoothStopDamp = SpeedKmh < 5.5f;
            }
            else if (IsManualTransmission)
            {
                // REAL 8-SPEED SEQUENTIAL BUS TRANSMISSION PHYSICS ([M] UP / [N] DOWN)!
                float gas = EngineRunning ? FuelPedal01 : 0f;
                if (gas > 0.02f && shiftCutTimer <= 0f)
                {
                    float launchCurve = Mathf.Lerp(0.42f, 1.0f, gas);
                    if (CurrentGear == -1)
                    {
                        float revPow = Mathf.Max(reverseTorque * 1.85f, motorTorque * 1.15f);
                        if (SpeedKmh < 34f) appliedMotor = -gas * Mathf.Lerp(0.60f, 1.0f, gas) * revPow * perDriveShare * 2.55f;
                    }
                    else if (CurrentGear >= 1 && CurrentGear <= 8)
                    {
                        float capKmh = GearMaxKmh[CurrentGear];
                        float torqueMult = GearTorqueM[CurrentGear];
                        float lugFactor = SpeedKmh < GearMinKmh[CurrentGear]
                            ? Mathf.Lerp(0.45f, 1.0f, Mathf.InverseLerp(0f, Mathf.Max(1f, GearMinKmh[CurrentGear]), SpeedKmh))
                            : 1.0f;
                        if (SpeedKmh < capKmh)
                        {
                            appliedMotor = gas * launchCurve * motorTorque * torqueMult * lugFactor * perDriveShare * 2.40f;
                        }
                    }
                }
                else
                {
                    // NATURAL GRADUAL COASTING when gas pedal is released: ZERO wheel-collider brake clamp!
                    float retarderTorque = (RetarderStage == 2 && SpeedKmh > 10f) ? perWheelMaxBrake * 0.22f
                                         : (RetarderStage == 1 && SpeedKmh > 10f) ? perWheelMaxBrake * 0.11f : 0f;
                    appliedBrake = SpeedKmh < 0.85f ? perWheelMaxBrake * 0.35f : retarderTorque;
                    smoothStopDamp = SpeedKmh < 0.65f;
                }
            }
            else
            {
                // AUTOMATIC 8-SPEED OPTICRUISE PHYSICS:
                // Smooth progressive real diesel forward launch when pressing Fuel Pedal + natural gradual coasting on release!
                if (EngineRunning && FuelPedal01 > 0.02f)
                {
                    if (SpeedKmh < maxSpeedKmh)
                    {
                        int ag = ComputeAutoGearForSpeed(SpeedKmh);
                        if (ag > lastAutoGear && SpeedKmh > 12f)
                        {
                            KenyaStreetAudio.Instance?.PlayTurboFlutter();
                        }
                        lastAutoGear = ag;
                        float torqueMult = GearTorqueM[Mathf.Clamp(ag, 1, 8)];
                        // Progressive diesel pedal feel: gentle smooth rollout at low pedal, strong smooth pull at full pedal!
                        float dieselCurve = Mathf.Lerp(0.42f, 1.0f, FuelPedal01);
                        appliedMotor = FuelPedal01 * dieselCurve * motorTorque * torqueMult * perDriveShare * 2.35f;
                    }
                }
                else if (EngineRunning && wantsReverseFromStop && ThrottleInput < -0.02f)
                {
                    if (SpeedKmh < 34f)
                    {
                        float revPress = Mathf.Abs(ThrottleInput);
                        float revPow = Mathf.Max(reverseTorque * 1.85f, motorTorque * 1.15f);
                        appliedMotor = -revPress * Mathf.Lerp(0.62f, 1.0f, revPress) * revPow * perDriveShare * 2.55f;
                    }
                }
                else
                {
                    // NATURAL GRADUAL COASTING when lifting off Fuel Pedal: EXACT 0 brake torque so wheels roll freely!
                    float retarderTorque = (RetarderStage == 2 && SpeedKmh > 10f) ? perWheelMaxBrake * 0.22f
                                         : (RetarderStage == 1 && SpeedKmh > 10f) ? perWheelMaxBrake * 0.11f : 0f;
                    appliedBrake = SpeedKmh < 0.85f ? perWheelMaxBrake * 0.35f : retarderTorque;
                    smoothStopDamp = SpeedKmh < 0.65f;
                }
            }

            // REAL COACH ABS PNEUMATIC BRAKING:
            // Smoothly decelerates the coach chassis while modulating WheelCollider brake torque so wheels NEVER lock/freeze visually!
            bool absRollingBrake = canDrive && IsBraking && !ParkingBrakeOn && SpeedKmh > 2.6f;
            if (absRollingBrake)
            {
                Vector3 horizV = new Vector3(vel.x, 0f, vel.z);
                float absDecelMs2 = Mathf.Lerp(2.4f, 6.8f, smoothBrakeCurve);
                Vector3 nextHoriz = Vector3.MoveTowards(horizV, Vector3.zero, absDecelMs2 * Time.fixedDeltaTime);
#if UNITY_6000_0_OR_NEWER
                Rb.linearVelocity = new Vector3(nextHoriz.x, vel.y, nextHoriz.z);
#else
                Rb.velocity = new Vector3(nextHoriz.x, vel.y, nextHoriz.z);
#endif
                vel = new Vector3(nextHoriz.x, vel.y, nextHoriz.z);
            }

            // Gentle realistic aerodynamic + rolling resistance drag during natural coasting (never grabs abruptly!)
            if (canDrive && !IsBraking && !ParkingBrakeOn && appliedMotor == 0f && SpeedKmh > 0.9f)
            {
                Vector3 horizV = new Vector3(vel.x, 0f, vel.z);
                float speedMs = horizV.magnitude;
                float engineDrag = (IsManualTransmission && EngineRunning && CurrentGear >= 1 && CurrentGear <= 3) ? (4 - CurrentGear) * 0.12f : 0f;
                float coastDecelMs2 = 0.28f + engineDrag + 0.00085f * speedMs * speedMs;
                Vector3 nextHoriz = Vector3.MoveTowards(horizV, Vector3.zero, coastDecelMs2 * Time.fixedDeltaTime);
#if UNITY_6000_0_OR_NEWER
                Rb.linearVelocity = new Vector3(nextHoriz.x, vel.y, nextHoriz.z);
#else
                Rb.velocity = new Vector3(nextHoriz.x, vel.y, nextHoriz.z);
#endif
                vel = new Vector3(nextHoriz.x, vel.y, nextHoriz.z);
            }

            // Velvet final-stop cushion: eliminates low-speed wheel-collider jitter & rollback so stopping feels like a real coach!
            if (smoothStopDamp && canDrive && appliedMotor == 0f)
            {
                float dampRate = IsBraking ? Mathf.Lerp(2.8f, 6.2f, smoothBrakeCurve) : 2.2f;
                Vector3 horizVel = new Vector3(vel.x, 0f, vel.z);
                Vector3 dampedHoriz = Vector3.MoveTowards(horizVel, Vector3.zero, dampRate * Time.fixedDeltaTime);
#if UNITY_6000_0_OR_NEWER
                Rb.linearVelocity = new Vector3(dampedHoriz.x, vel.y, dampedHoriz.z);
#else
                Rb.velocity = new Vector3(dampedHoriz.x, vel.y, dampedHoriz.z);
#endif
            }

            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                if (w == null || w.collider == null) continue;

                w.collider.steerAngle = w.isSteer ? currentSteerAngle : 0f;
                w.collider.motorTorque = w.isDrive ? appliedMotor : 0f;

                // ABS anti-lock wheel modulation: keeps every tire smoothly rolling down to 0 km/h instead of locking solid!
                float wheelBrake = appliedBrake;
                if (absRollingBrake)
                {
                    float rad = Mathf.Max(0.28f, w.collider.radius);
                    float expectedRpm = Mathf.Abs(ForwardSpeedMs) / (2f * Mathf.PI * rad) * 60f;
                    float curRpm = Mathf.Abs(w.collider.rpm);
                    if (curRpm < expectedRpm * 0.72f)
                        wheelBrake = 0f; // ABS valve relieves pressure immediately so wheel keeps spinning smoothly!
                    else
                        wheelBrake = Mathf.Min(appliedBrake * 0.14f, 620f);
                }
                w.collider.brakeTorque = wheelBrake;

                if (w.visualMesh != null)
                {
                    w.collider.GetWorldPose(out Vector3 pos, out Quaternion rot);
                    w.visualMesh.SetPositionAndRotation(pos, rot);
                }
            }

            // Smooth Air-Ride Suspension Pitch (gentle nose dip on braking that eases cleanly to 0 before final stop, subtle squat on launch!)
            if (canDrive && SpeedKmh > 3.5f)
            {
                float speedEase = Mathf.InverseLerp(3.5f, 16f, SpeedKmh);
                float pitchTorque = 0f;
                if (IsBraking) pitchTorque = Rb.mass * 1.45f * smoothBrakeCurve * speedEase;
                else if (appliedMotor > 50f) pitchTorque = -Rb.mass * 1.10f * FuelPedal01;
                if (Mathf.Abs(pitchTorque) > 1f) Rb.AddRelativeTorque(Vector3.right * pitchTorque, ForceMode.Force);
            }

            ApplyAntiRoll();
            UpdateGearLabel();
        }

        private void ApplyAntiRoll()
        {
            for (int i = 0; i + 1 < wheels.Length; i += 2)
            {
                var wL = wheels[i]?.collider;
                var wR = wheels[i + 1]?.collider;
                if (wL == null || wR == null) continue;

                float travelL = 1f, travelR = 1f;
                bool groundedL = wL.GetGroundHit(out WheelHit hitL);
                bool groundedR = wR.GetGroundHit(out WheelHit hitR);

                if (groundedL)
                    travelL = (-wL.transform.InverseTransformPoint(hitL.point).y - wL.radius) / Mathf.Max(0.05f, wL.suspensionDistance);
                if (groundedR)
                    travelR = (-wR.transform.InverseTransformPoint(hitR.point).y - wR.radius) / Mathf.Max(0.05f, wR.suspensionDistance);

                float antiRollForce = (travelL - travelR) * antiRollStiffness;
                if (groundedL) Rb.AddForceAtPosition(wL.transform.up * -antiRollForce, wL.transform.position);
                if (groundedR) Rb.AddForceAtPosition(wR.transform.up * antiRollForce, wR.transform.position);
            }
        }

        private void UpdateGearLabel()
        {
            if (IsManualTransmission)
            {
                GearLabel = FormatGear(CurrentGear);
                return;
            }
            if (ForwardSpeedMs < -0.4f) { GearLabel = "R"; return; }
            if (SpeedKmh < 1.2f) { GearLabel = "N"; return; }
            GearLabel = "A" + ComputeAutoGearForSpeed(SpeedKmh);
        }

        private void UpdateSteeringWheelVisual()
        {
            if (steeringWheelVisual == null) return;
            if (!hasSteerRest)
            {
                steeringWheelRestRot = steeringWheelVisual.localRotation;
                hasSteerRest = true;
            }
            float wheelTurn = -currentSteerAngle * 5.8f;
            Vector3 axis = steeringWheelSpinAxis.sqrMagnitude > 0.01f ? steeringWheelSpinAxis.normalized : Vector3.forward;
            steeringWheelVisual.localRotation = steeringWheelRestRot * Quaternion.AngleAxis(wheelTurn, axis);
        }

        private void UpdateBrakeLights()
        {
            bool brightBrake = IsBraking || BrakePressure01 > 0.08f;
            Color emissive = brightBrake
                ? new Color(5.2f, 0.14f, 0.08f)
                : (HeadlightsOn ? new Color(1.35f, 0.08f, 0.05f) : new Color(0.28f, 0.03f, 0.02f));
            ApplyEmission(brakeLightRenderers, emissive);

            if (brakeGlowLights != null)
            {
                for (int i = 0; i < brakeGlowLights.Length; i++)
                {
                    if (brakeGlowLights[i] == null) continue;
                    brakeGlowLights[i].enabled = brightBrake || HeadlightsOn;
                    brakeGlowLights[i].intensity = brightBrake ? 4.4f : (HeadlightsOn ? 1.1f : 0f);
                }
            }

            bool revOn = IsReversingActive;
            ApplyLampColorAndEmission(reverseLightRenderers,
                revOn ? new Color(0.98f, 0.99f, 1.0f, 1f) : new Color(0.45f, 0.48f, 0.52f, 1f),
                revOn ? new Color(6.5f, 6.8f, 7.2f) : Color.black);
            if (reverseLightPoint != null)
            {
                reverseLightPoint.enabled = revOn;
                reverseLightPoint.intensity = revOn ? 5.2f : 0f;
            }
        }

        private void ApplyLampColorAndEmission(Renderer[] renderers, Color baseCol, Color emissive)
        {
            if (renderers == null || lightMpb == null) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats != null && mats.Length > 1)
                {
                    // Multi-material stock lamp housing (e.g., Scania stock headlights/taillights):
                    // ONLY drive emission on the exact stock lamp lens slot so bezels/body paint stay untouched!
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] == null || !IsStockLampMaterialSlot(mats[m].name)) continue;
                        r.GetPropertyBlock(lightMpb, m);
                        lightMpb.SetColor(EmissionColorId, emissive);
                        r.SetPropertyBlock(lightMpb, m);
                    }
                }
                else
                {
                    r.GetPropertyBlock(lightMpb);
                    lightMpb.SetColor(BaseColorId, baseCol);
                    lightMpb.SetColor(EmissionColorId, emissive);
                    r.SetPropertyBlock(lightMpb);
                }
            }
        }

        private void ApplyEmission(Renderer[] renderers, Color emissive)
        {
            if (renderers == null || lightMpb == null) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats != null && mats.Length > 1)
                {
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] == null || !IsStockLampMaterialSlot(mats[m].name)) continue;
                        r.GetPropertyBlock(lightMpb, m);
                        lightMpb.SetColor(EmissionColorId, emissive);
                        r.SetPropertyBlock(lightMpb, m);
                    }
                }
                else
                {
                    r.GetPropertyBlock(lightMpb);
                    lightMpb.SetColor(EmissionColorId, emissive);
                    r.SetPropertyBlock(lightMpb);
                }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (StreetGameLoop.Instance == null || StreetGameLoop.Instance.State != StreetGameLoop.RunState.Running)
                return;
            if (Time.time - lastCollisionTime < 1.35f) return;

            float impact = collision.relativeVelocity.magnitude;
            if (impact < 2.2f) return;

            bool hitTraffic = collision.collider.GetComponentInParent<KenyaTrafficVehicle>() != null
                           || collision.collider.GetComponentInParent<KenyaSplineTraffic>() != null;
            bool hitPedestrian = collision.collider.GetComponentInParent<KenyaPedestrianAI>() != null;

            if (hitTraffic || hitPedestrian || impact > 6.5f)
            {
                lastCollisionTime = Time.time;
                int penalty = hitPedestrian ? 25 : (hitTraffic ? 18 : 10);
                string reason = hitPedestrian ? "Pedestrian Incident!" : (hitTraffic ? "Traffic Collision!" : "Hard Curb / Building Impact!");
                StreetGameLoop.Instance.RegisterSafetyPenalty(penalty, reason, Mathf.Clamp01(impact / 12f));
            }
        }

        private static bool IsHandbrakeHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
#else
            return Input.GetKey(KeyCode.Space);
#endif
        }

        private static void ReadInputs(
            out float accel, out float steer, out bool handbrake,
            out bool horn, out bool reset,
            out bool leftSig, out bool rightSig, out bool hazardSig,
            out bool lightCycle, out bool passFlash,
            out bool cruiseToggle, out float cruiseDelta, out bool retarderCycle)
        {
            accel = 0f; steer = 0f;
            handbrake = false; horn = false; reset = false;
            leftSig = false; rightSig = false; hazardSig = false;
            lightCycle = false; passFlash = false;
            cruiseToggle = false; cruiseDelta = 0f; retarderCycle = false;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) accel += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) accel -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;
                handbrake = kb.spaceKey.isPressed;
                horn = kb.hKey.wasPressedThisFrame;
                reset = kb.backspaceKey.wasPressedThisFrame;
                leftSig = kb.qKey.wasPressedThisFrame;
                rightSig = kb.eKey.wasPressedThisFrame;
                hazardSig = kb.zKey.wasPressedThisFrame;
                lightCycle = kb.lKey.wasPressedThisFrame;
                passFlash = kb.fKey.wasPressedThisFrame;
                cruiseToggle = kb.xKey.wasPressedThisFrame;
                if (kb.equalsKey.wasPressedThisFrame || kb.pageUpKey.wasPressedThisFrame) cruiseDelta = 5f;
                if (kb.minusKey.wasPressedThisFrame || kb.pageDownKey.wasPressedThisFrame) cruiseDelta = -5f;
                retarderCycle = kb.jKey.wasPressedThisFrame;
            }
#else
            accel = Input.GetAxis("Vertical");
            steer = Input.GetAxis("Horizontal");
            handbrake = Input.GetKey(KeyCode.Space);
            horn = Input.GetKeyDown(KeyCode.H);
            reset = Input.GetKeyDown(KeyCode.Backspace);
            leftSig = Input.GetKeyDown(KeyCode.Q);
            rightSig = Input.GetKeyDown(KeyCode.E);
            hazardSig = Input.GetKeyDown(KeyCode.Z);
            lightCycle = Input.GetKeyDown(KeyCode.L);
            passFlash = Input.GetKeyDown(KeyCode.F);
            cruiseToggle = Input.GetKeyDown(KeyCode.X);
            if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.PageUp)) cruiseDelta = 5f;
            if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.PageDown)) cruiseDelta = -5f;
            retarderCycle = Input.GetKeyDown(KeyCode.J);
#endif
        }
    }
}
