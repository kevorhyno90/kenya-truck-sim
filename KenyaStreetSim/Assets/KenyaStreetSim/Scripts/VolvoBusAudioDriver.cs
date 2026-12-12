using UnityEngine;

#pragma warning disable IDE0130 // Unity projects omit the leading Assets/Scripts folder prefix from namespaces
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Authentic ETS2-Grade Multi-Band Scania K440iB / DC13 Marcopolo Paradiso G7 Coach Audio Engine.
    /// Uses genuine 48 kHz FMOD-extracted Scania K440iB / Marcopolo G7 ETS2 recordings from
    /// Resources/Audio/MarcopoloG7/:
    ///   - 5-band real Scania DC13 RPM crossfade (Idle 650 / 900 / 1200 / 1500 / 1900 RPM)
    ///   - Real Scania exhaust load bark, turbocharger spool, hydraulic retarder & rear differential whine
    ///   - Real coach asphalt tire roll, Marcopolo roof AC ambient hum & reverse backup alarm
    ///   - Real Scania starter crank, engine shutdown, Opticruise gearbox shifts, cuica air brakes,
    ///     maneco parking brake ON/OFF, air-dryer purge, Scania air horn, blinker relay, dash switches,
    ///     wiper sweeps, sliding driver window & pneumatic passenger plug door.
    /// </summary>
    public class VolvoBusAudioDriver : MonoBehaviour
    {
        public MarcopoloBusController bus;
        public MarcopoloTestDriveCamera camController;
        public EnaCoachG7RigController g7Rig;
        [Range(0f, 1f)] public float masterVolume = 0.88f;

        // Continuous real-time audio layers
        private AudioSource idleSrc;
        private AudioSource rpm900Src;
        private AudioSource loadSrc;
        private AudioSource rpm1500Src;
        private AudioSource highSrc;
        private AudioSource exhaustSrc;
        private AudioSource turboSrc;
        private AudioSource retarderSrc;
        private AudioSource diffSrc;
        private AudioSource tireSrc;
        private AudioSource acSrc;
        private AudioSource reverseSrc;

        // Cabin acoustic low-pass filters (dynamically open when sliding driver window [F4] opens!)
        private AudioLowPassFilter idleLp;
        private AudioLowPassFilter rpm900Lp;
        private AudioLowPassFilter loadLp;
        private AudioLowPassFilter rpm1500Lp;
        private AudioLowPassFilter highLp;
        private AudioLowPassFilter exhaustLp;
        private AudioLowPassFilter turboLp;
        private AudioLowPassFilter tireLp;
        private AudioLowPassFilter reverseLp;

        // Dedicated one-shot sources
        private AudioSource sfxSrc;
        private AudioSource relaySrc;
        private AudioSource hornSrc;
        private AudioSource switchSrc;

        // Genuine Scania K440iB / Marcopolo G7 one-shot clips
        private AudioClip clipStart;
        private AudioClip clipStop;
        private AudioClip clipBlowoff;
        private AudioClip clipAirBrake1;
        private AudioClip clipAirBrake2;
        private AudioClip clipAirDryer;
        private AudioClip clipParkOn;
        private AudioClip clipParkOff;
        private AudioClip[] clipOpticruiseShifts;
        private AudioClip clipDoor;
        private AudioClip clipHorn;
        private AudioClip clipTick;
        private AudioClip clipTock;
        private AudioClip clipSwitchLights;
        private AudioClip clipSwitchHazard;
        private AudioClip clipSwitchRetarder;
        private AudioClip clipWiperUp;
        private AudioClip clipWiperDown;
        private AudioClip clipWindowSlide;

        private bool usingRealG7CoachPack;
        private bool prevEngineRunning = true;
        private bool prevBlinkPhase;
        private bool prevBraking;
        private bool prevParkingBrake;
        private bool prevDoorOpen;
        private bool prevHazards;
        private int prevLightStage;
        private int prevRetarderStage;
        private string lastGear = "N";
        private int shiftClipIdx;
        private int brakeClipIdx;

        private float turboBoost01;
        private float prevTurboBoost01;
        private float startupDuckTimer;
        private float shutdownSpoolTimer;
        private float airDryerTimer = 26f;
        private float lastAirBrakeTime = -5f;
        private float lastBlowoffTime = -5f;
        private float lastShiftTime = -5f;

        /// <summary>True when authentic Scania K440iB Marcopolo G7 audio pack is active.</summary>
        public bool UsingRealScaniaG7Pack => usingRealG7CoachPack;

        private void Awake()
        {
            if (bus == null) bus = GetComponent<MarcopoloBusController>();
            if (g7Rig == null) g7Rig = GetComponent<EnaCoachG7RigController>();
            if (camController == null) camController = FindAnyObjectByType<MarcopoloTestDriveCamera>();

            bool preferG7 = g7Rig != null || (bus != null && bus.ets2CoachPhysicsMode);
            AudioClip g7Idle = preferG7 ? Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Engine_Idle") : null;
            usingRealG7CoachPack = g7Idle != null;

            if (usingRealG7CoachPack)
            {
                clipStart          = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Engine_Start");
                clipStop           = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Engine_Stop");
                clipBlowoff        = Resources.Load<AudioClip>("Audio/Volvo_Turbo_Blowoff");
                clipAirBrake1      = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_AirBrake_Hiss") ?? Resources.Load<AudioClip>("Audio/Volvo_AirBrake_Hiss");
                clipAirBrake2      = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_AirBrake_Hiss2") ?? clipAirBrake1;
                clipAirDryer       = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_AirDryer_Purge");
                clipParkOn         = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_ParkBrake_On");
                clipParkOff        = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_ParkBrake_Off");
                clipDoor           = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Door_Pneumatic") ?? Resources.Load<AudioClip>("Audio/Volvo_Door_Pneumatic");
                clipHorn           = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Horn_CoachAir") ?? Resources.Load<AudioClip>("Audio/Volvo_Horn_DualAir");
                clipTick           = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Indicator_Tick");
                clipTock           = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Indicator_Tock");
                clipSwitchLights   = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Switch_Lights");
                clipSwitchHazard   = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Switch_Hazard");
                clipSwitchRetarder = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Switch_Retarder");
                clipWiperUp        = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Wiper_Up");
                clipWiperDown      = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Wiper_Down");
                clipWindowSlide    = Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Window_Slide");

                clipOpticruiseShifts = new[]
                {
                    Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Opticruise_Shift1"),
                    Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Opticruise_Shift2"),
                    Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Opticruise_Shift3")
                };

                idleSrc     = MakeLoop("G7_ScaniaIdleLoop",    g7Idle, out idleLp, 1700f);
                rpm900Src   = MakeLoop("G7_Scania900Loop",     Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Engine_RPM900"), out rpm900Lp, 2200f);
                loadSrc     = MakeLoop("G7_Scania1200Loop",    Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Engine_Load"), out loadLp, 2800f);
                rpm1500Src  = MakeLoop("G7_Scania1500Loop",    Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Engine_RPM1500"), out rpm1500Lp, 3500f);
                highSrc     = MakeLoop("G7_Scania1900Loop",    Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Engine_High"), out highLp, 4200f);
                exhaustSrc  = MakeLoop("G7_ScaniaExhaustLoop", Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Exhaust_High") ?? Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Exhaust_Mid"), out exhaustLp, 2600f);
                turboSrc    = MakeLoop("G7_ScaniaTurboLoop",   Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Turbo_Spool"), out turboLp, 6200f);
                retarderSrc = MakeLoop("G7_ScaniaRetarder",    Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Retarder_Brake"), out _, 0f);
                diffSrc     = MakeLoop("G7_ScaniaDiffWhine",   Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Differential_Whine"), out _, 0f);
                tireSrc     = MakeLoop("G7_CoachTiresAsphalt", Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Tires_Asphalt"), out tireLp, 2400f);
                acSrc       = MakeLoop("G7_CoachRoofAC",       Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Coach_AC_Hum"), out _, 0f);
                reverseSrc  = MakeLoop("G7_ReverseAlarmLoop",  Resources.Load<AudioClip>("Audio/MarcopoloG7/G7_Reverse_Alarm"), out reverseLp, 2800f);
            }
            else
            {
                clipStart     = Resources.Load<AudioClip>("Audio/Volvo_Engine_Start");
                clipBlowoff   = Resources.Load<AudioClip>("Audio/Volvo_Turbo_Blowoff");
                clipAirBrake1 = Resources.Load<AudioClip>("Audio/Volvo_AirBrake_Hiss");
                clipAirBrake2 = clipAirBrake1;
                clipDoor      = Resources.Load<AudioClip>("Audio/Volvo_Door_Pneumatic");
                clipHorn      = Resources.Load<AudioClip>("Audio/Volvo_Horn_DualAir");

                idleSrc     = MakeLoop("VolvoIdleLoop",     Resources.Load<AudioClip>("Audio/Volvo_Engine_Idle"), out idleLp, 1600f);
                loadSrc     = MakeLoop("VolvoLoadLoop",     Resources.Load<AudioClip>("Audio/Volvo_Engine_Load"), out loadLp, 2400f);
                highSrc     = MakeLoop("VolvoHighLoop",     Resources.Load<AudioClip>("Audio/Volvo_Engine_High"), out highLp, 3600f);
                turboSrc    = MakeLoop("VolvoTurboLoop",    Resources.Load<AudioClip>("Audio/Volvo_Turbo_Spool"), out turboLp, 5200f);
                retarderSrc = MakeLoop("VolvoRetarderLoop", Resources.Load<AudioClip>("Audio/Volvo_Retarder_Brake"), out _, 0f);
            }

            sfxSrc    = MakeOneShot("CoachSfxOneShot");
            relaySrc  = MakeOneShot("CoachRelayOneShot");
            hornSrc   = MakeOneShot("CoachHornOneShot");
            switchSrc = MakeOneShot("CoachSwitchOneShot");

            if (bus != null)
            {
                prevEngineRunning = bus.EngineRunning;
                prevParkingBrake  = bus.ParkingBrakeOn;
                prevDoorOpen      = bus.DoorOpen;
                prevHazards       = bus.HazardsActive;
                prevLightStage    = bus.LightStage;
                prevRetarderStage = bus.RetarderStage;
                lastGear          = bus.GearLabel;
            }
        }

        private AudioSource MakeOneShot(string goName)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            return src;
        }

        private AudioSource MakeLoop(string goName, AudioClip clip, out AudioLowPassFilter lp, float cutoffHz)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.clip = clip;
            lp = cutoffHz > 0f ? go.AddComponent<AudioLowPassFilter>() : null;
            if (lp != null) lp.cutoffFrequency = cutoffHz;
            if (clip != null) src.Play();
            return src;
        }

        public void PlayWindowSlide(bool opening)
        {
            if (sfxSrc != null && clipWindowSlide != null)
            {
                sfxSrc.pitch = opening ? 1.02f : 0.94f;
                sfxSrc.PlayOneShot(clipWindowSlide, 0.58f * masterVolume);
            }
        }

        public void PlayLightSwitch()
        {
            if (switchSrc != null && clipSwitchLights != null)
            {
                switchSrc.pitch = Random.Range(0.97f, 1.03f);
                switchSrc.PlayOneShot(clipSwitchLights, 0.45f * masterVolume);
            }
        }

        public void PlayWiperSweep(bool goingUp)
        {
            if (switchSrc == null) return;
            AudioClip clip = goingUp ? clipWiperUp : clipWiperDown;
            if (clip == null) return;
            bool inCab = IsInCabin();
            switchSrc.pitch = Random.Range(0.98f, 1.02f);
            switchSrc.PlayOneShot(clip, (inCab ? 0.34f : 0.14f) * masterVolume);
        }

        public void PlayRealAirHorn()
        {
            if (hornSrc != null && clipHorn != null)
            {
                hornSrc.Stop();
                hornSrc.clip = clipHorn;
                hornSrc.volume = 0.78f * masterVolume;
                hornSrc.pitch = 1.0f;
                hornSrc.Play();
            }
            if (bus != null)
            {
                MarcopoloHighwayTraffic.NotifyPlayerHorn(bus.transform.position, bus.transform.forward);
            }
        }

        public void PlayStarterCrank()
        {
            shutdownSpoolTimer = 0f;
            if (sfxSrc != null && clipStart != null)
            {
                startupDuckTimer = 2.6f;
                sfxSrc.pitch = 1.0f;
                sfxSrc.PlayOneShot(clipStart, 0.76f * masterVolume);
            }
        }

        private void Start()
        {
            if (sfxSrc != null && clipStart != null)
            {
                startupDuckTimer = 2.6f;
                sfxSrc.pitch = 1.0f;
                sfxSrc.PlayOneShot(clipStart, 0.76f * masterVolume);
            }
        }

        private bool IsInCabin()
        {
            return g7Rig != null
                ? (g7Rig.cameraMode == 0 || g7Rig.cameraMode == 8)
                : (camController != null && camController.mode == 1);
        }

        private void Update()
        {
            if (bus == null) return;
            float dt = Time.deltaTime;
            if (startupDuckTimer > 0f) startupDuckTimer = Mathf.Max(0f, startupDuckTimer - dt);
            if (shutdownSpoolTimer > 0f) shutdownSpoolTimer = Mathf.Max(0f, shutdownSpoolTimer - dt);
            float startMask = startupDuckTimer > 0f ? Mathf.InverseLerp(2.4f, 0.35f, startupDuckTimer) : 1f;

            bool inCabin = IsInCabin();
            float windowOpen01 = g7Rig != null
                ? Mathf.Clamp01(g7Rig.DriverWindowOpenAmount + (g7Rig.driverDoorOpen ? 1f : 0f) + (bus.DoorOpen ? 0.6f : 0f))
                : 0f;

            // Cockpit switches & relay work even with ignition off!
            HandleCockpitSwitchesAndRelay(inCabin);

            // Real pneumatic passenger plug-door hiss
            if (bus.DoorOpen != prevDoorOpen)
            {
                prevDoorOpen = bus.DoorOpen;
                if (sfxSrc != null && clipDoor != null)
                {
                    sfxSrc.pitch = bus.DoorOpen ? 1.02f : 0.92f;
                    sfxSrc.PlayOneShot(clipDoor, 0.46f * masterVolume);
                }
            }

            // Real Scania parking brake lever ("Maneco" ON / OFF)
            if (bus.ParkingBrakeOn != prevParkingBrake)
            {
                prevParkingBrake = bus.ParkingBrakeOn;
                AudioClip pk = bus.ParkingBrakeOn ? clipParkOn : clipParkOff;
                if (pk != null && sfxSrc != null)
                {
                    sfxSrc.pitch = 1.0f;
                    sfxSrc.PlayOneShot(pk, 0.64f * masterVolume);
                }
                else
                {
                    PlayAirBrake();
                }
            }

            // Track Engine Ignition ON / OFF transitions — play real Scania K440 shutdown clatter on OFF!
            if (bus.EngineRunning != prevEngineRunning)
            {
                if (!bus.EngineRunning && !bus.IsCranking)
                {
                    shutdownSpoolTimer = 0.75f;
                    if (sfxSrc != null && clipStop != null)
                    {
                        sfxSrc.pitch = 1.0f;
                        sfxSrc.PlayOneShot(clipStop, 0.72f * masterVolume);
                    }
                }
                prevEngineRunning = bus.EngineRunning;
            }

            float speed = bus.CurrentSpeedKmh;

            // Coach tire roll on asphalt continues even if coasting with engine off
            UpdateTireAndAmbient(speed, inCabin, windowOpen01, bus.EngineRunning, dt);

            if (!bus.EngineRunning)
            {
                float spool = shutdownSpoolTimer > 0f ? Mathf.Clamp01(shutdownSpoolTimer / 0.75f) : 0f;
                UpdateSource(idleSrc, Mathf.Lerp(0.65f, 0.95f, spool), spool * 0.22f * masterVolume, dt);
                UpdateSource(rpm900Src, 0.85f, 0f, dt);
                UpdateSource(loadSrc, 0.85f, 0f, dt);
                UpdateSource(rpm1500Src, 0.85f, 0f, dt);
                UpdateSource(highSrc, 0.85f, 0f, dt);
                UpdateSource(exhaustSrc, 0.85f, 0f, dt);
                UpdateSource(turboSrc, 0.75f, 0f, dt);
                UpdateSource(retarderSrc, 0.80f, 0f, dt);
                UpdateSource(diffSrc, 0.80f, 0f, dt);
                UpdateSource(reverseSrc, 1.0f, 0f, dt);
                return;
            }

            float engineRpm = Mathf.Clamp(bus.EngineRpm, 550f, 2400f);
            float rpm01 = Mathf.InverseLerp(650f, 2250f, engineRpm);
            float throttle = Mathf.Clamp01(Mathf.Abs(bus.ThrottleInput));
            float load = Mathf.Clamp01(throttle * 0.78f + rpm01 * 0.34f);

            // Real Scania variable-geometry turbocharger boost lag
            float boostTarget = !bus.IsBraking
                ? Mathf.Clamp01(throttle * (0.45f + 0.55f * rpm01) + Mathf.Max(0f, rpm01 - 0.32f) * 0.45f)
                : 0f;
            turboBoost01 = Mathf.MoveTowards(
                turboBoost01,
                boostTarget,
                (boostTarget > turboBoost01 ? 1.85f : (bus.IsBraking ? 4.2f : 2.6f)) * dt);

            // Real Scania Opticruise pneumatic gearbox shift sound on gear changes!
            if (bus.GearLabel != lastGear)
            {
                if (usingRealG7CoachPack && clipOpticruiseShifts != null)
                {
                    PlayOpticruiseShift(inCabin);
                }
                else if (bus.GearLabel.StartsWith("D") && lastGear.StartsWith("D") && turboBoost01 > 0.40f)
                {
                    PlayBlowoff();
                }
                lastGear = bus.GearLabel;
            }
            else if (!usingRealG7CoachPack && !bus.IsBraking && prevTurboBoost01 > 0.68f && throttle < 0.08f && speed > 32f)
            {
                PlayBlowoff();
            }
            prevTurboBoost01 = turboBoost01;

            // Real Scania service air-brake ("cuica") exhale on foot-brake release
            if (prevBraking && !bus.IsBraking)
            {
                PlayAirBrake();
            }
            prevBraking = bus.IsBraking;

            // Periodic real Scania K440 air-dryer compressor purge sneeze while idling / slow traffic
            if (usingRealG7CoachPack && clipAirDryer != null)
            {
                airDryerTimer -= dt;
                if (airDryerTimer <= 0f)
                {
                    airDryerTimer = Random.Range(28f, 46f);
                    if (speed < 25f && sfxSrc != null)
                    {
                        sfxSrc.pitch = Random.Range(0.97f, 1.03f);
                        sfxSrc.PlayOneShot(clipAirDryer, (inCabin ? 0.32f : 0.55f) * masterVolume);
                    }
                }
            }

            if (usingRealG7CoachPack)
            {
                UpdateScaniaG7MultiBandEngine(engineRpm, rpm01, throttle, load, speed, startMask, inCabin, windowOpen01, dt);
            }
            else
            {
                UpdateLegacyVolvoEngine(rpm01, throttle, load, speed, startMask, inCabin, windowOpen01, dt);
            }

            // Real Marcopolo G7 reverse backup alarm when Reverse gear is engaged
            float revVol = bus.ReverseLightsActive ? (inCabin ? Mathf.Lerp(0.14f, 0.34f, windowOpen01) : 0.42f) : 0f;
            UpdateSource(reverseSrc, 1.0f, revVol * masterVolume, dt);
            if (reverseLp != null) reverseLp.cutoffFrequency = inCabin ? Mathf.Lerp(1600f, 5200f, windowOpen01) : 6500f;
        }

        private void HandleCockpitSwitchesAndRelay(bool inCabin)
        {
            // Real Scania blinker relay (seta_scania_on / seta_scania_off)
            bool anySignal = bus.LeftIndicatorActive || bus.RightIndicatorActive || bus.HazardsActive;
            if (anySignal && bus.BlinkPhaseOn != prevBlinkPhase && relaySrc != null)
            {
                AudioClip clickClip = bus.BlinkPhaseOn ? clipTick : clipTock;
                if (clickClip != null)
                    relaySrc.PlayOneShot(clickClip, (inCabin ? 0.44f : 0.14f) * masterVolume);
            }
            prevBlinkPhase = bus.BlinkPhaseOn;

            if (bus.LightStage != prevLightStage)
            {
                prevLightStage = bus.LightStage;
                PlayLightSwitch();
            }

            if (bus.HazardsActive != prevHazards)
            {
                prevHazards = bus.HazardsActive;
                if (switchSrc != null && clipSwitchHazard != null)
                {
                    switchSrc.pitch = 1.0f;
                    switchSrc.PlayOneShot(clipSwitchHazard, 0.48f * masterVolume);
                }
            }

            if (bus.RetarderStage != prevRetarderStage)
            {
                prevRetarderStage = bus.RetarderStage;
                if (switchSrc != null && clipSwitchRetarder != null)
                {
                    switchSrc.pitch = 1.0f;
                    switchSrc.PlayOneShot(clipSwitchRetarder, 0.46f * masterVolume);
                }
            }
        }

        private void UpdateScaniaG7MultiBandEngine(
            float engineRpm, float rpm01, float throttle, float load, float speed,
            float startMask, bool inCabin, float windowOpen01, float dt)
        {
            // 5-Band triangular crossfade matching the real Scania DC13 / K440iB recorded RPMs:
            //   Idle (650) -> 900 -> 1200 -> 1500 -> 1900+
            // Each clip stays close to its native pitch (0.78..1.30) — ZERO artificial chipmunking!
            float wIdle = 1f - Mathf.InverseLerp(680f, 940f, engineRpm);
            float w900  = BandWeight(engineRpm, 680f, 900f, 1220f);
            float w1200 = BandWeight(engineRpm, 900f, 1200f, 1520f);
            float w1500 = BandWeight(engineRpm, 1200f, 1500f, 1900f);
            float w1900 = Mathf.InverseLerp(1500f, 1900f, engineRpm);

            // Normalize sum so loudness stays velvet-smooth across every gear shift!
            float wSum = Mathf.Max(0.001f, wIdle + w900 + w1200 + w1500 + w1900);
            wIdle /= wSum;
            w900  /= wSum;
            w1200 /= wSum;
            w1500 /= wSum;
            w1900 /= wSum;

            // Load swell: engine deepens & gains presence under accelerator load, softens when coasting/braking
            float loadGain = Mathf.Lerp(0.66f, 1.08f, throttle * 0.72f + rpm01 * 0.28f) * (bus.IsBraking ? 0.72f : 1.0f);
            float extBoost = inCabin ? Mathf.Lerp(0.84f, 1.02f, windowOpen01) : 1.08f;
            float baseEng  = 0.56f * loadGain * extBoost * startMask * masterVolume;

            // RMS-balanced per-band multipliers (calibrated against actual measured clip RMS!)
            UpdateSource(idleSrc,    Mathf.Clamp(engineRpm / 680f,  0.84f, 1.32f), wIdle * 1.18f * baseEng, dt);
            UpdateSource(rpm900Src,  Mathf.Clamp(engineRpm / 900f,  0.78f, 1.32f), w900  * 1.12f * baseEng, dt);
            UpdateSource(loadSrc,    Mathf.Clamp(engineRpm / 1200f, 0.78f, 1.30f), w1200 * 0.78f * baseEng, dt);
            UpdateSource(rpm1500Src, Mathf.Clamp(engineRpm / 1500f, 0.78f, 1.28f), w1500 * 0.84f * baseEng, dt);
            UpdateSource(highSrc,    Mathf.Clamp(engineRpm / 1900f, 0.78f, 1.25f), w1900 * 0.62f * baseEng, dt);

            // Authentic rear-mounted Scania coach exhaust bark under heavy throttle load!
            float exhaustDrive = Mathf.Clamp01(throttle * 0.85f * Mathf.InverseLerp(800f, 1750f, engineRpm)) * (bus.IsBraking ? 0.15f : 1f);
            float exhaustPresence = inCabin ? Mathf.Lerp(0.20f, 0.42f, windowOpen01) : 0.56f;
            UpdateSource(exhaustSrc, Mathf.Clamp(engineRpm / 1750f, 0.68f, 1.28f),
                exhaustDrive * exhaustPresence * startMask * masterVolume, dt);

            // Authentic Scania K440iB variable-geometry turbocharger whistle (cleanly mastered 2.9 kHz K440iB turbine spool!)
            float turboPresence = inCabin ? Mathf.Lerp(0.22f, 0.38f, windowOpen01) : 0.42f;
            float turboPitch = Mathf.Lerp(0.64f, 1.24f, rpm01 * 0.45f + turboBoost01 * 0.55f);
            UpdateSource(turboSrc, turboPitch,
                Mathf.Pow(turboBoost01, 1.45f) * turboPresence * startMask * masterVolume, dt);

            // Authentic Scania S/K-series hydraulic retarder whine
            float retStrength = (speed > 10f && bus.RetarderStage > 0) ? (bus.RetarderStage == 2 ? 0.82f : 0.48f) : 0f;
            UpdateSource(retarderSrc, Mathf.Lerp(0.78f, 1.20f, Mathf.Clamp01(speed / 100f) * 0.65f + rpm01 * 0.35f),
                retStrength * 0.46f * startMask * masterVolume, dt);

            // Authentic Scania rear-axle differential sing at cruising speeds (30..120 km/h)
            float diffWeight = Mathf.InverseLerp(25f, 75f, speed) * Mathf.Lerp(0.55f, 1.0f, throttle);
            UpdateSource(diffSrc, Mathf.Lerp(0.74f, 1.30f, Mathf.Clamp01(speed / 115f)),
                diffWeight * (inCabin ? 0.16f : 0.22f) * startMask * masterVolume, dt);

            // Dynamic cabin sound insulation: sliding the driver window [F4] open lets real Scania acoustics flood in!
            float cabScale = inCabin ? Mathf.Lerp(0.58f, 1.05f, windowOpen01) : 1.18f;
            if (idleLp != null)    idleLp.cutoffFrequency    = Mathf.Lerp(1150f, 2700f, load) * cabScale;
            if (rpm900Lp != null)  rpm900Lp.cutoffFrequency  = Mathf.Lerp(1400f, 3400f, load) * cabScale;
            if (loadLp != null)    loadLp.cutoffFrequency    = Mathf.Lerp(1650f, 4300f, load) * cabScale;
            if (rpm1500Lp != null) rpm1500Lp.cutoffFrequency = Mathf.Lerp(1900f, 5000f, load) * cabScale;
            if (highLp != null)    highLp.cutoffFrequency    = Mathf.Lerp(2300f, 5800f, rpm01) * cabScale;
            if (exhaustLp != null) exhaustLp.cutoffFrequency = Mathf.Lerp(1300f, 3800f, load) * cabScale;
            if (turboLp != null)   turboLp.cutoffFrequency   = inCabin ? Mathf.Lerp(3600f, 6400f, windowOpen01) : 7200f;
        }

        private void UpdateTireAndAmbient(float speed, bool inCabin, float windowOpen01, bool engineOn, float dt)
        {
            if (tireSrc != null && tireSrc.clip != null)
            {
                float spd01 = Mathf.InverseLerp(8f, 115f, speed);
                float tireVol = spd01 * (inCabin ? Mathf.Lerp(0.22f, 0.36f, windowOpen01) : 0.30f);
                UpdateSource(tireSrc, Mathf.Lerp(0.72f, 1.24f, spd01), tireVol * masterVolume, dt);
                if (tireLp != null) tireLp.cutoffFrequency = inCabin ? Mathf.Lerp(1400f, 4200f, windowOpen01) : 4800f;
            }

            if (acSrc != null && acSrc.clip != null)
            {
                float acVol = engineOn ? (inCabin ? 0.065f : 0.025f) : 0f;
                UpdateSource(acSrc, 1.0f, acVol * masterVolume, dt);
            }
        }

        private void UpdateLegacyVolvoEngine(
            float rpm, float throttle, float load, float speed,
            float startMask, bool inCabin, float windowOpen01, float dt)
        {
            const float pitchOffset = 0.95f;
            float idleWeight = Mathf.InverseLerp(0.68f, 0.05f, rpm) * (1f - throttle * 0.38f);
            float midBand = Mathf.Sin(Mathf.Clamp01(rpm * 1.15f) * Mathf.PI);
            float highWeight = Mathf.InverseLerp(0.32f, 0.92f, rpm) * (0.55f + 0.45f * Mathf.Clamp01(speed / 65f));
            float brakeEase = bus.IsBraking ? 0.35f : 1.0f;

            UpdateSource(idleSrc, Mathf.Lerp(0.90f, 1.34f, rpm * 0.80f + throttle * 0.12f) * pitchOffset,
                Mathf.Lerp(0.14f, 0.48f, idleWeight) * startMask * masterVolume, dt);
            UpdateSource(loadSrc, Mathf.Lerp(0.76f, 1.24f, rpm * 0.85f + throttle * 0.15f) * pitchOffset,
                Mathf.Lerp(0.04f, 0.56f, Mathf.Clamp01(load * (0.45f + 0.55f * midBand) + throttle * 0.35f)) * brakeEase * startMask * masterVolume, dt);
            UpdateSource(highSrc, Mathf.Lerp(0.80f, 1.26f, rpm * 0.82f + Mathf.Clamp01(speed / 120f) * 0.18f) * pitchOffset,
                Mathf.Lerp(0.0f, 0.48f, highWeight) * (bus.IsBraking ? 0.50f : 1.0f) * startMask * masterVolume, dt);
            UpdateSource(turboSrc, Mathf.Lerp(0.74f, 1.42f, rpm * 0.62f + turboBoost01 * 0.38f),
                Mathf.Lerp(0.0f, 0.32f, Mathf.Pow(turboBoost01, 1.35f)) * startMask * masterVolume, dt);

            float retStrength = (speed > 14f && bus.RetarderStage > 0) ? (bus.RetarderStage == 2 ? 0.75f : 0.42f) : 0f;
            UpdateSource(retarderSrc, Mathf.Lerp(0.80f, 1.18f, rpm) * pitchOffset,
                retStrength * 0.36f * startMask * masterVolume, dt);

            float cabScale = inCabin ? Mathf.Lerp(0.62f, 1.05f, windowOpen01) : 1.15f;
            if (idleLp != null) idleLp.cutoffFrequency = Mathf.Lerp(1100f, 2600f, rpm * 0.6f + throttle * 0.4f) * cabScale;
            if (loadLp != null) loadLp.cutoffFrequency = Mathf.Lerp(1500f, 4200f, load) * cabScale;
            if (highLp != null) highLp.cutoffFrequency = Mathf.Lerp(2100f, 5600f, rpm) * cabScale;
            if (turboLp != null) turboLp.cutoffFrequency = inCabin ? Mathf.Lerp(3400f, 6800f, windowOpen01) : 7200f;
        }

        private static float BandWeight(float x, float low, float peak, float high)
        {
            if (x <= low || x >= high) return 0f;
            return x < peak ? Mathf.InverseLerp(low, peak, x) : Mathf.InverseLerp(high, peak, x);
        }

        private static void UpdateSource(AudioSource src, float targetPitch, float targetVol, float dt)
        {
            if (src == null || src.clip == null) return;
            src.pitch = Mathf.Lerp(src.pitch, targetPitch, dt * 6.5f);
            src.volume = Mathf.Lerp(src.volume, targetVol, dt * 6.0f);
        }

        private void PlayOpticruiseShift(bool inCabin)
        {
            if (sfxSrc == null || clipOpticruiseShifts == null || Time.time - lastShiftTime < 0.38f) return;
            lastShiftTime = Time.time;
            AudioClip c = clipOpticruiseShifts[shiftClipIdx % clipOpticruiseShifts.Length];
            shiftClipIdx++;
            if (c == null) return;
            sfxSrc.pitch = Random.Range(0.97f, 1.03f);
            sfxSrc.PlayOneShot(c, (inCabin ? 0.56f : 0.34f) * masterVolume);
        }

        private void PlayBlowoff()
        {
            if (sfxSrc == null || clipBlowoff == null || Time.time - lastBlowoffTime < 0.55f) return;
            lastBlowoffTime = Time.time;
            sfxSrc.pitch = Random.Range(0.95f, 1.06f);
            sfxSrc.PlayOneShot(clipBlowoff, 0.28f * masterVolume);
        }

        private void PlayAirBrake()
        {
            if (sfxSrc == null || Time.time - lastAirBrakeTime < 0.90f) return;
            AudioClip clip = (brakeClipIdx++ % 2 == 0) ? clipAirBrake1 : clipAirBrake2;
            if (clip == null) return;
            lastAirBrakeTime = Time.time;
            sfxSrc.pitch = Random.Range(0.96f, 1.04f);
            sfxSrc.PlayOneShot(clip, 0.44f * masterVolume);
        }
    }
}
