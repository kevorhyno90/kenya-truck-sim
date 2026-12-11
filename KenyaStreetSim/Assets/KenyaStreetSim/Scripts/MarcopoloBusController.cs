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
        private float throttleInput = 0f;
        private float fuelPedal01 = 0f;
        private float brakePressure01 = 0f;
        private bool isBraking = false;
        private bool brakeToStopLatched = false;
        private bool wantsReverseFromStop = false;
        private int currentAutoGear = 1;
        private float gearShiftPauseTimer = 0f;
        private bool signalTurnCommitted = false;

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

        private bool headlightsOn = true;
        private bool cabinLightsOn = true;
        private bool parkingBrakeOn = false;
        private bool engineRunning = true;
        private bool isCranking = false;
        private float crankTimer = 0f;
        private bool isManualGear = false;
        private int manualGear = 1;
        private int retarderStage = 0; // 0 = Off, 1 = 50%, 2 = Full
        private bool cruiseControlOn = false;
        private float cruiseTargetKmh = 80f;
        private int indicatorState = 0; // -1 = Left, 0 = Off, 1 = Right, 2 = Hazard
        private bool blinkPhaseOn = false;

        // ETS2 Dashboard Telemetry
        private float engineRpm = 680f;
        private float airPressureBar = 8.4f;
        private float fuelPercent = 88.5f;
        private float odometerKm = 1428.4f;
        private string gearLabel = "N";
        private static readonly float[] GearMaxKmh = { 0f, 18f, 31f, 45f, 61f, 78f, 95f, 112f, 128f };

        private Quaternion doorClosedRot;
        private Quaternion[] luggageClosedRots;
        private Quaternion steerBaseRot;

        public float CurrentSpeedKmh => busRigidbody != null ? busRigidbody.linearVelocity.magnitude * 3.6f : 0f;
        public float ForwardSpeedMs => busRigidbody != null ? Vector3.Dot(busRigidbody.linearVelocity, transform.forward) : 0f;
        public float EngineRpm => engineRpm;
        public float AirPressureBar => airPressureBar;
        public float FuelPercent => fuelPercent;
        public float OdometerKm => odometerKm;
        public string GearLabel => gearLabel;
        public float SmoothedSteer => smoothedSteer;
        public float ThrottleInput => throttleInput;
        public bool IsBraking => isBraking || parkingBrakeOn;
        public bool BlinkPhaseOn => blinkPhaseOn;
        public bool DoorOpen => doorOpen;
        public bool LuggageOpen => luggageOpen;
        public bool WipersOn => wipersOn;
        public bool HeadlightsOn => headlightsOn;
        public bool CabinLightsOn => cabinLightsOn;
        public bool ParkingBrakeOn => parkingBrakeOn;
        public bool EngineRunning => engineRunning;
        public bool IsCranking => isCranking;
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
                cruiseControlOn = false;
                fuelPedal01 = 0f;
            }
            else
            {
                isCranking = true;
                crankTimer = 1.90f;
                GetComponent<VolvoBusAudioDriver>()?.PlayStarterCrank();
            }
        }
        public void ShiftGearUp()
        {
            isManualGear = true;
            manualGear = Mathf.Clamp(manualGear + 1, -1, 8);
        }
        public void ShiftGearDown()
        {
            isManualGear = true;
            if (manualGear == 0 && ForwardSpeedMs > 1.5f) return;
            manualGear = Mathf.Clamp(manualGear - 1, -1, 8);
        }
        public void ToggleDoor() => doorOpen = !doorOpen;
        public void ToggleLuggage() => luggageOpen = !luggageOpen;
        public void ToggleWipers() => wipersOn = !wipersOn;
        public void ToggleHeadlights() => headlightsOn = !headlightsOn;
        public void ToggleCabinLights() => cabinLightsOn = !cabinLightsOn;
        public void ToggleLeftSignal() => indicatorState = (indicatorState == -1) ? 0 : -1;
        public void ToggleRightSignal() => indicatorState = (indicatorState == 1) ? 0 : 1;
        public void ToggleHazards() => indicatorState = (indicatorState == 2) ? 0 : 2;
        public void ToggleParkingBrake()
        {
            parkingBrakeOn = !parkingBrakeOn;
            if (parkingBrakeOn) cruiseControlOn = false;
        }
        public void CycleRetarder() => retarderStage = (retarderStage + 1) % 3;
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
            if (busRigidbody == null) busRigidbody = GetComponent<Rigidbody>();
            if (busRigidbody != null)
            {
                // Low center of mass so the tall 14.5t double-decker stays planted in high-speed turns
                busRigidbody.centerOfMass = centerOfMassOffset;
            }

            // Ultra-low bearing wheel damping so releasing gas pedal lets the 14.5t coach coast smoothly & gradually!
            WheelCollider[] allWcs = { wc_FL1, wc_FR1, wc_FL2, wc_FR2, wc_RL1, wc_RR1, wc_RL2, wc_RR2 };
            for (int i = 0; i < allWcs.Length; i++)
                if (allWcs[i] != null) allWcs[i].wheelDampingRate = 0.04f;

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
                    _ => false
                };
            }
            return false;
#else
            return Input.GetKeyDown(legacyKey);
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
            if (isCranking)
            {
                crankTimer -= Time.deltaTime;
                if (crankTimer <= 0f) { isCranking = false; engineRunning = true; engineRpm = 720f; }
            }
            if (KeyDown(KeyCode.U)) ToggleEngineIgnition();
            if (KeyDown(KeyCode.M)) ShiftGearUp();
            if (KeyDown(KeyCode.N)) ShiftGearDown();
            if (KeyDown(KeyCode.H)) GetComponent<VolvoBusAudioDriver>()?.PlayRealAirHorn();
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
            float rawInput = ReadThrottle();
            float rawSteer = ReadSteer();
            bool spaceBrake = BrakeHeld();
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

            // Real-bus brake-to-stop latch: pressing brake stops smoothly to 0 km/h and holds (never slams into reverse!)
            if (rawFuel > 0.05f && !spaceBrake)
            {
                brakeToStopLatched = false;
                wantsReverseFromStop = false;
                if (parkingBrakeOn) parkingBrakeOn = false;
            }
            else if (spaceBrake)
            {
                brakeToStopLatched = true;
                wantsReverseFromStop = false;
            }
            else if (rawBrakeKey > 0.05f)
            {
                if (fwdMs > 0.25f)
                {
                    brakeToStopLatched = true;
                    wantsReverseFromStop = false;
                }
                else if (!brakeToStopLatched)
                {
                    wantsReverseFromStop = true;
                }
            }
            else
            {
                if (speedKmh < 1.2f) brakeToStopLatched = false;
                wantsReverseFromStop = false;
            }

            float fuelTarget = (spaceBrake || parkingBrakeOn || (rawFuel > 0.05f && fwdMs < -0.4f)) ? 0f : rawFuel;
            float fuelUpRate = ets2CoachPhysicsMode ? 1.55f : 3.2f;
            float fuelDownRate = ets2CoachPhysicsMode ? 3.8f : 5.5f;
            fuelPedal01 = Mathf.MoveTowards(fuelPedal01, fuelTarget, (fuelTarget > fuelPedal01 ? fuelUpRate : fuelDownRate) * fdt);
            throttleInput = wantsReverseFromStop ? -rawBrakeKey : fuelPedal01;

            // Smooth ETS2 progressive hydraulic power steering (silky near center for effortless 100 km/h lane-keeping!)
            float speed01 = Mathf.Clamp01(speedKmh / Mathf.Max(40f, maxSpeedKmh));
            if (ets2CoachPhysicsMode)
            {
                float turnInRate = Mathf.Lerp(1.65f, 0.88f, speed01);
                float returnRate = Mathf.Lerp(2.20f, 3.40f, speed01);
                float rate = Mathf.Abs(rawSteer) > 0.05f ? turnInRate : returnRate;
                rawSteerInput = Mathf.MoveTowards(rawSteerInput, rawSteer, rate * fdt);
                // Non-linear ETS2 cubic sensitivity curve: ultra-fine precision on highway, full lock in terminals!
                float absS = Mathf.Abs(rawSteerInput);
                smoothedSteer = Mathf.Sign(rawSteerInput) * (0.42f * absS + 0.58f * absS * absS);

                // Authentic ETS2 auto-canceling turn signals when steering straightens after a turn!
                if (indicatorState == -1 || indicatorState == 1)
                {
                    if ((indicatorState == 1 && smoothedSteer > 0.28f) || (indicatorState == -1 && smoothedSteer < -0.28f))
                        signalTurnCommitted = true;
                    else if (signalTurnCommitted && Mathf.Abs(smoothedSteer) < 0.07f)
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
            }
            float allowedSteer = Mathf.Lerp(maxSteerAngle, highSpeedSteerAngle, ets2CoachPhysicsMode ? Mathf.Pow(speed01, 0.72f) : speed01);

            // Twin-Axle Steering (2nd front axle turns at 55% of 1st axle)
            float steer1 = smoothedSteer * allowedSteer;
            float steer2 = smoothedSteer * (allowedSteer * 0.55f);

            if (wc_FL1 != null) wc_FL1.steerAngle = steer1;
            if (wc_FR1 != null) wc_FR1.steerAngle = steer1;
            if (wc_FL2 != null) wc_FL2.steerAngle = steer2;
            if (wc_FR2 != null) wc_FR2.steerAngle = steer2;

            if (steeringWheel != null)
                steeringWheel.localRotation = steerBaseRot * Quaternion.Euler(0f, 0f, -smoothedSteer * 450f);

            isBraking = spaceBrake || brakeToStopLatched || (rawFuel > 0.05f && fwdMs < -0.4f);
            if (isBraking || parkingBrakeOn)
                brakePressure01 = Mathf.MoveTowards(brakePressure01, 1f, 2.6f * fdt);
            else
                brakePressure01 = Mathf.MoveTowards(brakePressure01, 0f, 4.6f * fdt);

            float smoothBrakeCurve = Mathf.SmoothStep(0f, 1f, brakePressure01);

            if (gearShiftPauseTimer > 0f) gearShiftPauseTimer = Mathf.Max(0f, gearShiftPauseTimer - fdt);

            float torque = 0f;
            if (engineRunning && !isCranking && !parkingBrakeOn && !isBraking)
            {
                if (isManualGear)
                {
                    if (fuelPedal01 > 0.02f)
                    {
                        if (manualGear == -1 && speedKmh < 26f)
                            torque = -fuelPedal01 * (motorTorque * 0.58f);
                        else if (manualGear >= 1 && speedKmh < GearMaxKmh[Mathf.Clamp(manualGear, 1, 8)])
                            torque = fuelPedal01 * Mathf.Lerp(0.42f, 1.0f, fuelPedal01) * motorTorque;
                    }
                }
                else if (fuelPedal01 > 0.02f && speedKmh < maxSpeedKmh)
                {
                    if (ets2CoachPhysicsMode)
                    {
                        // Authentic Scania DC13 410hp 8-Speed Opticruise Gearbox with gear-ratio torque curve & 0.28s shift clutch pause!
                        int desiredGear = 8;
                        for (int g = 1; g <= 8; g++)
                        {
                            if (speedKmh <= GearMaxKmh[g] - 1.5f) { desiredGear = g; break; }
                        }
                        if (desiredGear != currentAutoGear && speedKmh > 6f)
                        {
                            if (desiredGear > currentAutoGear) gearShiftPauseTimer = 0.28f; // Realistic Opticruise upshift clutch dip!
                            currentAutoGear = desiredGear;
                        }
                        else if (speedKmh < 4f) currentAutoGear = 1;

                        // Authentic diesel torque multiplier per gear (strong smooth pull in D1-D3, long highway legs in D6-D8)
                        float[] gearTorqueMult = { 0f, 1.42f, 1.26f, 1.12f, 0.98f, 0.86f, 0.76f, 0.68f, 0.60f };
                        float clutchFactor = gearShiftPauseTimer > 0f ? 0.14f : 1.0f;
                        float dieselCurve = Mathf.Lerp(0.48f, 1.0f, Mathf.SmoothStep(0f, 1f, fuelPedal01));
                        torque = fuelPedal01 * dieselCurve * gearTorqueMult[Mathf.Clamp(currentAutoGear, 1, 8)] * motorTorque * clutchFactor;
                    }
                    else
                    {
                        float dieselCurve = Mathf.Lerp(0.42f, 1.0f, fuelPedal01);
                        torque = fuelPedal01 * dieselCurve * motorTorque;
                    }
                }
                else if (wantsReverseFromStop && rawBrakeKey > 0.02f && speedKmh < 26f)
                {
                    torque = -rawBrakeKey * (motorTorque * 0.52f);
                }
            }

            if (wc_RL1 != null) wc_RL1.motorTorque = torque;
            if (wc_RR1 != null) wc_RR1.motorTorque = torque;
            if (wc_RL2 != null) wc_RL2.motorTorque = torque;
            if (wc_RR2 != null) wc_RR2.motorTorque = torque;

            // Smooth progressive all-wheel pneumatic air brakes + retarder + natural gradual coasting on gas release
            float retarderBrake = (!parkingBrakeOn && !isBraking && retarderStage > 0 && speedKmh > 8f)
                ? (retarderStage == 2 ? brakeTorque * 0.24f : brakeTorque * 0.12f)
                : 0f;
            float brake = parkingBrakeOn
                ? brakeTorque * 1.25f
                : (isBraking ? brakeTorque * Mathf.Lerp(0.16f, 1.0f, smoothBrakeCurve)
                             : (speedKmh < 0.85f && torque == 0f ? brakeTorque * 0.38f : retarderBrake));

            ApplyBrake(wc_FL1, brake); ApplyBrake(wc_FR1, brake);
            ApplyBrake(wc_FL2, brake); ApplyBrake(wc_FR2, brake);
            ApplyBrake(wc_RL1, brake); ApplyBrake(wc_RR1, brake);
            ApplyBrake(wc_RL2, brake); ApplyBrake(wc_RR2, brake);

            // Gentle realistic gradual coasting when gas pedal is released (true 14.5-ton highway momentum glide!)
            if (busRigidbody != null && !isBraking && !parkingBrakeOn && torque == 0f && speedKmh > 0.9f)
            {
                Vector3 vel = busRigidbody.linearVelocity;
                Vector3 horiz = new(vel.x, 0f, vel.z);
                float spMs = horiz.magnitude;
                float decel = ets2CoachPhysicsMode
                    ? (0.11f + 0.00032f * spMs * spMs)
                    : (0.24f + 0.00075f * spMs * spMs);
                Vector3 nextH = Vector3.MoveTowards(horiz, Vector3.zero, decel * fdt);
                busRigidbody.linearVelocity = new Vector3(nextH.x, vel.y, nextH.z);
            }

            // Velvet final-stop cushion so the coach stops smoothly at 0.0 km/h with zero jitter or creep
            if (busRigidbody != null && torque == 0f && ((isBraking && speedKmh < 5.5f) || speedKmh < 0.7f))
            {
                Vector3 vel = busRigidbody.linearVelocity;
                Vector3 horiz = new(vel.x, 0f, vel.z);
                float dampRate = isBraking ? Mathf.Lerp(2.8f, 6.2f, smoothBrakeCurve) : 2.2f;
                Vector3 damped = Vector3.MoveTowards(horiz, Vector3.zero, dampRate * fdt);
                busRigidbody.linearVelocity = new Vector3(damped.x, vel.y, damped.z);
            }

            // Active anti-roll bars on all 4 axles + speed downforce so the double-decker stays planted
            ApplyAntiRollAxle(wc_FL1, wc_FR1);
            ApplyAntiRollAxle(wc_FL2, wc_FR2);
            ApplyAntiRollAxle(wc_RL1, wc_RR1);
            ApplyAntiRollAxle(wc_RL2, wc_RR2);

            if (busRigidbody != null && speedKmh > 10f)
            {
                busRigidbody.AddForce(-transform.up * (speedKmh * 65f), ForceMode.Force);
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
                travelL = (-wL.transform.InverseTransformPoint(hitL.point).y - wL.radius) / Mathf.Max(0.05f, wL.suspensionDistance);
            if (groundedR)
                travelR = (-wR.transform.InverseTransformPoint(hitR.point).y - wR.radius) / Mathf.Max(0.05f, wR.suspensionDistance);

            float antiRollForce = (travelL - travelR) * antiRollStiffness;
            if (groundedL) busRigidbody.AddForceAtPosition(wL.transform.up * -antiRollForce, wL.transform.position);
            if (groundedR) busRigidbody.AddForceAtPosition(wR.transform.up * antiRollForce, wR.transform.position);
        }

        private void UpdateTelemetry()
        {
            float dt = Time.deltaTime;
            float speedKmh = CurrentSpeedKmh;
            float fwdMs = ForwardSpeedMs;

            int gear;
            if (parkingBrakeOn || (speedKmh < 0.8f && Mathf.Abs(throttleInput) < 0.05f))
            {
                gearLabel = parkingBrakeOn ? "P" : "N";
                gear = 0;
            }
            else if (fwdMs < -0.4f || (speedKmh < 1.5f && throttleInput < -0.05f))
            {
                gearLabel = "R";
                gear = -1;
            }
            else
            {
                gear = 8;
                for (int g = 1; g <= 8; g++)
                {
                    if (speedKmh <= GearMaxKmh[g]) { gear = g; break; }
                }
                gearLabel = "D" + gear;
            }

            float targetRpm;
            if (gear > 0)
            {
                float gMin = GearMaxKmh[gear - 1] * 0.62f;
                float gMax = GearMaxKmh[gear];
                float gearFrac = Mathf.InverseLerp(gMin, gMax, speedKmh);
                targetRpm = Mathf.Lerp(920f, 2250f, gearFrac) + Mathf.Max(0f, throttleInput) * 280f;
            }
            else if (gear == -1)
            {
                targetRpm = Mathf.Lerp(820f, 1950f, Mathf.Clamp01(speedKmh / 26f));
            }
            else
            {
                targetRpm = 680f + Mathf.Abs(throttleInput) * 520f;
            }
            engineRpm = Mathf.Lerp(engineRpm, Mathf.Clamp(targetRpm, 640f, 2650f), dt * 6.5f);

            // Pneumatic air-brake tank pressure (dips under heavy braking, recharges smoothly at engine RPM)
            float targetAir = IsBraking ? 6.8f : 8.5f;
            float airRate = IsBraking ? 0.65f : 0.35f;
            airPressureBar = Mathf.MoveTowards(airPressureBar, targetAir, airRate * dt);

            if (speedKmh > 1f)
            {
                float kmStep = (speedKmh / 3600f) * dt;
                odometerKm += kmStep;
                fuelPercent = Mathf.Max(5f, fuelPercent - kmStep * 0.35f);
            }
        }

        private static void ApplyBrake(WheelCollider wc, float brake)
        {
            if (wc != null) wc.brakeTorque = brake;
        }

        void UpdateAllWheelVisuals()
        {
            SyncWheel(wc_FL1, vis_FL1); SyncWheel(wc_FR1, vis_FR1);
            SyncWheel(wc_FL2, vis_FL2); SyncWheel(wc_FR2, vis_FR2);
            SyncWheel(wc_RL1, vis_RL1); SyncWheel(wc_RR1, vis_RR1);
            SyncWheel(wc_RL2, vis_RL2); SyncWheel(wc_RR2, vis_RR2);
        }

        void SyncWheel(WheelCollider col, Transform vis)
        {
            if (col == null || vis == null) return;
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
            bool braking = IsBraking;
            blinkPhaseOn = Mathf.FloorToInt(Time.time * 2.5f) % 2 == 0;

            SetEmission(headlightMat, Color.white, headlightsOn ? 4f : 0f);
            SetEmission(taillightMat, Color.red, braking ? 6f : (headlightsOn ? 1.5f : 0f));
            SetEmission(cabinLightMat, new Color(1f, 0.95f, 0.85f), cabinLightsOn ? 2.5f : 0f);

            if (headlightBeams != null)
            {
                for (int i = 0; i < headlightBeams.Length; i++)
                {
                    if (headlightBeams[i] != null)
                        headlightBeams[i].enabled = headlightsOn;
                }
            }

            bool leftActive = LeftIndicatorActive && blinkPhaseOn;
            bool rightActive = RightIndicatorActive && blinkPhaseOn;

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
