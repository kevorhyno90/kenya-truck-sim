using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

#pragma warning disable IDE0130 // Unity projects omit the leading Assets/Scripts folder prefix from namespaces
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Drivable 8x2 Marcopolo Paradiso 1800 DD Bus Controller (Unity 6 + New Input System)
    /// with ETS2-style coach telemetry & controls:
    ///   W/S or Up/Down    : Throttle / Brake / Reverse
    ///   A/D or Left/Right : Speed-sensitive Twin-Axle Steering + 4-Axle Anti-Roll
    ///   Space             : All-Wheel Pneumatic Air Brakes + Brake Lights
    ///   P                 : Parking Air Brake Lever Toggle
    ///   N                 : 2-Stage Retarder Brake (0 / 1 / 2)
    ///   X                 : Cruise Control Toggle
    ///   H                 : Headlights & Taillights
    ///   I                 : Interior Cabin LED Lights
    ///   K                 : Dual 3D Windshield Wipers
    ///   O                 : Passenger Entry Door
    ///   L                 : Underfloor Luggage Bays
    ///   Q / E / Z         : Left / Right / 4-Way Hazard Blinkers
    ///   R                 : Reset Bus Upright
    /// </summary>
    public class MarcopoloBusController : MonoBehaviour
    {
        [Header("Physics & Driving")]
        public Rigidbody busRigidbody;
        public bool ets2CoachPhysicsMode = false;
        public float motorTorque = 24000f;
        public float brakeTorque = 42000f;
        public float maxSteerAngle = 32f;
        public float highSpeedSteerAngle = 11f;
        public float maxSpeedKmh = 120f;
        public float antiRollStiffness = 28000f;
        public Vector3 centerOfMassOffset = new(0f, -0.35f, 0.10f);

        private float smoothedSteer = 0f;
        private float rawSteerInput = 0f;
        private float driverSteer = 0f;
        private float visualSteerWheelDeg = 0f;
        private bool hasRigController = false;
        private float throttleInput = 0f;
        private float fuelPedal01 = 0f;
        private float brakePressure01 = 0f;
        private bool isBraking = false;
        private bool brakeToStopLatched = false;
        private bool wantsReverseFromStop = false;
        private int currentAutoGear = 1;
        private float gearShiftPauseTimer = 0f;
        private float gearShiftCooldownTimer = 0f;
        private bool signalTurnCommitted = false;
        [HideInInspector] public float scriptThrottleOverride = 0f;
        [HideInInspector] public float scriptSteerOverride = 0f;
        [HideInInspector] public bool scriptBrakeOverride = false;
        [HideInInspector] public bool playerOnFoot = false;
        [HideInInspector] public float steerSensitivityMult = 1.0f;
        [HideInInspector] public float customGovernorKmh = 98f;

        [Header("8x2 Wheel Colliders (4 Front Steer, 4 Rear Drive)")]
        public WheelCollider wc_FL1;
        public WheelCollider wc_FR1;
        public WheelCollider wc_FL2;
        public WheelCollider wc_FR2;
        public WheelCollider wc_RL1;
        public WheelCollider wc_RR1;
        public WheelCollider wc_RL2;
        public WheelCollider wc_RR2;

        [Header("Visual Wheel Transforms")]
        public Transform vis_FL1;
        public Transform vis_FR1;
        public Transform vis_FL2;
        public Transform vis_FR2;
        public Transform vis_RL1;
        public Transform vis_RR1;
        public Transform vis_RL2;
        public Transform vis_RR2;
        public Transform steeringWheel;

        [Header("Doors & Luggage Bays")]
        public Transform frontDoorHinge;
        public Transform[] luggageBayHinges;
        public float doorSpeed = 2.5f;
        private bool doorOpen = false;
        private bool luggageOpen = false;
        private float doorLerp = 0f;
        private float luggageLerp = 0f;

        [Header("Windshield Wipers")]
        public Transform[] wiperPivots;
        private bool wipersOn = false;
        private float wiperTimer = 0f;
        private float[] wiperBaseX;

        [Header("Emissive Light Materials & Headlight Beams")]
        public Material headlightMat;
        public Material taillightMat;
        public Material cabinLightMat;
        public Material indicatorLeftMat;
        public Material indicatorRightMat;
        public Light[] headlightBeams;

        private int lightStage = 0; // 0 = OFF, 1 = PARKING/DRL LIGHTS, 2 = HEADLIGHTS ON (strictly player-controlled!)
        private bool headlightsOn = false;
        private bool cabinLightsOn = false;
        private bool parkingBrakeOn = true;
        private bool isHornHeldNow = false;
        private bool engineRunning = false;
        private bool isCranking = false;
        private float crankTimer = 0f;
        private bool isManualGear = false;
        private int manualGear = 1;
        private int retarderStage = 0; // 0 = Off, 1 = 50%, 2 = Full
        private bool cruiseControlOn = false;
        private float cruiseTargetKmh = 80f;
        private int indicatorState = 0; // -1 = Left, 0 = Off, 1 = Right, 2 = Hazard
        private bool blinkPhaseOn = false;
        private float blinkEpoch = 0f;
        private float airRideSwellPhase = 0f;

        // ETS2 Dashboard Telemetry
        private float engineRpm = 0f;
        private float airPressureBar = 8.4f;
        private float fuelPercent = 88.5f;
        private float conditionPercent = 100f;
        private float dirtPercent = 18f; // Slight road dust on start so station Bus Washer visibly comes out to scrub!
        private float odometerKm = 1428.4f;
        private float fuelBurnMult = 1f;
        private float wearMult = 1f;
        private float dirtMult = 1f;
        private float torqueUpgradeMult = 1f;
        private float maxSpeedUpgrade = 98f;
        private float antiRollUpgrade = 7800f;
        private float lastCollisionDamageTime = -5f;
        private float engineOffPromptCooldown = 0f;
        private string gearLabel = "P";
        // Authentic Scania K440iB / GRSO895R 12-Speed Opticruise heavy-coach gearbox (D1..D12 / M1..M12, brisk hill-climbing torque!)
        public const int MaxForwardGears = 12;
        private static readonly float[] GearMaxKmh       = { 0f, 12f, 19f, 27f, 35f, 43f, 52f, 60f, 69f, 78f, 86f, 93f, 98f };
        private static readonly float[] GearUpshiftKmh   = { 0f,  9.5f, 16.5f, 24.0f, 32.0f, 40.5f, 49.0f, 57.5f, 66.0f, 75.0f, 82.0f, 89.0f, 999f };
        private static readonly float[] GearDownshiftKmh = { 0f,  0.0f,  5.5f, 11.5f, 18.0f, 25.0f, 33.0f, 41.5f, 50.0f, 59.0f, 67.0f, 74.0f, 81.0f };
        private static readonly float[] GearTorqueMult   = { 0f, 1.44f, 1.35f, 1.27f, 1.20f, 1.13f, 1.06f, 1.00f, 0.93f, 0.87f, 0.82f, 0.77f, 0.73f };
        private const float OpticruiseShiftDuration = 0.62f;
        private float steerDampVel = 0f;
        [Header("Highway Lane-Keep / Self-Centering Assist")]
        public bool laneKeepAssistEnabled = false; // Opt-in [F8] so bus NEVER fights the driver or pulls unexpectedly on junctions/curves!
        private float laneKeepSteerSmooth = 0f;
        private float laneKeepTargetOffset = -3.6f;
        private float laneKeepLockTimer = 0f;

        private Quaternion doorClosedRot;
        private Quaternion[] luggageClosedRots;
        private Quaternion steerBaseRot;

        // Zero-judder interpolated visual wheel state (eliminates 50 Hz WheelCollider vs 60-144 Hz frame jitter!)
        private readonly float[] wheelSpinDeg = new float[8];
        private readonly float[] wheelSmoothY = new float[8];
        private readonly Vector3[] wheelBaseLocalPos = new Vector3[8];
        private readonly bool[] wheelPosInit = new bool[8];

        public float CurrentSpeedKmh => busRigidbody != null ? busRigidbody.linearVelocity.magnitude * 3.6f : 0f;
        public float ForwardSpeedMs => busRigidbody != null ? Vector3.Dot(busRigidbody.linearVelocity, transform.forward) : 0f;
        public float EngineRpm => engineRpm;
        public float AirPressureBar => airPressureBar;
        public float FuelPercent => fuelPercent;
        public float ConditionPercent => conditionPercent;
        public float DirtPercent => dirtPercent;
        public float CleanlinessPercent => 100f - dirtPercent;
        public float CurrentRoadGradePercent => Mathf.Clamp(transform.forward.y, -0.35f, 0.35f) * 100f;
        public float OdometerKm => odometerKm;

        public void RefuelPercent(float deltaPct) => fuelPercent = Mathf.Clamp(fuelPercent + Mathf.Max(0f, deltaPct), 0f, 100f);
        public void WashBus(float amount = 100f) => dirtPercent = Mathf.Clamp(dirtPercent - Mathf.Max(0f, amount), 0f, 100f);
        public void AddDirt(float amount) => dirtPercent = Mathf.Clamp(dirtPercent + Mathf.Max(0f, amount), 0f, 100f);
        public void RepairCondition(float amount = 100f) => conditionPercent = Mathf.Clamp(conditionPercent + Mathf.Max(0f, amount), 0f, 100f);
        public void SetFuelPercent(float v) => fuelPercent = Mathf.Clamp(v, 0f, 100f);
        public void SetConditionPercent(float v) => conditionPercent = Mathf.Clamp(v, 0f, 100f);
        public void SetDoorOpen(bool open) => doorOpen = open;
        public void SetLuggageOpen(bool open) => luggageOpen = open;
        public void SetParkingBrake(bool on) { parkingBrakeOn = on; if (on) cruiseControlOn = false; }
        public void SetLightStage(int stage)
        {
            if (stage > 0 && !IsElectricalPowerOn) return;
            lightStage = Mathf.Clamp(stage, 0, 2);
            headlightsOn = lightStage >= 2;
        }
        public void SetCabinLights(bool on)
        {
            if (on && !IsElectricalPowerOn) return;
            cabinLightsOn = on;
        }
        public bool IsHornHeldNow => isHornHeldNow;

        public void ApplyUpgradeModifiers(bool stage2Engine, bool twinTank, bool reinforcedChassis, bool ceramicCoat)
        {
            torqueUpgradeMult = stage2Engine ? 1.16f : 1.0f;
            maxSpeedUpgrade = stage2Engine ? 108f : 98f;
            fuelBurnMult = twinTank ? 0.65f : 1.0f;
            wearMult = reinforcedChassis ? 0.55f : 1.0f;
            antiRollUpgrade = reinforcedChassis ? 11800f : 7800f;
            dirtMult = ceramicCoat ? 0.35f : 1.0f;
            if (ets2CoachPhysicsMode)
            {
                motorTorque = 1950f * torqueUpgradeMult;
                maxSpeedKmh = maxSpeedUpgrade;
                antiRollStiffness = antiRollUpgrade;
            }
        }

        public void PerformFullGarageService()
        {
            conditionPercent = 100f;
            fuelPercent = 100f;
            airPressureBar = 9.0f;
            dirtPercent = 0f;
        }

        private void TurnOffAllElectricalAccessories()
        {
            lightStage = 0;
            headlightsOn = false;
            cabinLightsOn = false;
            wipersOn = false;
            indicatorState = 0;
            retarderStage = 0;
            cruiseControlOn = false;
            isHornHeldNow = false;
        }

        private bool RequireElectricalPower()
        {
            if (IsElectricalPowerOn) return true;
            if (engineOffPromptCooldown <= 0f)
            {
                engineOffPromptCooldown = 2.4f;
                GetComponent<EnaCoachG7RigController>()?.ShowHudToast("BUS IS OFF — PRESS [U] TO START ENGINE", 2.4f);
            }
            return false;
        }

        public void SetParkedInStationEngineOff()
        {
            engineRunning = false;
            isCranking = false;
            crankTimer = 0f;
            parkingBrakeOn = true;
            TurnOffAllElectricalAccessories();
            fuelPedal01 = 0f;
            engineRpm = 0f;
            currentAutoGear = 1;
            gearLabel = "P";
            laneKeepSteerSmooth = 0f;
            rawSteerInput = 0f;
            driverSteer = 0f;
            smoothedSteer = 0f;
            steerDampVel = 0f;
            visualSteerWheelDeg = 0f;
            if (busRigidbody != null)
            {
                busRigidbody.linearVelocity = Vector3.zero;
                busRigidbody.angularVelocity = Vector3.zero;
            }
            GetComponent<VolvoBusAudioDriver>()?.SyncEngineStateSilently();
        }
        public void SetEngineRunningDirectly(bool on)
        {
            engineRunning = on;
            isCranking = false;
            crankTimer = 0f;
            parkingBrakeOn = !on;
            if (!on) TurnOffAllElectricalAccessories();
            engineRpm = on ? 680f : 0f;
            gearLabel = on ? "N" : "P";
        }
        public void ToggleLaneKeepAssist() => laneKeepAssistEnabled = !laneKeepAssistEnabled;
        public string GearLabel => gearLabel;
        public float SmoothedSteer => smoothedSteer;
        public float DriverSteer01 => driverSteer;
        public float VisualSteerWheelDeg => visualSteerWheelDeg;
        public bool Ets2Mode => ets2CoachPhysicsMode;
        public float ThrottleInput => throttleInput;
        public bool IsBraking => isBraking || parkingBrakeOn;
        public bool BrakeLightsActive => isBraking || (retarderStage > 0 && fuelPedal01 < 0.08f && CurrentSpeedKmh > 10f);
        public bool ReverseLightsActive => gearLabel == "R";
        public bool BlinkPhaseOn => blinkPhaseOn;
        public bool DoorOpen => doorOpen;
        public bool LuggageOpen => luggageOpen;
        public bool WipersOn => wipersOn;
        public int LightStage => lightStage;
        public bool ParkingLightsOn => lightStage >= 1;
        public bool HeadlightsOn => lightStage >= 2;
        public bool CabinLightsOn => cabinLightsOn;
        public bool ParkingBrakeOn => parkingBrakeOn;
        public bool EngineRunning => engineRunning;
        public bool IsCranking => isCranking;
        private const float CrankDurationSec = 1.45f;
        public bool IsElectricalPowerOn => engineRunning || isCranking;
        public float CrankProgress01 => isCranking ? Mathf.Clamp01(1f - crankTimer / CrankDurationSec) : (engineRunning ? 1f : 0f);
        public int RetarderStage => retarderStage;
        public bool CruiseControlOn => cruiseControlOn;
        public float CruiseTargetKmh => cruiseTargetKmh;
        public int IndicatorState => indicatorState;
        public bool LeftIndicatorActive => indicatorState == -1 || indicatorState == 2;
        public bool RightIndicatorActive => indicatorState == 1 || indicatorState == 2;
        public bool HazardsActive => indicatorState == 2;

        // Public control toggles (used by keyboard AND interactive ETS2 cockpit/HUD buttons)
        public void ToggleEngineIgnition()
        {
            if (isCranking) return;
            if (engineRunning)
            {
                engineRunning = false;
                TurnOffAllElectricalAccessories();
                fuelPedal01 = 0f;
                engineRpm = 0f;
                GetComponent<EnaCoachG7RigController>()?.ShowHudToast("ENGINE OFF", 1.8f);
            }
            else
            {
                isCranking = true;
                crankTimer = CrankDurationSec;
                GetComponent<VolvoBusAudioDriver>()?.PlayStarterCrank();
                GetComponent<EnaCoachG7RigController>()?.ShowHudToast("STARTING ENGINE...", 1.8f);
            }
        }
        public bool IsManualGear => isManualGear;
        public int CurrentEngagedGear => isManualGear ? manualGear : currentAutoGear;

        public void ToggleAutoManualGear()
        {
            isManualGear = !isManualGear;
            if (isManualGear) manualGear = Mathf.Clamp(currentAutoGear, 1, MaxForwardGears);
            else currentAutoGear = Mathf.Clamp(manualGear, 1, MaxForwardGears);
        }
        public void ShiftGearUp()
        {
            if (!isManualGear) manualGear = Mathf.Clamp(currentAutoGear, 1, MaxForwardGears);
            isManualGear = true;
            manualGear = Mathf.Clamp(manualGear + 1, -1, MaxForwardGears);
        }
        public void ShiftGearDown()
        {
            if (!isManualGear) manualGear = Mathf.Clamp(currentAutoGear, 1, MaxForwardGears);
            isManualGear = true;
            if (manualGear == 0 && ForwardSpeedMs > 1.5f) return;
            manualGear = Mathf.Clamp(manualGear - 1, -1, MaxForwardGears);
        }
        public void ToggleDoor() => doorOpen = !doorOpen;
        public void ToggleLuggage() => luggageOpen = !luggageOpen;
        public void ToggleWipers() { if (RequireElectricalPower()) wipersOn = !wipersOn; }
        public void ToggleHeadlights()
        {
            if (!RequireElectricalPower()) return;
            lightStage = (lightStage + 1) % 3; // ETS2 3-stage light switch: OFF -> PARKING -> HEADLIGHTS
            headlightsOn = lightStage >= 2;
        }
        public void ToggleParkingLights()
        {
            if (!RequireElectricalPower()) return;
            lightStage = (lightStage == 1) ? 0 : 1;
            headlightsOn = false;
        }
        public void ToggleCabinLights() { if (RequireElectricalPower()) cabinLightsOn = !cabinLightsOn; }
        public void ToggleLeftSignal()
        {
            if (!RequireElectricalPower()) return;
            indicatorState = (indicatorState == -1) ? 0 : -1;
            blinkEpoch = Time.time;
            blinkPhaseOn = indicatorState != 0;
            GetComponent<EnaCoachG7RigController>()?.ShowHudToast(indicatorState == -1 ? "◄ LEFT INDICATOR ON" : "INDICATORS OFF", 1.2f);
        }
        public void ToggleRightSignal()
        {
            if (!RequireElectricalPower()) return;
            indicatorState = (indicatorState == 1) ? 0 : 1;
            blinkEpoch = Time.time;
            blinkPhaseOn = indicatorState != 0;
            GetComponent<EnaCoachG7RigController>()?.ShowHudToast(indicatorState == 1 ? "RIGHT INDICATOR ON ►" : "INDICATORS OFF", 1.2f);
        }
        public void ToggleHazards()
        {
            if (!RequireElectricalPower()) return;
            indicatorState = (indicatorState == 2) ? 0 : 2;
            blinkEpoch = Time.time;
            blinkPhaseOn = indicatorState != 0;
            GetComponent<EnaCoachG7RigController>()?.ShowHudToast(indicatorState == 2 ? "▲ HAZARD LIGHTS ON" : "HAZARD LIGHTS OFF", 1.4f);
        }
        public void ToggleParkingBrake()
        {
            parkingBrakeOn = !parkingBrakeOn;
            if (parkingBrakeOn) cruiseControlOn = false;
        }
        public void CycleRetarder() { if (RequireElectricalPower()) retarderStage = (retarderStage + 1) % 3; }
        public void ToggleCruiseControl()
        {
            if (cruiseControlOn)
            {
                cruiseControlOn = false;
            }
            else if (!parkingBrakeOn && ForwardSpeedMs > 4f)
            {
                cruiseControlOn = true;
                cruiseTargetKmh = Mathf.Clamp(CurrentSpeedKmh, 30f, maxSpeedKmh);
            }
        }

        void Start()
        {
            hasRigController = GetComponent<EnaCoachG7RigController>() != null;
            if (busRigidbody == null) busRigidbody = GetComponent<Rigidbody>();
            if (busRigidbody != null)
            {
                // Real touring coach center of mass so air-ride softly dips on braking & rolls naturally in curves
                busRigidbody.centerOfMass = ets2CoachPhysicsMode ? new Vector3(0f, 0.36f, 0.15f) : centerOfMassOffset;
                busRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
                if (ets2CoachPhysicsMode)
                {
                    busRigidbody.linearDamping = 0.014f;
                    busRigidbody.angularDamping = 0.85f;
                }
            }
            if (ets2CoachPhysicsMode)
            {
                antiRollStiffness = antiRollUpgrade;
                // Authentic 16.5t Scania K440iB DC13 440hp Marcopolo G7: stately heavy-coach acceleration (0-100 km/h ~28-34s),
                // smooth 12-speed Opticruise pulling power on steep Kenyan escarpments, strong progressive pneumatic air brakes!
                motorTorque = 1950f * torqueUpgradeMult;
                brakeTorque = 56000f;
                maxSpeedKmh = maxSpeedUpgrade;
                maxSteerAngle = 44f;
                highSpeedSteerAngle = 11.5f;
            }

            // Configure high-precision PhysX vehicle substeps, planted tire grip & plush pneumatic air-ride!
            WheelCollider[] allWcs = { wc_FL1, wc_FR1, wc_FL2, wc_FR2, wc_RL1, wc_RR1, wc_RL2, wc_RR2 };
            Transform[] allVis = { vis_FL1, vis_FR1, vis_FL2, vis_FR2, vis_RL1, vis_RR1, vis_RL2, vis_RR2 };
            for (int i = 0; i < allWcs.Length; i++)
            {
                if (allWcs[i] != null)
                {
                    allWcs[i].ConfigureVehicleSubsteps(5f, 12, 15);
                    allWcs[i].wheelDampingRate = ets2CoachPhysicsMode ? 0.35f : 0.08f;
                    if (ets2CoachPhysicsMode)
                    {
                        allWcs[i].suspensionDistance = 0.34f;
                        allWcs[i].forceAppPointDistance = 0.22f;
                        var sp = allWcs[i].suspensionSpring;
                        sp.spring = i < 4 ? 76000f : 82000f;
                        sp.damper = 11500f;
                        sp.targetPosition = 0.44f;
                        allWcs[i].suspensionSpring = sp;
                        // High-grip touring coach radial tires (eliminates Narok hairpin skidding & incline wheelspin!)
                        var ff = allWcs[i].forwardFriction;
                        ff.extremumSlip = 0.35f; ff.extremumValue = 1.25f;
                        ff.asymptoteSlip = 0.75f; ff.asymptoteValue = 0.98f;
                        ff.stiffness = 1.85f;
                        allWcs[i].forwardFriction = ff;
                        var sf = allWcs[i].sidewaysFriction;
                        sf.extremumSlip = 0.26f; sf.extremumValue = 1.28f;
                        sf.asymptoteSlip = 0.55f; sf.asymptoteValue = 1.05f;
                        sf.stiffness = i < 4 ? 2.45f : (i < 6 ? 2.35f : 2.25f);
                        allWcs[i].sidewaysFriction = sf;
                    }
                }
                if (allVis[i] != null)
                {
                    wheelBaseLocalPos[i] = allVis[i].localPosition;
                    wheelSmoothY[i] = allVis[i].localPosition.y;
                    wheelPosInit[i] = true;
                }
            }

            if (frontDoorHinge != null) doorClosedRot = frontDoorHinge.localRotation;
            if (steeringWheel != null) steerBaseRot = steeringWheel.localRotation;

            if (luggageBayHinges != null && luggageBayHinges.Length > 0)
            {
                luggageClosedRots = new Quaternion[luggageBayHinges.Length];
                for (int i = 0; i < luggageBayHinges.Length; i++)
                {
                    if (luggageBayHinges[i] != null)
                        luggageClosedRots[i] = luggageBayHinges[i].localRotation;
                }
            }

            if (wiperPivots != null && wiperPivots.Length > 0)
            {
                wiperBaseX = new float[wiperPivots.Length];
                for (int i = 0; i < wiperPivots.Length; i++)
                {
                    if (wiperPivots[i] != null)
                        wiperBaseX[i] = wiperPivots[i].localEulerAngles.x;
                }
            }

            // Warm dipped anti-glare low-beam headlights (never wash out people or vehicles ahead!) & start ALL lights OFF!
            if (headlightBeams != null)
            {
                for (int i = 0; i < headlightBeams.Length; i++)
                {
                    var l = headlightBeams[i];
                    if (l == null) continue;
                    l.intensity = 195f;
                    l.range = 60f;
                    l.spotAngle = 58f;
                    l.innerSpotAngle = 18f;
                    l.color = new Color(1f, 0.95f, 0.86f);
                    l.transform.localRotation = Quaternion.Euler(13f, 0f, 0f);
                }
            }
            lightStage = 0;
            headlightsOn = false;
            cabinLightsOn = false;
            UpdateLights();
        }

        void Update()
        {
            HandleInputs();
            AnimateDoorsAndLuggage();
            AnimateWipers();
            UpdateLights();
            UpdateTelemetry();
        }

        void FixedUpdate()
        {
            HandleDriving();
        }

        void LateUpdate()
        {
            UpdateAllWheelVisuals();
        }

        private bool KeyDown(KeyCode legacyKey)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                return legacyKey switch
                {
                    KeyCode.O => kb.oKey.wasPressedThisFrame,
                    KeyCode.L => kb.lKey.wasPressedThisFrame,
                    KeyCode.Y => kb.yKey.wasPressedThisFrame,
                    KeyCode.K => kb.kKey.wasPressedThisFrame,
                    KeyCode.H => kb.hKey.wasPressedThisFrame,
                    KeyCode.I => kb.iKey.wasPressedThisFrame,
                    KeyCode.Q => kb.qKey.wasPressedThisFrame,
                    KeyCode.E => kb.eKey.wasPressedThisFrame,
                    KeyCode.Z => kb.zKey.wasPressedThisFrame,
                    KeyCode.C => kb.cKey.wasPressedThisFrame,
                    KeyCode.R => kb.rKey.wasPressedThisFrame,
                    KeyCode.P => kb.pKey.wasPressedThisFrame,
                    KeyCode.U => kb.uKey.wasPressedThisFrame,
                    KeyCode.M => kb.mKey.wasPressedThisFrame,
                    KeyCode.N => kb.nKey.wasPressedThisFrame,
                    KeyCode.J => kb.jKey.wasPressedThisFrame,
                    KeyCode.X => kb.xKey.wasPressedThisFrame,
                    KeyCode.F5 => kb.f5Key.wasPressedThisFrame,
                    KeyCode.F6 => kb.f6Key.wasPressedThisFrame,
                    KeyCode.PageUp => kb.pageUpKey.wasPressedThisFrame,
                    KeyCode.PageDown => kb.pageDownKey.wasPressedThisFrame,
                    _ => false
                };
            }
            return false;
#else
            return Input.GetKeyDown(legacyKey);
#endif
        }

        private bool HornHeld()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.hKey.isPressed;
#else
            return Input.GetKey(KeyCode.H);
#endif
        }

        private bool BrakeHeld()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.spaceKey.isPressed;
#else
            return Input.GetKey(KeyCode.Space);
#endif
        }

        private float ReadThrottle()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return 0f;
            float v = 0f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
            return v;
#else
            return Input.GetAxis("Vertical");
#endif
        }

        private float ReadSteer()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return 0f;
            float h = 0f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
            return h;
#else
            return Input.GetAxis("Horizontal");
#endif
        }

        void HandleInputs()
        {
            if (engineOffPromptCooldown > 0f) engineOffPromptCooldown -= Time.deltaTime;
            if (isCranking)
            {
                crankTimer -= Time.deltaTime;
                float crankTargetRpm = 290f + Mathf.Sin(Time.time * 28f) * 55f;
                engineRpm = Mathf.Lerp(engineRpm, crankTargetRpm, Time.deltaTime * 10f);
                if (crankTimer <= 0f) { isCranking = false; engineRunning = true; engineRpm = 1040f; }
            }
            if (playerOnFoot || EnaCoachUpgradeAndEconomy.AnyModalOpenStatic)
            {
                isHornHeldNow = false;
                GetComponent<VolvoBusAudioDriver>()?.SetHornHeld(false);
                return;
            }
            if (KeyDown(KeyCode.U)) ToggleEngineIgnition();
            if (KeyDown(KeyCode.PageUp) || (!EnaCoachKenyaMapBridge.IsActiveMapBridge && KeyDown(KeyCode.M))) ShiftGearUp();
            if (KeyDown(KeyCode.PageDown) || (!EnaCoachKenyaMapBridge.IsActiveMapBridge && KeyDown(KeyCode.N))) ShiftGearDown();
            if (KeyDown(KeyCode.F5)) ToggleAutoManualGear();
            isHornHeldNow = IsElectricalPowerOn && HornHeld();
            var audioDrv = GetComponent<VolvoBusAudioDriver>();
            if (audioDrv != null)
            {
                audioDrv.SetHornHeld(isHornHeldNow);
                if (KeyDown(KeyCode.F6)) audioDrv.CycleHornProfile();
            }
            if (KeyDown(KeyCode.N) && EnaCoachKenyaMapBridge.IsActiveMapBridge)
                GetComponent<EnaCoachG7RigController>()?.CycleRadioStation();
            if (KeyDown(KeyCode.O)) ToggleDoor();
            if (KeyDown(KeyCode.Y)) ToggleLuggage();
            if (KeyDown(KeyCode.L)) ToggleHeadlights();
            if (KeyDown(KeyCode.K)) ToggleWipers();
            if (KeyDown(KeyCode.I)) ToggleCabinLights();
            if (KeyDown(KeyCode.Q)) ToggleLeftSignal();
            if (KeyDown(KeyCode.E)) ToggleRightSignal();
            if (KeyDown(KeyCode.Z)) ToggleHazards();
            if (KeyDown(KeyCode.P)) ToggleParkingBrake();
            if (KeyDown(KeyCode.J)) CycleRetarder();
            if (KeyDown(KeyCode.X)) ToggleCruiseControl();
            if (KeyDown(KeyCode.R)) ResetUpright();
        }

        public void ResetUpright()
        {
            if (busRigidbody == null) return;
            busRigidbody.linearVelocity = Vector3.zero;
            busRigidbody.angularVelocity = Vector3.zero;
            Vector3 pos = transform.position;
            pos.y = Mathf.Max(pos.y, 0.25f);
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        }

        void HandleDriving()
        {
            bool locked = playerOnFoot || EnaCoachUpgradeAndEconomy.AnyModalOpenStatic;
            float rawInput = locked ? 0f : (Mathf.Abs(scriptThrottleOverride) > 0.01f ? scriptThrottleOverride : ReadThrottle());
            float rawSteer = locked ? 0f : (Mathf.Abs(scriptSteerOverride) > 0.01f ? Mathf.Clamp(scriptSteerOverride, -1f, 1f) : ReadSteer());
            bool spaceBrake = !locked && (scriptBrakeOverride || BrakeHeld());
            float fdt = Time.fixedDeltaTime;

            float rawFuel = rawInput > 0f ? rawInput : 0f;
            float rawBrakeKey = rawInput < 0f ? -rawInput : 0f;

            if (spaceBrake || rawBrakeKey > 0.1f || parkingBrakeOn)
                cruiseControlOn = false;

            float speedKmh = CurrentSpeedKmh;
            float fwdMs = ForwardSpeedMs;

            if (cruiseControlOn && rawFuel < 0.05f && !spaceBrake && rawBrakeKey < 0.05f)
            {
                float err = cruiseTargetKmh - speedKmh;
                rawFuel = Mathf.Clamp(err * 0.10f, 0f, 0.85f);
            }

            // Normal real-bus / ETS2 progressive service braking:
            // - Pressing [S]/[Down] while moving forward OR holding [Space] brakes ONLY while actively held.
            // - Releasing [S]/[Down] or [Space] IMMEDIATELY releases the air brakes so the bus glides freely!
            // - Holding [S] continuously through 0 km/h holds cleanly at stop (never slams into reverse until [S] is released and pressed again).
            bool brakingWithS = false;
            bool brakingWithWWhileReversing = false;

            if (rawFuel > 0.05f && !engineRunning && !isCranking && engineOffPromptCooldown <= 0f)
            {
                engineOffPromptCooldown = 3.0f;
                GetComponent<EnaCoachG7RigController>()?.ShowHudToast("ENGINE IS OFF — PRESS [U] TO START SCANIA ENGINE!", 2.4f);
            }

            if (rawFuel > 0.05f && !spaceBrake)
            {
                brakeToStopLatched = false;
                wantsReverseFromStop = false;
                if (parkingBrakeOn && engineRunning) parkingBrakeOn = false;
                if (fwdMs < -0.4f) brakingWithWWhileReversing = true;
            }
            else if (spaceBrake)
            {
                wantsReverseFromStop = false;
                if (fwdMs > 0.25f) brakeToStopLatched = true;
            }
            else if (rawBrakeKey > 0.05f)
            {
                if (fwdMs > 0.25f)
                {
                    brakingWithS = true;
                    brakeToStopLatched = true;
                    wantsReverseFromStop = false;
                }
                else if (brakeToStopLatched)
                {
                    // Still holding [S] after braking down to 0 km/h -> stay gently stopped until [S] is released once
                    brakingWithS = true;
                    wantsReverseFromStop = false;
                }
                else
                {
                    wantsReverseFromStop = true;
                }
            }
            else
            {
                // Pedal released -> immediately clear reverse guard & release service brakes!
                brakeToStopLatched = false;
                wantsReverseFromStop = false;
            }

            float fuelTarget = (spaceBrake || parkingBrakeOn || (rawFuel > 0.05f && fwdMs < -0.4f)) ? 0f : rawFuel;
            float fuelUpRate = ets2CoachPhysicsMode ? (BusStageZone.AnyPlayerInsideStage ? 0.22f : 0.26f) : 3.2f; // Heavy realistic Scania DC13 electronic accelerator ramp!
            float fuelDownRate = ets2CoachPhysicsMode ? 2.4f : 5.5f;
            fuelPedal01 = Mathf.MoveTowards(fuelPedal01, fuelTarget, (fuelTarget > fuelPedal01 ? fuelUpRate : fuelDownRate) * fdt);
            throttleInput = wantsReverseFromStop ? -rawBrakeKey : fuelPedal01;

            // Smooth, responsive ETS2 hydraulic power steering (single-layer filter, brisk counter-steer,
            // no cubic dead-zone, natural caster return, polite highway-only LKA, Ackermann + rear-tag axle!)
            float speed01 = Mathf.Clamp01(speedKmh / Mathf.Max(40f, maxSpeedKmh));
            if (ets2CoachPhysicsMode)
            {
                float hiT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(12f, 95f, speedKmh));
                bool hasInput = Mathf.Abs(rawSteer) > 0.05f;
                bool isCounterSteer = hasInput && Mathf.Abs(rawSteerInput) > 0.04f && Mathf.Sign(rawSteer) != Mathf.Sign(rawSteerInput);
                float sens = Mathf.Clamp(steerSensitivityMult, 0.5f, 1.8f);
                float steerCmd = Mathf.Clamp(rawSteer * sens, -1f, 1f);
                float turnInRate = Mathf.Lerp(2.35f, 1.05f, hiT) * sens;
                float counterRate = Mathf.Lerp(4.20f, 2.80f, hiT) * sens;
                float returnRate = speedKmh < 2.0f
                    ? 0.45f
                    : Mathf.Lerp(1.35f, 2.95f, Mathf.Clamp01(speedKmh / 65f));
                float rate = hasInput ? (isCounterSteer ? counterRate : turnInRate) : returnRate;
                rawSteerInput = Mathf.MoveTowards(rawSteerInput, steerCmd, rate * fdt);

                // Gentle ETS2 non-linearity: predictable micro-corrections immediately, smooth ramp to full lock
                float absS = Mathf.Abs(rawSteerInput);
                float curved = Mathf.Sign(rawSteerInput) * Mathf.Lerp(absS, absS * absS, 0.42f);
                driverSteer = curved;

                // Polite Highway-Only Opt-In Lane-Keep Assist: NEVER fights the driver, signals, sharp Narok corners, steep grades, roundabouts or stations!
                float assistTarget = 0f;
                float curSlopeAbs = Mathf.Abs(transform.forward.y);
                if (laneKeepAssistEnabled && !hasInput && indicatorState == 0 && speedKmh >= 32f && fwdMs > 6.5f &&
                    curSlopeAbs < 0.045f && !parkingBrakeOn && !isBraking && !BusStageZone.AnyPlayerInsideStage &&
                    !BusStageZone.IsNearAnyStation(transform.position, 70f) && EnaCoachKenyaMapBridge.IsActiveMapBridge)
                {
                    if (laneKeepLockTimer > 0f)
                    {
                        laneKeepLockTimer -= fdt;
                        if (KenyaNetworkData.FindNearestRoadPoint(transform.position, out Vector3 lp, out Vector3 lf, out float ld) && ld < 9.5f)
                        {
                            Vector3 fDir = Vector3.Dot(lf, transform.forward) >= 0f ? lf : -lf;
                            fDir.y = 0f; fDir.Normalize();
                            Vector3 rDir = Vector3.Cross(Vector3.up, fDir).normalized;
                            float signedLat = Vector3.Dot(transform.position - lp, rDir);
                            laneKeepTargetOffset = signedLat < 0.8f ? Mathf.Clamp(signedLat, -6.8f, -2.8f) : Mathf.Clamp(signedLat, 2.8f, 6.8f);
                        }
                    }
                    else
                    {
                        Vector2 pXZ = new(transform.position.x, transform.position.z);
                        if (KenyaNetworkData.IsClearOfAllRoundabouts(pXZ, 24f) &&
                            KenyaNetworkData.FindNearestRoadPoint(transform.position, out Vector3 rp, out Vector3 rf, out float rd) && rd < 9.5f)
                        {
                            Vector3 fDir = Vector3.Dot(rf, transform.forward) >= 0f ? rf : -rf;
                            fDir.y = 0f;
                            if (fDir.sqrMagnitude > 0.01f)
                            {
                                fDir.Normalize();
                                Vector3 rDir = Vector3.Cross(Vector3.up, fDir).normalized;
                                Vector3 busF = transform.forward; busF.y = 0f; busF.Normalize();
                                Vector3 curveFwd = fDir;
                                if (KenyaNetworkData.FindNearestRoadPoint(transform.position + busF * Mathf.Lerp(14f, 22f, speed01), out _, out Vector3 af, out float ad) && ad < 12f)
                                {
                                    Vector3 aDir = Vector3.Dot(af, busF) >= 0f ? af : -af;
                                    aDir.y = 0f;
                                    if (aDir.sqrMagnitude > 0.01f) curveFwd = Vector3.Slerp(fDir, aDir.normalized, 0.45f);
                                }
                                float signedLat = Vector3.Dot(transform.position - rp, rDir);
                                float latErr = laneKeepTargetOffset - signedLat;
                                float lookAhead = Mathf.Lerp(18f, 36f, speed01);
                                float desiredYawErr = Mathf.Atan2(latErr, lookAhead) * Mathf.Rad2Deg;
                                float headingErr = Vector3.SignedAngle(busF, curveFwd, Vector3.up);
                                // Yield immediately on tight Narok/Mai Mahiu bends (> 18 deg) so steering is 100% in the driver's hands!
                                if (Mathf.Abs(headingErr) < 18f)
                                    assistTarget = Mathf.Clamp((headingErr * 0.72f + desiredYawErr) / Mathf.Max(12f, maxSteerAngle * 0.75f), -0.18f, 0.18f);
                            }
                        }
                    }
                }
                else
                {
                    laneKeepLockTimer = 0.75f;
                }
                laneKeepSteerSmooth = Mathf.Lerp(laneKeepSteerSmooth, assistTarget, 1f - Mathf.Exp(-7.5f * fdt));
                float combinedTarget = Mathf.Clamp(curved + laneKeepSteerSmooth, -1f, 1f);
                smoothedSteer = Mathf.SmoothDamp(smoothedSteer, combinedTarget, ref steerDampVel, 0.045f, 10f, fdt);

                // Authentic ETS2 auto-canceling turn signals when steering straightens after a turn!
                if (indicatorState == -1 || indicatorState == 1)
                {
                    if ((indicatorState == 1 && driverSteer > 0.28f) || (indicatorState == -1 && driverSteer < -0.28f))
                        signalTurnCommitted = true;
                    else if (signalTurnCommitted && Mathf.Abs(driverSteer) < 0.07f)
                    {
                        indicatorState = 0;
                        signalTurnCommitted = false;
                    }
                }
                else signalTurnCommitted = false;
            }
            else
            {
                float steerRate = Mathf.Abs(rawSteer) > 0.05f ? Mathf.Lerp(4.2f, 2.2f, speed01) : 6.5f;
                smoothedSteer = Mathf.MoveTowards(smoothedSteer, rawSteer, steerRate * fdt);
                driverSteer = smoothedSteer;
            }

            // Full 46 deg terminal lock up to 12 km/h, gliding smoothly to confident 12.5 deg at 95+ km/h!
            float allowedSteer = ets2CoachPhysicsMode
                ? Mathf.Lerp(maxSteerAngle, highSpeedSteerAngle, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(12f, 95f, speedKmh)))
                : Mathf.Lerp(maxSteerAngle, highSpeedSteerAngle, speed01);

            float steer1 = smoothedSteer * allowedSteer;
            float steerL = steer1, steerR = steer1;
            if (ets2CoachPhysicsMode && Mathf.Abs(steer1) > 0.25f)
            {
                // True Ackermann geometry (wheelbase 6.8m, track 2.2m) — eliminates low-speed tire scrub/understeer
                float rad = Mathf.Abs(steer1) * Mathf.Deg2Rad;
                float turnR = 6.8f / Mathf.Tan(rad);
                float inner = Mathf.Atan(6.8f / Mathf.Max(2.0f, turnR - 1.1f)) * Mathf.Rad2Deg;
                float outer = Mathf.Atan(6.8f / (turnR + 1.1f)) * Mathf.Rad2Deg;
                if (steer1 > 0f) { steerR = Mathf.Min(inner, 52f); steerL = outer; }
                else             { steerL = -Mathf.Min(inner, 52f); steerR = -outer; }
            }
            float steer2 = smoothedSteer * (allowedSteer * 0.55f);

            // Real Scania K440 IB 6x2*4 rear-tag axle counter-steering (-5.5 deg strictly for low-speed parking < 22 km/h, zero when braking!)
            float tagSteer = 0f;
            if (ets2CoachPhysicsMode && !isBraking)
            {
                float tagFactor = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14f, 28f, speedKmh));
                tagSteer = -smoothedSteer * 5.5f * tagFactor;
            }

            if (wc_FL1 != null) wc_FL1.steerAngle = steerL;
            if (wc_FR1 != null) wc_FR1.steerAngle = steerR;
            if (wc_FL2 != null) wc_FL2.steerAngle = steer2;
            if (wc_FR2 != null) wc_FR2.steerAngle = steer2;
            if (wc_RL2 != null) wc_RL2.steerAngle = tagSteer;
            if (wc_RR2 != null) wc_RR2.steerAngle = tagSteer;

            // Proportional visual steering wheel angle matching real front-wheel deflection (+/-540 deg full parking lock, calm at highway speed!)
            visualSteerWheelDeg = Mathf.Clamp((steer1 / Mathf.Max(10f, maxSteerAngle)) * 540f, -540f, 540f);

            if (steeringWheel != null && !hasRigController)
                steeringWheel.localRotation = steerBaseRot * Quaternion.Euler(0f, 0f, -visualSteerWheelDeg);

            isBraking = spaceBrake || brakingWithS || brakingWithWWhileReversing;
            float brakeBuildRate = ets2CoachPhysicsMode ? 2.65f : 3.0f;
            float brakeReleaseRate = ets2CoachPhysicsMode ? 6.5f : 7.0f;
            if (isBraking || parkingBrakeOn)
                brakePressure01 = Mathf.MoveTowards(brakePressure01, 1f, brakeBuildRate * fdt);
            else
                brakePressure01 = Mathf.MoveTowards(brakePressure01, 0f, brakeReleaseRate * fdt);

            float smoothBrakeCurve = Mathf.SmoothStep(0f, 1f, brakePressure01);

            if (gearShiftPauseTimer > 0f) gearShiftPauseTimer = Mathf.Max(0f, gearShiftPauseTimer - fdt);
            if (gearShiftCooldownTimer > 0f) gearShiftCooldownTimer = Mathf.Max(0f, gearShiftCooldownTimer - fdt);

            // Road morphology: measure true longitudinal slope (+ = uphill escarpment climb, - = downhill descent)
            float slopeSin = Mathf.Clamp(transform.forward.y, -0.28f, 0.28f);

            // Always track Scania 12-Speed Opticruise Automatic gear with luxurious hysteresis, smooth shift timing & hill-grade awareness!
            if (!isManualGear)
            {
                if (speedKmh < 2.2f || wantsReverseFromStop || fwdMs < -0.4f)
                {
                    currentAutoGear = 1;
                }
                else
                {
                    // Gentle part-throttle shifts slightly earlier & quieter; climbing steep escarpments holds lower gears longer & downshifts promptly!
                    float ecoBias = Mathf.Lerp(-1.8f, 1.0f, fuelPedal01);
                    float slopeBias = Mathf.Clamp(slopeSin * 85f, -3.0f, 14.0f);
                    if (currentAutoGear < MaxForwardGears && speedKmh >= (GearUpshiftKmh[currentAutoGear] + ecoBias + slopeBias) && gearShiftCooldownTimer <= 0f)
                    {
                        currentAutoGear++;
                        gearShiftPauseTimer = OpticruiseShiftDuration; // 0.62s silky Opticruise torque-blended shift!
                        gearShiftCooldownTimer = slopeSin > 0.018f ? 1.85f : 2.60f;
                    }
                    else if (currentAutoGear > 1 && speedKmh <= (GearDownshiftKmh[currentAutoGear] + Mathf.Max(0f, slopeBias * 0.90f)) && gearShiftCooldownTimer <= 0f)
                    {
                        currentAutoGear--;
                        gearShiftPauseTimer = OpticruiseShiftDuration * 0.50f;
                        gearShiftCooldownTimer = slopeSin > 0.018f ? 0.70f : 1.45f;
                    }
                }
            }

            float torque = 0f;
            if (engineRunning && !isCranking && !parkingBrakeOn && !isBraking)
            {
                if (isManualGear)
                {
                    if (fuelPedal01 > 0.02f)
                    {
                        if (manualGear == -1 && speedKmh < 22f)
                            torque = -fuelPedal01 * (motorTorque * 0.65f);
                        else if (manualGear >= 1 && speedKmh < GearMaxKmh[Mathf.Clamp(manualGear, 1, MaxForwardGears)])
                        {
                            int mg = Mathf.Clamp(manualGear, 1, MaxForwardGears);
                            float gMult = ets2CoachPhysicsMode ? GearTorqueMult[mg] : 1.0f;
                            torque = fuelPedal01 * Mathf.Lerp(0.42f, 1.0f, fuelPedal01) * gMult * motorTorque;
                        }
                    }
                }
                else if (fuelPedal01 > 0.02f)
                {
                    bool inStationYard = BusStageZone.AnyPlayerInsideStage;
                    float roadCapKmh = Mathf.Min(maxSpeedKmh, customGovernorKmh > 60f ? customGovernorKmh : maxSpeedKmh);
                    float effMaxKmh = inStationYard ? 35f : roadCapKmh;
                    if (speedKmh < effMaxKmh)
                    {
                        if (ets2CoachPhysicsMode)
                        {
                            // Authentic Scania DC13 440hp 14.5t luxury coach 12-speed torque curve (stately smooth pull across D1..D12!)
                            // Silky cosine S-curve clutch torque blend during Opticruise gear changes (zero abrupt jerk!)
                            float clutchFactor = 1.0f;
                            if (gearShiftPauseTimer > 0f)
                            {
                                float shiftT = 1f - Mathf.Clamp01(gearShiftPauseTimer / OpticruiseShiftDuration);
                                float dip = Mathf.Sin(shiftT * Mathf.PI); // Smooth 0 -> 1 -> 0 bell curve!
                                clutchFactor = Mathf.Lerp(1.0f, 0.56f, dip);
                            }
                            // Soft Kenyan NTSA electronic speed-governor taper (and smooth 35 km/h yard limit strictly inside terminal gates!)
                            float taperSpan = inStationYard ? 5f : 8f;
                            float govTaper = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(effMaxKmh - taperSpan, effMaxKmh, speedKmh));
                            float dieselCurve = Mathf.Lerp(0.42f, 1.0f, Mathf.SmoothStep(0f, 1f, fuelPedal01));
                            torque = fuelPedal01 * dieselCurve * GearTorqueMult[Mathf.Clamp(currentAutoGear, 1, MaxForwardGears)] * motorTorque * clutchFactor * govTaper;
                        }
                        else
                        {
                            float dieselCurve = Mathf.Lerp(0.42f, 1.0f, fuelPedal01);
                            torque = fuelPedal01 * dieselCurve * motorTorque;
                        }
                    }
                }
                else if (wantsReverseFromStop && rawBrakeKey > 0.02f && speedKmh < 26f)
                {
                    torque = -rawBrakeKey * (motorTorque * 0.68f);
                }
            }

            if (wc_RL1 != null) wc_RL1.motorTorque = torque;
            if (wc_RR1 != null) wc_RR1.motorTorque = torque;
            if (wc_RL2 != null) wc_RL2.motorTorque = torque;
            if (wc_RR2 != null) wc_RR2.motorTorque = torque;

            // Real Scania Opticruise hydraulic retarder: automatically suspends whenever driver steps on gas [W],
            // smoothly slows the 14.5t coach on rear driven axles only when foot is lifted off accelerator!
            bool retarderApplying = !parkingBrakeOn && !isBraking && retarderStage > 0 && fuelPedal01 < 0.08f && speedKmh > 10f;
            float retarderBrake = retarderApplying
                ? (retarderStage == 2 ? brakeTorque * 0.14f : brakeTorque * 0.07f)
                : 0f;
            float serviceBrakeTorque = spaceBrake
                ? brakeTorque * Mathf.Lerp(0.14f, 1.00f, smoothBrakeCurve)
                : brakeTorque * Mathf.Lerp(0.08f, 0.78f, smoothBrakeCurve);
            float baseBrake = parkingBrakeOn
                ? brakeTorque * 1.25f
                : (isBraking ? serviceBrakeTorque
                             : (speedKmh < 0.85f && torque == 0f ? brakeTorque * 0.38f : 0f));

            ApplyBrake(wc_FL1, baseBrake); ApplyBrake(wc_FR1, baseBrake);
            ApplyBrake(wc_FL2, baseBrake); ApplyBrake(wc_FR2, baseBrake);
            float rearBrake = Mathf.Max(baseBrake, retarderBrake);
            ApplyBrake(wc_RL1, rearBrake); ApplyBrake(wc_RR1, rearBrake);
            ApplyBrake(wc_RL2, rearBrake); ApplyBrake(wc_RR2, rearBrake);

            // Authentic heavy-coach hill-climb reserve (climbs steep escarpments steadily ~48-68 km/h instead of rocketing like a car!)
            if (ets2CoachPhysicsMode && busRigidbody != null && !parkingBrakeOn && !isBraking)
            {
                float effMax = Mathf.Min(maxSpeedKmh, customGovernorKmh > 60f ? customGovernorKmh : maxSpeedKmh);
                if (slopeSin > 0.012f && engineRunning && !isCranking && fuelPedal01 > 0.15f && speedKmh < effMax - 4f)
                {
                    float gearReserve = Mathf.Lerp(1.22f, 0.90f, (currentAutoGear - 1f) / Mathf.Max(1f, MaxForwardGears - 1f));
                    float climbBoost = busRigidbody.mass * 9.81f * slopeSin * fuelPedal01 * 0.62f * gearReserve;
                    busRigidbody.AddForce(transform.forward * climbBoost, ForceMode.Force);
                }
            }

            // Gentle realistic gradual coasting + highway aero drag + subtle corner tire scrub so a 16.5t coach feels weighty!
            if (busRigidbody != null && !isBraking && !parkingBrakeOn && speedKmh > 0.9f)
            {
                Vector3 vel = busRigidbody.linearVelocity;
                Vector3 horiz = new(vel.x, 0f, vel.z);
                float spMs = horiz.magnitude;
                float cornerScrub = ets2CoachPhysicsMode ? (0.28f * smoothedSteer * smoothedSteer * spMs) : 0f;
                bool steepDownhill = slopeSin < -0.025f;
                float decel = torque == 0f
                    ? (ets2CoachPhysicsMode ? ((steepDownhill ? 0.12f : 0.20f) + 0.00058f * spMs * spMs) : (0.24f + 0.00075f * spMs * spMs))
                    : (ets2CoachPhysicsMode && !steepDownhill && speedKmh > 48f ? (0.00046f * (spMs - 13f) * (spMs - 13f)) : 0f);
                decel += cornerScrub;
                if (decel > 0.0001f)
                {
                    Vector3 nextH = Vector3.MoveTowards(horiz, Vector3.zero, decel * fdt);
                    busRigidbody.linearVelocity = new Vector3(nextH.x, vel.y, nextH.z);
                }
            }

            // Electronic Stability Control (ESC) + Yaw-Rate Damping + Lateral Slip Correction
            // Eliminates uncontrollable Narok corner spinouts & drifting away from steering input!
            if (ets2CoachPhysicsMode && busRigidbody != null && !parkingBrakeOn && speedKmh > 12f)
            {
                Vector3 vel = busRigidbody.linearVelocity;
                Vector3 fwdFlat = transform.forward; fwdFlat.y = 0f;
                if (fwdFlat.sqrMagnitude > 0.01f)
                {
                    fwdFlat.Normalize();
                    Vector3 rightFlat = Vector3.Cross(Vector3.up, fwdFlat).normalized;
                    float latVel = Vector3.Dot(vel, rightFlat);
                    if (Mathf.Abs(latVel) > 0.35f)
                    {
                        float killLat = Mathf.Clamp(latVel * 3.8f, -9.5f, 9.5f);
                        busRigidbody.AddForce(-rightFlat * (busRigidbody.mass * killLat), ForceMode.Force);
                    }
                    // Smoothly damp runaway yaw spin beyond commanded turn rate
                    Vector3 ang = busRigidbody.angularVelocity;
                    float maxExpectedYaw = (Mathf.Abs(smoothedSteer) * 0.95f + 0.18f);
                    if (Mathf.Abs(ang.y) > maxExpectedYaw)
                    {
                        ang.y = Mathf.MoveTowards(ang.y, Mathf.Sign(ang.y) * maxExpectedYaw, 3.5f * fdt);
                        busRigidbody.angularVelocity = ang;
                    }
                }
            }

            // Reliable downhill ABS service braking assist (guarantees crisp predictable stopping even on steep Mai Mahiu / Narok slopes!)
            if (ets2CoachPhysicsMode && busRigidbody != null && isBraking && speedKmh > 3.5f)
            {
                Vector3 vel = busRigidbody.linearVelocity;
                Vector3 horiz = new(vel.x, 0f, vel.z);
                float absDecel = spaceBrake ? Mathf.Lerp(2.8f, 6.4f, smoothBrakeCurve) : Mathf.Lerp(2.1f, 4.9f, smoothBrakeCurve);
                Vector3 slowed = Vector3.MoveTowards(horiz, Vector3.zero, absDecel * fdt);
                busRigidbody.linearVelocity = new Vector3(slowed.x, vel.y, slowed.z);
            }

            // Velvet final-stop cushion + rock-steady parked hold so boarding passengers NEVER rock or nudge the standing bus!
            if (busRigidbody != null && torque == 0f && ((isBraking && speedKmh < 5.5f) || speedKmh < 0.7f))
            {
                if ((parkingBrakeOn || BusStageZone.AnyPlayerInsideStage) && speedKmh < 0.45f && fuelPedal01 < 0.02f && !wantsReverseFromStop)
                {
                    busRigidbody.linearVelocity = Vector3.zero;
                    busRigidbody.angularVelocity = Vector3.zero;
                }
                else
                {
                    Vector3 vel = busRigidbody.linearVelocity;
                    Vector3 horiz = new(vel.x, 0f, vel.z);
                    float dampRate = isBraking ? Mathf.Lerp(3.2f, 7.2f, smoothBrakeCurve) : 2.4f;
                    Vector3 damped = Vector3.MoveTowards(horiz, Vector3.zero, dampRate * fdt);
                    busRigidbody.linearVelocity = new Vector3(damped.x, vel.y, damped.z);
                }
            }

            // Active anti-roll bars on all 4 axles + speed downforce so the double-decker stays planted
            ApplyAntiRollAxle(wc_FL1, wc_FR1);
            ApplyAntiRollAxle(wc_FL2, wc_FR2);
            ApplyAntiRollAxle(wc_RL1, wc_RR1);
            ApplyAntiRollAxle(wc_RL2, wc_RR2);

            if (busRigidbody != null && speedKmh > 10f)
            {
                float downforce = ets2CoachPhysicsMode ? speedKmh * 34f : speedKmh * 65f;
                busRigidbody.AddForce(-transform.up * downforce, ForceMode.Force);
            }

            // Gentle plush ETS2 air-ride float (heave trimmed 70% so tires stay firmly planted in Narok corners!)
            if (ets2CoachPhysicsMode && busRigidbody != null)
            {
                if (speedKmh > 4.0f)
                {
                    float move01 = Mathf.Clamp01((speedKmh - 4.0f) / 52f) * (1f - Mathf.Clamp01(Mathf.Abs(smoothedSteer) * 1.4f));
                    airRideSwellPhase += fdt * Mathf.Lerp(2.0f, 3.8f, move01);
                    float heave = (Mathf.Sin(airRideSwellPhase) * 2800f + Mathf.Sin(airRideSwellPhase * 0.58f + 1.1f) * 1400f) * move01;
                    float pitchSwell = Mathf.Sin(airRideSwellPhase * 0.74f + 0.8f) * 2200f * move01;
                    float rollSwell = Mathf.Sin(airRideSwellPhase * 0.52f + 2.0f) * 900f * move01;
                    busRigidbody.AddForce(transform.up * heave, ForceMode.Force);
                    busRigidbody.AddForceAtPosition(transform.up * pitchSwell, transform.TransformPoint(new Vector3(0f, 0.5f, 4.6f)), ForceMode.Force);
                    busRigidbody.AddForceAtPosition(transform.up * -pitchSwell, transform.TransformPoint(new Vector3(0f, 0.5f, -4.6f)), ForceMode.Force);
                    busRigidbody.AddForceAtPosition(transform.up * rollSwell, transform.TransformPoint(new Vector3(1.1f, 0.5f, 0f)), ForceMode.Force);
                    busRigidbody.AddForceAtPosition(transform.up * -rollSwell, transform.TransformPoint(new Vector3(-1.1f, 0.5f, 0f)), ForceMode.Force);
                }

                // Authentic luxury coach pneumatic air-brake nose dip & acceleration squat!
                float brakeDip = (isBraking && speedKmh > 1.5f) ? Mathf.Clamp01(speedKmh / 28f) * smoothBrakeCurve * 5800f : 0f;
                float accelSquat = (!isBraking && torque > 100f) ? Mathf.Clamp01(fuelPedal01) * 2800f : 0f;
                float netPitch = accelSquat - brakeDip;
                if (Mathf.Abs(netPitch) > 10f)
                {
                    busRigidbody.AddForceAtPosition(transform.up * netPitch, transform.TransformPoint(new Vector3(0f, 0.5f, 4.6f)), ForceMode.Force);
                    busRigidbody.AddForceAtPosition(transform.up * -netPitch, transform.TransformPoint(new Vector3(0f, 0.5f, -4.6f)), ForceMode.Force);
                }
            }
        }

        private void ApplyAntiRollAxle(WheelCollider wL, WheelCollider wR)
        {
            if (busRigidbody == null || wL == null || wR == null) return;
            float travelL = 1f;
            float travelR = 1f;
            bool groundedL = wL.GetGroundHit(out WheelHit hitL);
            bool groundedR = wR.GetGroundHit(out WheelHit hitR);
            if (groundedL)
                travelL = Mathf.Clamp01((-wL.transform.InverseTransformPoint(hitL.point).y - wL.radius) / Mathf.Max(0.05f, wL.suspensionDistance));
            if (groundedR)
                travelR = Mathf.Clamp01((-wR.transform.InverseTransformPoint(hitR.point).y - wR.radius) / Mathf.Max(0.05f, wR.suspensionDistance));

            float diff = travelL - travelR;
            if (Mathf.Abs(diff) < 0.015f) return;
            float antiRollForce = diff * antiRollStiffness;
            if (groundedL) busRigidbody.AddForceAtPosition(wL.transform.up * -antiRollForce, wL.transform.position);
            if (groundedR) busRigidbody.AddForceAtPosition(wR.transform.up * antiRollForce, wR.transform.position);
        }

        private void UpdateTelemetry()
        {
            float dt = Time.deltaTime;
            float speedKmh = CurrentSpeedKmh;
            float fwdMs = ForwardSpeedMs;

            int gear;
            if (parkingBrakeOn)
            {
                gearLabel = "P";
                gear = 0;
            }
            else if (isManualGear)
            {
                gear = manualGear;
                gearLabel = gear == -1 ? "R" : (gear == 0 ? "N" : "M" + gear);
            }
            else if (fwdMs < -0.4f || (speedKmh < 1.5f && throttleInput < -0.05f))
            {
                gearLabel = "R";
                gear = -1;
            }
            else if (speedKmh < 0.8f && Mathf.Abs(throttleInput) < 0.05f)
            {
                gearLabel = "N";
                gear = 0;
            }
            else
            {
                gear = Mathf.Clamp(currentAutoGear, 1, MaxForwardGears);
                gearLabel = "D" + gear;
            }

            float targetRpm;
            if (gear > 0)
            {
                int gi = Mathf.Clamp(gear, 1, MaxForwardGears);
                float gMin = GearMaxKmh[gi - 1] * 0.68f;
                float gMax = GearMaxKmh[gi];
                float gearFrac = Mathf.InverseLerp(gMin, gMax, speedKmh);
                // Real Scania DC13 12-speed Opticruise revs smoothly 1040 -> 1860 RPM (D12 overdrive highway cruise ~1450 RPM!)
                float topRpm = gi >= 12 ? 1620f : (gi >= 10 ? 1740f : 1860f);
                float shiftDip = 0f;
                if (gearShiftPauseTimer > 0f)
                {
                    float st = 1f - Mathf.Clamp01(gearShiftPauseTimer / OpticruiseShiftDuration);
                    shiftDip = -360f * Mathf.Sin(st * Mathf.PI);
                }
                targetRpm = Mathf.Lerp(1040f, topRpm, gearFrac) + Mathf.Max(0f, throttleInput) * 130f + shiftDip;
            }
            else if (gear == -1)
            {
                targetRpm = Mathf.Lerp(820f, 1780f, Mathf.Clamp01(speedKmh / 26f));
            }
            else
            {
                targetRpm = 680f + Mathf.Abs(throttleInput) * 460f;
            }
            if (!engineRunning && !isCranking)
            {
                engineRpm = Mathf.MoveTowards(engineRpm, 0f, dt * 650f);
            }
            else if (!isCranking)
            {
                engineRpm = Mathf.Lerp(engineRpm, Mathf.Clamp(targetRpm, 640f, 2100f), dt * (ets2CoachPhysicsMode ? 3.0f : 6.5f));
            }

            // Pneumatic air-brake tank pressure (dips under heavy braking, recharges smoothly at engine RPM)
            float targetAir = IsBraking ? 6.8f : (engineRunning ? 8.5f : 7.8f);
            float airRate = IsBraking ? 0.65f : 0.35f;
            airPressureBar = Mathf.MoveTowards(airPressureBar, targetAir, airRate * dt);

            if (speedKmh > 1f)
            {
                float kmStep = (speedKmh / 3600f) * dt;
                odometerKm += kmStep;
                float gradeFuelMult = 1f + Mathf.Clamp(transform.forward.y * 5f, -0.3f, 0.9f);
                fuelPercent = Mathf.Max(2f, fuelPercent - kmStep * 0.42f * gradeFuelMult * fuelBurnMult);
                conditionPercent = Mathf.Max(15f, conditionPercent - kmStep * 0.025f * wearMult);
                dirtPercent = Mathf.Clamp(dirtPercent + kmStep * 1.15f * dirtMult, 0f, 100f);
            }
        }

        private void OnCollisionEnter(Collision col)
        {
            if (!ets2CoachPhysicsMode || col == null || Time.time - lastCollisionDamageTime < 1.0f) return;
            float imp = col.relativeVelocity.magnitude;
            if (imp <= 6.5f) return;
            if (col.contactCount > 0 && col.GetContact(0).normal.y > 0.65f) return; // Ignore road/ground bumps
            lastCollisionDamageTime = Time.time;
            float dmg = Mathf.Clamp((imp - 6.5f) * 1.2f * wearMult, 0.5f, 8f);
            conditionPercent = Mathf.Max(12f, conditionPercent - dmg);
        }

        private static void ApplyBrake(WheelCollider wc, float brake)
        {
            if (wc != null) wc.brakeTorque = brake;
        }

        void UpdateAllWheelVisuals()
        {
            SyncWheel(wc_FL1, vis_FL1, 0); SyncWheel(wc_FR1, vis_FR1, 1);
            SyncWheel(wc_FL2, vis_FL2, 2); SyncWheel(wc_FR2, vis_FR2, 3);
            SyncWheel(wc_RL1, vis_RL1, 4); SyncWheel(wc_RR1, vis_RR1, 5);
            SyncWheel(wc_RL2, vis_RL2, 6); SyncWheel(wc_RR2, vis_RR2, 7);
        }

        void SyncWheel(WheelCollider col, Transform vis, int idx)
        {
            if (col == null || vis == null) return;
            if (ets2CoachPhysicsMode && wheelPosInit[idx] && vis.parent != null)
            {
                // Lock wheel X/Z directly to interpolated coach chassis (eliminates 50 Hz WheelCollider fore-aft vibration!)
                Vector3 basePos = wheelBaseLocalPos[idx];
                float targetY = basePos.y - col.suspensionDistance * 0.45f;
                if (col.GetGroundHit(out WheelHit hit))
                {
                    float hitLocalY = vis.parent.InverseTransformPoint(hit.point).y;
                    targetY = Mathf.Clamp(hitLocalY + col.radius, basePos.y - col.suspensionDistance * 0.55f, basePos.y + col.suspensionDistance * 0.45f);
                }
                float yAlpha = 1f - Mathf.Exp(-20f * Time.deltaTime);
                wheelSmoothY[idx] = Mathf.Lerp(wheelSmoothY[idx], targetY, yAlpha);
                vis.localPosition = new(basePos.x, wheelSmoothY[idx], basePos.z);

                wheelSpinDeg[idx] = (wheelSpinDeg[idx] + col.rpm * 6f * Time.deltaTime) % 360f;
                vis.localRotation = Quaternion.Euler(0f, col.steerAngle, 0f) * Quaternion.Euler(wheelSpinDeg[idx], 0f, 0f);
                return;
            }
            col.GetWorldPose(out Vector3 pos, out Quaternion rot);
            vis.position = pos;
            vis.rotation = rot;
        }

        void AnimateDoorsAndLuggage()
        {
            doorLerp = Mathf.MoveTowards(doorLerp, doorOpen ? 1f : 0f, Time.deltaTime * doorSpeed);
            if (frontDoorHinge != null)
                frontDoorHinge.localRotation = doorClosedRot * Quaternion.Euler(0f, -doorLerp * 85f, 0f);

            luggageLerp = Mathf.MoveTowards(luggageLerp, luggageOpen ? 1f : 0f, Time.deltaTime * doorSpeed);
            if (luggageBayHinges != null && luggageClosedRots != null)
            {
                for (int i = 0; i < luggageBayHinges.Length; i++)
                {
                    Transform hinge = luggageBayHinges[i];
                    if (hinge == null) continue;
                    float dir = hinge.localPosition.x > 0f ? 1f : -1f;
                    hinge.localRotation = luggageClosedRots[i] * Quaternion.Euler(0f, 0f, dir * luggageLerp * 95f);
                }
            }
        }

        void AnimateWipers()
        {
            if (wiperPivots == null || wiperBaseX == null) return;
            if (wipersOn) wiperTimer += Time.deltaTime * 4.2f;
            else wiperTimer = Mathf.MoveTowards(wiperTimer, 0f, Time.deltaTime * 5f);

            float angle = wipersOn ? (0.5f - 0.5f * Mathf.Cos(wiperTimer)) * 52f : 0f;
            for (int i = 0; i < wiperPivots.Length; i++)
            {
                if (wiperPivots[i] != null)
                    wiperPivots[i].localRotation = Quaternion.Euler(wiperBaseX[i], 0f, -18f + angle);
            }
        }

        void UpdateLights()
        {
            bool powerOn = IsElectricalPowerOn;
            bool braking = powerOn && BrakeLightsActive;
            bool headOn = powerOn && HeadlightsOn;
            bool parkOn = powerOn && ParkingLightsOn;
            blinkPhaseOn = powerOn && indicatorState != 0 && (Mathf.FloorToInt(Mathf.Max(0f, Time.time - blinkEpoch) * 2.5f) % 2 == 0);

            SetEmission(headlightMat, Color.white, headOn ? 4f : (parkOn ? 1.2f : 0f));
            SetEmission(taillightMat, Color.red, braking ? 6f : (parkOn ? 1.8f : 0f));
            SetEmission(cabinLightMat, new Color(1f, 0.95f, 0.85f), (powerOn && cabinLightsOn) ? 2.5f : 0f);

            if (headlightBeams != null)
            {
                for (int i = 0; i < headlightBeams.Length; i++)
                {
                    if (headlightBeams[i] != null)
                        headlightBeams[i].enabled = headOn;
                }
            }

            bool leftActive = powerOn && LeftIndicatorActive && blinkPhaseOn;
            bool rightActive = powerOn && RightIndicatorActive && blinkPhaseOn;

            SetEmission(indicatorLeftMat, new Color(1f, 0.45f, 0f), leftActive ? 5f : 0f);
            SetEmission(indicatorRightMat, new Color(1f, 0.45f, 0f), rightActive ? 5f : 0f);
        }

        void SetEmission(Material mat, Color color, float intensity)
        {
            if (mat == null) return;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * intensity);
        }
    }
}
