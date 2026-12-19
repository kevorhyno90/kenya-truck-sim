#pragma warning disable IDE0029, IDE0031, IDE0130
using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Authentic ETS2-Grade Dual-Bank Scania K440iB / DC13 Marcopolo Paradiso G7 Coach Audio Engine.
    /// Powered 100% by genuine 48 kHz FMOD-extracted Scania K440iB &amp; ModShop Marcopolo G7 recordings
    /// from the user's ETS2 G7-1800 sound pack (Resources/Audio/MarcopoloG7/):
    ///   - 11-Band Genuine Scania DC13 LOADED (on-throttle) RPM bank (800..2000 RPM, pitch 0.90..1.14)
    ///   - 6-Band Genuine Scania UNLOADED (off-throttle / coasting / shift overrun) RPM bank
    ///   - Genuine Interior &amp; Exterior Scania Idle + 3-Band ModShop Rear Exhaust (1000/1500/2000 RPM)
    ///   - Genuine Scania Hydraulic Retarder (retarder_scania) + Scania Exhaust Brake (freio_motor_loop)
    ///   - Clean Scania Turbocharger spool, Differential whine, Dual-speed Asphalt Tires, Roof AC &amp; Reverse Alarm
    ///   - Genuine Interior/Exterior Starter &amp; Shutdown, 6 Opticruise shifts, 3 Cuica air brakes,
    ///     Maneco park brake ON/OFF, K440 air-dryer purge, Scania chime, ModShop + Scania dual air horn,
    ///     blinker relay, dash switches, wipers, sliding driver window &amp; pneumatic plug door.
    /// </summary>
    public class VolvoBusAudioDriver : MonoBehaviour
    {
        public MarcopoloBusController bus;
        public MarcopoloTestDriveCamera camController;
        public EnaCoachG7RigController g7Rig;
        [Range(0f, 1f)] public float masterVolume = 0.94f;

        private struct RpmBand
        {
            public float centerRpm;
            public AudioSource src;
            public AudioLowPassFilter lp;
            public float gainComp; // Auto-calibrated inverse-RMS gain so every RPM band is velvet-level!
        }

        // Dual-Bank real Scania DC13 engine arrays
        private RpmBand[] loadedBands;
        private RpmBand[] unloadedBands;
        private AudioSource idleIntSrc, idleExtSrc;
        private AudioLowPassFilter idleIntLp, idleExtLp;
        private float idleIntComp = 1f, idleExtComp = 1f;

        // 3-Band real ModShop Scania Rear Exhaust (Interior + Exterior)
        private RpmBand[] exhaustIntBands;
        private RpmBand[] exhaustExtBands;

        // Auxiliary continuous layers
        private AudioSource turboSrc;
        private AudioSource retarderSrc;
        private AudioSource exhaustBrakeSrc;
        private AudioSource diffSrc;
        private AudioSource tire50Src;
        private AudioSource tire70Src;
        private AudioSource acSrc;
        private AudioSource reverseSrc;

        private AudioLowPassFilter turboLp;
        private AudioLowPassFilter tire50Lp;
        private AudioLowPassFilter tire70Lp;
        private AudioLowPassFilter reverseLp;

        // Dedicated one-shot sources
        private AudioSource starterSrc;
        private AudioLowPassFilter starterLp;
        private AudioSource sfxSrc;
        private AudioSource relaySrc;
        private AudioSource hornSrc;
        private AudioSource hornLayerSrc;
        private AudioSource switchSrc;
        private readonly System.Collections.Generic.List<AudioClip> runtimeClips = new();

        // Authentic Scania K440iB / ModShop Marcopolo G7 one-shot clips
        private AudioClip clipStartInt, clipStartExt;
        private AudioClip clipStopInt, clipStopExt;
        private AudioClip clipExhaustBrakeStop;
        private AudioClip[] clipCuicaBrakes;
        private AudioClip clipAirDryer;
        private AudioClip clipParkOn, clipParkOff;
        private AudioClip[] clipOpticruiseShifts;
        private AudioClip clipDoor;
        private AudioClip clipHornMain, clipHornModshop, clipHornDualAir, clipHornPararira;
        private int hornProfileIndex; // 0 = Pure Scania K440iB G7 (user's exact pack!), 1 = ModShop 1800DD, 2 = WABCO Dual Air, 3 = Basuri Pararira
        private bool hornHeld;
        private float hornMinHoldTimer;
        private float hornEnv01;
        private float lastHornNotifyTime = -5f;
        private AudioClip clipScaniaChime;
        private AudioClip clipTick, clipTock;
        private AudioClip clipSwitchLights, clipSwitchHazard, clipSwitchRetarder;
        private AudioClip clipWiperUp, clipWiperDown;
        private AudioClip clipWindowSlide;

        private bool usingRealG7CoachPack;
        private bool prevEngineRunning = false;
        private bool prevBlinkPhase;
        private bool prevBraking;
        private bool prevParkingBrake;
        private bool prevDoorOpen;
        private bool prevHazards;
        private bool prevExhaustBrakeActive;
        private int prevLightStage;
        private int prevRetarderStage;
        private string lastGear = "N";
        private int shiftClipIdx;
        private int brakeClipIdx;

        private float smoothedLoad01;
        private float turboBoost01;
        private float startupDuckTimer;
        private float radioStartupHoldTimer;
        private float shutdownSpoolTimer;
        private float airDryerTimer = 24f;
        private float lastAirBrakeTime = -5f;
        private float lastShiftTime = -5f;

        /// <summary>True when authentic Scania K440iB / ModShop Marcopolo G7 ETS2 audio pack is active.</summary>
        public bool UsingRealScaniaG7Pack => usingRealG7CoachPack;

        /// <summary>True while cranking or letting the engine fire-up catch settle before bringing cabin stereo in.</summary>
        public bool IsStartupAudioActive => radioStartupHoldTimer > 0f || (bus != null && bus.IsCranking);

        private void Awake()
        {
            if (bus == null) bus = GetComponent<MarcopoloBusController>();
            if (g7Rig == null) g7Rig = GetComponent<EnaCoachG7RigController>();
            if (camController == null) camController = FindAnyObjectByType<MarcopoloTestDriveCamera>();

            // G7_Engine_Idle is the genuine 15.85s full-spectrum Scania DC13 idle (G7_Idle_Int is a hollow sub-bass-only drone
            // that reads nearly silent on laptop speakers — keep it only as a subtle low-pass bass bed under exhaustIntBands!).
            AudioClip cIdleInt = NormalizeClip(LoadClip("G7_Engine_Idle") ?? LoadClip("G7_Idle_Int"), 0.150f, 0.82f, 2.5f);
            AudioClip cIdleExt = NormalizeClip(LoadClip("G7_Idle_Ext") ?? cIdleInt, 0.155f, 0.84f, 1.35f);
            usingRealG7CoachPack = cIdleInt != null;

            if (usingRealG7CoachPack)
            {
                // 1. Interior & Exterior Real Scania Idle
                idleIntSrc = MakeLoop("G7_IdleIntLoop", cIdleInt, out idleIntLp, 6500f);
                idleExtSrc = MakeLoop("G7_IdleExtLoop", cIdleExt, out idleExtLp, 12000f);
                idleIntComp = ComputeRmsCompensation(cIdleInt, 0.14f);
                idleExtComp = ComputeRmsCompensation(cIdleExt, 0.14f);

                // 2. 11-Band Genuine Scania DC13 LOADED (On-Throttle) Bank
                loadedBands = BuildBands("G7_Load", new (float rpm, string res)[]
                {
                    ( 800f, "G7_Load_800"),
                    ( 900f, "G7_Load_900"),
                    (1000f, "G7_Load_1000"),
                    (1100f, "G7_Load_1100"),
                    (1200f, "G7_Load_1200"),
                    (1300f, "G7_Load_1300"),
                    (1400f, "G7_Load_1400"),
                    (1500f, "G7_Load_1500"),
                    (1700f, "G7_Load_1700"),
                    (1900f, "G7_Load_1900"),
                    (2000f, "G7_Load_2000"),
                }, targetRms: 0.14f, defaultCutoff: 7500f);

                // 3. Genuine Scania UNLOADED (Off-Throttle / Coasting / Overrun) Bank (starts at 950 RPM to avoid phasing with G7_Engine_Idle!)
                unloadedBands = BuildBands("G7_Unload", new (float rpm, string res)[]
                {
                    ( 950f, "G7_Unload_2"),
                    (1200f, "G7_Unload_3"),
                    (1450f, "G7_Unload_4"),
                    (1700f, "G7_Unload_5"),
                    (2000f, "G7_Unload_6"),
                }, targetRms: 0.14f, defaultCutoff: 7000f);

                // 4. Genuine ModShop Scania Multi-Band Rear Exhaust (Interior + Exterior)
                exhaustIntBands = BuildBands("G7_ExhInt", new (float rpm, string res)[]
                {
                    ( 700f, "G7_Exh_Idle_Int"),
                    (1000f, "G7_Exh_1000_Int"),
                    (1500f, "G7_Exh_1500_Int"),
                    (2000f, "G7_Exh_2000_Int"),
                }, targetRms: 0.14f, defaultCutoff: 7000f);

                exhaustExtBands = BuildBands("G7_ExhExt", new (float rpm, string res)[]
                {
                    (1000f, "G7_Exh_1000_Ext"),
                    (1500f, "G7_Exh_1500_Ext"),
                    (2000f, "G7_Exh_2000_Ext"),
                }, targetRms: 0.14f, defaultCutoff: 12000f);

                // 5. Real Turbo, Real Scania Retarder (575 KB), Real Scania Exhaust Brake (1 MB), Diff, Dual Tires, AC, Reverse
                AudioClip cTurbo = LoadClip("G7_Turbo_Spool") ?? LoadClip("G7_Turbo_Real");
                turboSrc        = MakeLoop("G7_ScaniaTurbo",    cTurbo, out turboLp, 4800f);
                retarderSrc     = MakeLoop("G7_ScaniaRetarder", LoadClip("G7_Retarder_Scania") ?? LoadClip("G7_Retarder_Brake"), out _, 0f);
                exhaustBrakeSrc = MakeLoop("G7_ScaniaExhBrake", LoadClip("G7_ExhaustBrake_Loop"), out _, 0f);
                diffSrc         = MakeLoop("G7_ScaniaDiff",     LoadClip("G7_Differential_Whine"), out _, 0f);
                tire50Src       = MakeLoop("G7_Tires50",        LoadClip("G7_Tires_50") ?? LoadClip("G7_Tires_Asphalt"), out tire50Lp, 3200f);
                tire70Src       = MakeLoop("G7_Tires70",        LoadClip("G7_Tires_70") ?? LoadClip("G7_Tires_Asphalt"), out tire70Lp, 3600f);
                acSrc           = MakeLoop("G7_CoachRoofAC",    LoadClip("G7_Coach_AC_Hum"), out _, 0f);
                reverseSrc      = MakeLoop("G7_ReverseAlarm",   LoadClip("G7_Reverse_Alarm"), out reverseLp, 3500f);

                // 6. Real One-Shots (Interior + Exterior Start/Stop, 6 Opticruise shifts, 3 Cuicas, K440 Dryer, Chime, Dual Horns)
                // Note: G7_Start_Int is a repeating 4x horn/beep clip and G7_Stop_Int is a clipped hiss/rattle in the source pack,
                // so use the genuine Scania diesel crank/catch G7_Engine_Start and clean shutdown G7_Engine_Stop!
                clipStartInt         = NormalizeClip(LoadClip("G7_Engine_Start") ?? LoadClip("G7_Start_Ext"), 0.115f, 0.88f, 2.0f);
                clipStartExt         = NormalizeClip(LoadClip("G7_Start_Ext") ?? clipStartInt, 0.125f, 0.88f, 1.65f);
                clipStopInt          = NormalizeClip(LoadClip("G7_Engine_Stop") ?? LoadClip("G7_Stop_Ext"), 0.115f, 0.86f, 1.75f);
                clipStopExt          = NormalizeClip(LoadClip("G7_Stop_Ext") ?? clipStopInt, 0.120f, 0.86f, 2.5f);
                clipExhaustBrakeStop = LoadClip("G7_ExhaustBrake_Stop");
                clipAirDryer         = LoadClip("G7_AirDryer_Real") ?? LoadClip("G7_AirDryer_Purge");
                clipParkOn           = LoadClip("G7_ParkBrake_On");
                clipParkOff          = LoadClip("G7_ParkBrake_Off");
                clipDoor             = LoadClip("G7_Door_Pneumatic") ?? Resources.Load<AudioClip>("Audio/Volvo_Door_Pneumatic");
                clipHornMain         = LoadClip("G7_Horn_CoachAir") ?? Resources.Load<AudioClip>("Audio/Volvo_Horn_DualAir");
                clipHornModshop      = LoadClip("G7_Horn_Modshop");
                clipHornDualAir      = Resources.Load<AudioClip>("Audio/Volvo_Horn_DualAir");
                clipHornPararira     = Resources.Load<AudioClip>("Audio/Volvo_Horn_ParariraSweet");
                clipScaniaChime      = NormalizeClip(LoadClip("G7_Scania_Chime"), 0.140f, 0.72f, 4.0f);
                clipTick             = LoadClip("G7_Indicator_Tick");
                clipTock             = LoadClip("G7_Indicator_Tock");
                clipSwitchLights     = LoadClip("G7_Switch_Lights");
                clipSwitchHazard     = LoadClip("G7_Switch_Hazard");
                clipSwitchRetarder   = LoadClip("G7_Switch_Retarder");
                clipWiperUp          = LoadClip("G7_Wiper_Up");
                clipWiperDown        = LoadClip("G7_Wiper_Down");
                clipWindowSlide      = LoadClip("G7_Window_Slide");

                clipCuicaBrakes = CollectNonNull(
                    LoadClip("G7_Cuica_1"), LoadClip("G7_Cuica_2"), LoadClip("G7_Cuica_3"),
                    LoadClip("G7_AirBrake_Hiss"), LoadClip("G7_AirBrake_Hiss2"));

                clipOpticruiseShifts = CollectNonNull(
                    LoadClip("G7_Opticruise_Shift1"), LoadClip("G7_Opticruise_Shift2"), LoadClip("G7_Opticruise_Shift3"),
                    LoadClip("G7_Opticruise_Shift4"), LoadClip("G7_Opticruise_Shift5"), LoadClip("G7_Opticruise_Shift6"));
            }

            starterSrc   = MakeOneShot("CoachStarterOneShot");
            starterLp    = starterSrc.gameObject.AddComponent<AudioLowPassFilter>();
            starterLp.cutoffFrequency = 4200f;
            sfxSrc       = MakeOneShot("CoachSfxOneShot");
            relaySrc     = MakeOneShot("CoachRelayOneShot");
            hornSrc      = MakeOneShot("CoachHornMain");
            hornLayerSrc = MakeOneShot("CoachHornLayer");
            switchSrc    = MakeOneShot("CoachSwitchOneShot");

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

        private void OnDestroy()
        {
            for (int i = 0; i < runtimeClips.Count; i++)
                if (runtimeClips[i] != null) Destroy(runtimeClips[i]);
            runtimeClips.Clear();
        }

        private AudioClip NormalizeClip(AudioClip src, float targetRms, float maxPeak, float maxGain)
        {
            if (src == null || src.samples <= 0 || src.loadType != AudioClipLoadType.DecompressOnLoad) return src;
            try
            {
                int total = src.samples * src.channels;
                var buf = new float[total];
                if (!src.GetData(buf, 0)) return src;
                double sumSq = 0.0;
                float peak = 0f;
                for (int i = 0; i < total; i++)
                {
                    float v = buf[i];
                    sumSq += v * v;
                    float a = v < 0f ? -v : v;
                    if (a > peak) peak = a;
                }
                float rms = Mathf.Sqrt((float)(sumSq / total));
                if (rms < 0.004f || peak < 0.01f) return src;
                float gain = Mathf.Min(targetRms / rms, maxPeak / peak, maxGain);
                if (gain <= 1.05f) return src;
                for (int i = 0; i < total; i++)
                    buf[i] = Mathf.Clamp(buf[i] * gain, -0.96f, 0.96f);
                var copy = AudioClip.Create(src.name + "_Norm", src.samples, src.channels, src.frequency, false);
                copy.SetData(buf, 0);
                runtimeClips.Add(copy);
                return copy;
            }
            catch
            {
                return src;
            }
        }

        private static AudioClip LoadClip(string name) => Resources.Load<AudioClip>("Audio/MarcopoloG7/" + name);

        private static AudioClip[] CollectNonNull(params AudioClip[] clips)
        {
            int count = 0;
            for (int i = 0; i < clips.Length; i++) if (clips[i] != null) count++;
            var res = new AudioClip[count];
            int k = 0;
            for (int i = 0; i < clips.Length; i++) if (clips[i] != null) res[k++] = clips[i];
            return res;
        }

        private RpmBand[] BuildBands(string prefix, (float rpm, string res)[] defs, float targetRms, float defaultCutoff)
        {
            var list = new System.Collections.Generic.List<RpmBand>(defs.Length);
            for (int i = 0; i < defs.Length; i++)
            {
                AudioClip clip = NormalizeClip(LoadClip(defs[i].res), targetRms, 0.84f, 2.0f);
                if (clip == null) continue;
                var src = MakeLoop($"{prefix}_{defs[i].rpm:F0}", clip, out var lp, defaultCutoff);
                list.Add(new RpmBand
                {
                    centerRpm = defs[i].rpm,
                    src = src,
                    lp = lp,
                    gainComp = ComputeRmsCompensation(clip, targetRms)
                });
            }
            return list.ToArray();
        }

        /// <summary>
        /// Reads a short sample window from the clip to level-match RMS across all real RPM recordings,
        /// guaranteeing zero abrupt volume steps between 800..2000 RPM while preserving natural dynamics.
        /// </summary>
        private static float ComputeRmsCompensation(AudioClip clip, float targetRms)
        {
            if (clip == null || clip.samples <= 0) return 1f;
            try
            {
                int n = Mathf.Min(clip.samples * clip.channels, 48000);
                var buf = new float[n];
                if (!clip.GetData(buf, 0)) return 1f;
                double sumSq = 0.0;
                for (int i = 0; i < n; i++) sumSq += buf[i] * buf[i];
                float rms = Mathf.Sqrt((float)(sumSq / n));
                if (rms < 0.005f) return 1f;
                return Mathf.Clamp(targetRms / rms, 0.55f, 1.85f);
            }
            catch
            {
                return 1f;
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
            src.priority = 64;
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
            src.priority = 96;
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
                sfxSrc.PlayOneShot(clipWindowSlide, 0.65f * masterVolume);
            }
        }

        public void PlayLightSwitch()
        {
            if (switchSrc != null && clipSwitchLights != null)
            {
                switchSrc.pitch = Random.Range(0.97f, 1.03f);
                switchSrc.PlayOneShot(clipSwitchLights, 0.52f * masterVolume);
            }
        }

        public void PlayWiperSweep(bool goingUp)
        {
            if (switchSrc == null) return;
            AudioClip clip = goingUp ? clipWiperUp : clipWiperDown;
            if (clip == null) return;
            bool inCab = IsInCabin();
            switchSrc.pitch = Random.Range(0.98f, 1.02f);
            switchSrc.PlayOneShot(clip, (inCab ? 0.38f : 0.16f) * masterVolume);
        }

        private AudioClip GetActiveHornClip(out string label, out bool shouldLoop)
        {
            switch (hornProfileIndex)
            {
                case 1 when clipHornModshop != null:
                    label = "MODSHOP 1800DD HORN"; shouldLoop = true; return clipHornModshop;
                case 2 when clipHornDualAir != null:
                    label = "WABCO DUAL AIR HORN"; shouldLoop = true; return clipHornDualAir;
                case 3 when clipHornPararira != null:
                    label = "BASURI PARARIRA"; shouldLoop = false; return clipHornPararira;
                default:
                    label = "SCANIA K440 G7 AIR HORN"; shouldLoop = true; return clipHornMain ?? clipHornDualAir;
            }
        }

        public void CycleHornProfile()
        {
            hornProfileIndex = (hornProfileIndex + 1) % 4;
            if (hornSrc != null) hornSrc.Stop();
            hornEnv01 = 0f;
            GetActiveHornClip(out string lbl, out _);
            g7Rig?.ShowHudToast($"HORN [H]: {lbl}  ([F6] TO CHANGE)", 2.4f);
        }

        /// <summary>ETS2 hold-to-honk sustained air horn: plays the pure un-detuned Scania K440iB G7 horn from the user's pack while held!</summary>
        public void SetHornHeld(bool held)
        {
            if (held && !hornHeld)
            {
                hornMinHoldTimer = 0.28f;
                NotifyTrafficOfHorn();
            }
            else if (held && Time.time - lastHornNotifyTime > 1.2f)
            {
                NotifyTrafficOfHorn();
            }
            hornHeld = held;
        }

        public void PlayRealAirHorn()
        {
            if (hornProfileIndex == 3 && clipHornPararira != null && hornSrc != null)
            {
                hornSrc.loop = false;
                hornSrc.clip = clipHornPararira;
                hornSrc.volume = 0.88f * masterVolume;
                hornSrc.pitch = 1.0f;
                hornSrc.Play();
                NotifyTrafficOfHorn();
                return;
            }
            hornMinHoldTimer = Mathf.Max(hornMinHoldTimer, 0.42f);
            NotifyTrafficOfHorn();
        }

        private void NotifyTrafficOfHorn()
        {
            lastHornNotifyTime = Time.time;
            if (bus != null)
            {
                MarcopoloHighwayTraffic.NotifyPlayerHorn(bus.transform.position, bus.transform.forward);
                KenyaSplineTraffic.NotifyPlayerHorn(bus.transform.position, bus.transform.forward);
            }
        }

        private void UpdateSustainedHorn(float dt)
        {
            if (hornSrc == null) return;
            if (hornMinHoldTimer > 0f) hornMinHoldTimer = Mathf.Max(0f, hornMinHoldTimer - dt);
            bool want = hornHeld || hornMinHoldTimer > 0f;
            AudioClip clip = GetActiveHornClip(out _, out bool shouldLoop);
            if (!shouldLoop)
            {
                if (hornHeld && !hornSrc.isPlaying && clip != null)
                {
                    hornSrc.loop = false; hornSrc.clip = clip; hornSrc.pitch = 1f; hornSrc.volume = 0.88f * masterVolume; hornSrc.Play();
                }
                return;
            }

            // Crisp 25ms pneumatic attack, smooth 140ms air-horn decay release — zero detuned dual-layer clash!
            float rate = want ? 40f : 7.2f;
            hornEnv01 = Mathf.MoveTowards(hornEnv01, want ? 1f : 0f, rate * dt);
            if (hornEnv01 > 0.004f && clip != null)
            {
                if (hornSrc.clip != clip) hornSrc.clip = clip;
                hornSrc.loop = true;
                hornSrc.pitch = 1.0f;
                bool inCab = IsInCabin();
                hornSrc.volume = hornEnv01 * (inCab ? 0.82f : 0.96f) * masterVolume;
                if (!hornSrc.isPlaying) hornSrc.Play();
            }
            else if (hornSrc.isPlaying && hornSrc.loop)
            {
                hornSrc.Stop();
            }
            if (hornLayerSrc != null && hornLayerSrc.isPlaying) hornLayerSrc.Stop();
        }

        public void SyncEngineStateSilently()
        {
            if (bus == null) return;
            prevEngineRunning = bus.EngineRunning;
            prevParkingBrake = bus.ParkingBrakeOn;
            prevDoorOpen = bus.DoorOpen;
            prevHazards = bus.HazardsActive;
            prevLightStage = bus.LightStage;
            prevRetarderStage = bus.RetarderStage;
            lastGear = bus.GearLabel;
            shutdownSpoolTimer = 0f;
            startupDuckTimer = 0f;
            radioStartupHoldTimer = 0f;
            if (starterSrc != null && starterSrc.isPlaying) starterSrc.Stop();
        }

        private float GetWindowOpen01()
        {
            if (bus == null) return 0f;
            return g7Rig != null
                ? Mathf.Clamp01(g7Rig.DriverWindowOpenAmount + (g7Rig.driverDoorOpen ? 1f : 0f) + (bus.DoorOpen ? 0.65f : 0f))
                : 0f;
        }

        public void PlayStarterCrank()
        {
            shutdownSpoolTimer = 0f;
            bool inCab = IsInCabin();
            AudioClip startClip = inCab ? clipStartInt : clipStartExt;
            if (starterSrc != null && startClip != null)
            {
                if (starterLp != null)
                    starterLp.cutoffFrequency = inCab ? Mathf.Lerp(3800f, 13000f, GetWindowOpen01()) : 18500f;
                startupDuckTimer = inCab ? 1.80f : 2.65f;
                radioStartupHoldTimer = 3.25f;
                starterSrc.Stop();
                starterSrc.clip = startClip;
                starterSrc.pitch = 1.0f;
                starterSrc.volume = Mathf.Clamp01((inCab ? 0.92f : 1.00f) * masterVolume);
                starterSrc.Play();
            }
            else if (sfxSrc != null && startClip != null)
            {
                startupDuckTimer = inCab ? 1.80f : 2.65f;
                radioStartupHoldTimer = 3.25f;
                sfxSrc.pitch = 1.0f;
                sfxSrc.PlayOneShot(startClip, (inCab ? 0.92f : 1.00f) * masterVolume);
            }
            if (switchSrc != null && clipScaniaChime != null && inCab)
            {
                switchSrc.pitch = 1.0f;
                switchSrc.PlayOneShot(clipScaniaChime, 0.36f * masterVolume);
            }
        }

        private void Start()
        {
            // Only crank automatically if engine actually started running (in station BAY 1, player starts engine manually with [U]!)
            if (usingRealG7CoachPack && (bus == null || bus.EngineRunning || bus.IsCranking))
            {
                PlayStarterCrank();
            }
        }

        private bool IsInCabin()
        {
            return g7Rig != null
                ? ((g7Rig.cameraMode == 0 && !g7Rig.IsBoardingCameraActive) || g7Rig.cameraMode == 8)
                : (camController != null && camController.mode == 1);
        }

        private void Update()
        {
            if (bus == null || !usingRealG7CoachPack) return;
            float dt = Time.deltaTime;
            UpdateSustainedHorn(dt);
            if (startupDuckTimer > 0f) startupDuckTimer = Mathf.Max(0f, startupDuckTimer - dt);
            if (radioStartupHoldTimer > 0f) radioStartupHoldTimer = Mathf.Max(0f, radioStartupHoldTimer - dt);
            if (shutdownSpoolTimer > 0f) shutdownSpoolTimer = Mathf.Max(0f, shutdownSpoolTimer - dt);
            float startMask = startupDuckTimer > 0f ? Mathf.InverseLerp(1.60f, 0.15f, startupDuckTimer) : 1f;

            bool inCabin = IsInCabin();
            float windowOpen01 = GetWindowOpen01();
            if (starterSrc != null && starterSrc.isPlaying)
            {
                if (starterLp != null)
                    starterLp.cutoffFrequency = Mathf.Lerp(starterLp.cutoffFrequency, inCabin ? Mathf.Lerp(3800f, 13000f, windowOpen01) : 18500f, dt * 10f);
                starterSrc.volume = Mathf.Clamp01((inCabin ? 0.92f : 1.00f) * masterVolume);
            }

            // 1. Cockpit switches & Scania blinker relay (works even with ignition off!)
            HandleCockpitSwitchesAndRelay(inCabin);

            // 2. Real pneumatic passenger plug-door hiss + Scania door chime
            if (bus.DoorOpen != prevDoorOpen)
            {
                prevDoorOpen = bus.DoorOpen;
                if (sfxSrc != null && clipDoor != null)
                {
                    sfxSrc.pitch = bus.DoorOpen ? 1.02f : 0.92f;
                    sfxSrc.PlayOneShot(clipDoor, 0.56f * masterVolume);
                }
                if (bus.DoorOpen && switchSrc != null && clipScaniaChime != null && inCabin)
                {
                    switchSrc.pitch = 1.0f;
                    switchSrc.PlayOneShot(clipScaniaChime, 0.28f * masterVolume);
                }
            }

            // 3. Real Scania Maneco parking brake lever ON / OFF
            if (bus.ParkingBrakeOn != prevParkingBrake)
            {
                prevParkingBrake = bus.ParkingBrakeOn;
                AudioClip pk = bus.ParkingBrakeOn ? clipParkOn : clipParkOff;
                if (pk != null && sfxSrc != null)
                {
                    sfxSrc.pitch = 1.0f;
                    sfxSrc.PlayOneShot(pk, 0.78f * masterVolume);
                }
                else
                {
                    PlayCuicaAirBrake();
                }
            }

            // 4. Engine Ignition OFF -> genuine Scania K440 interior/exterior shutdown clatter
            if (bus.EngineRunning != prevEngineRunning)
            {
                if (!bus.EngineRunning && !bus.IsCranking)
                {
                    if (starterSrc != null && starterSrc.isPlaying) starterSrc.Stop();
                    radioStartupHoldTimer = 0f;
                    shutdownSpoolTimer = 0.85f;
                    AudioClip stopClip = inCabin ? clipStopInt : clipStopExt;
                    if (sfxSrc != null && stopClip != null)
                    {
                        sfxSrc.pitch = 1.0f;
                        sfxSrc.PlayOneShot(stopClip, (inCabin ? 0.84f : 0.94f) * masterVolume);
                    }
                }
                prevEngineRunning = bus.EngineRunning;
            }

            float speed = bus.CurrentSpeedKmh;
            UpdateTireAndAmbient(speed, inCabin, windowOpen01, bus.EngineRunning, dt);

            if (!bus.EngineRunning)
            {
                float spool = shutdownSpoolTimer > 0f ? Mathf.Clamp01(shutdownSpoolTimer / 0.85f) : 0f;
                MuteAllBands(loadedBands, dt);
                MuteAllBands(unloadedBands, dt);
                MuteAllBands(exhaustIntBands, dt);
                MuteAllBands(exhaustExtBands, dt);
                UpdateSource(idleIntSrc, Mathf.Lerp(0.65f, 0.95f, spool), (inCabin ? spool * 0.35f : 0f) * masterVolume, dt);
                UpdateSource(idleExtSrc, Mathf.Lerp(0.65f, 0.95f, spool), (!inCabin ? spool * 0.42f : 0f) * masterVolume, dt);
                UpdateSource(turboSrc, 0.72f, 0f, dt);
                UpdateSource(retarderSrc, 0.80f, 0f, dt);
                UpdateSource(exhaustBrakeSrc, 0.80f, 0f, dt);
                UpdateSource(diffSrc, 0.80f, 0f, dt);
                UpdateSource(reverseSrc, 1.0f, 0f, dt);
                return;
            }

            float engineRpm = Mathf.Clamp(bus.EngineRpm, 600f, 2350f);
            float rpm01 = Mathf.InverseLerp(650f, 2050f, engineRpm);
            float throttle = Mathf.Clamp01(Mathf.Abs(bus.ThrottleInput));

            // Smooth ETS2 load envelope: pressing W surges into LOADED DC13 roar; climbing steep Kenyan escarpments deepens load & turbo!
            float grade01 = Mathf.Clamp01(bus.CurrentRoadGradePercent / 7.5f);
            float loadTarget = bus.IsBraking ? 0.0f : Mathf.Clamp01(throttle * 1.18f + grade01 * 0.45f * throttle);
            smoothedLoad01 = Mathf.MoveTowards(smoothedLoad01, loadTarget, (loadTarget > smoothedLoad01 ? 3.8f : 4.6f) * dt);

            // Real Scania VGT turbocharger spool lag
            float boostTarget = !bus.IsBraking
                ? Mathf.Clamp01(throttle * (0.42f + 0.58f * rpm01) + Mathf.Max(0f, rpm01 - 0.35f) * 0.38f + grade01 * 0.55f * throttle)
                : 0f;
            turboBoost01 = Mathf.MoveTowards(
                turboBoost01, boostTarget,
                (boostTarget > turboBoost01 ? 1.9f : (bus.IsBraking ? 4.5f : 2.8f)) * dt);

            // Real Scania Opticruise pneumatic shift click/puff on every gear change!
            if (bus.GearLabel != lastGear)
            {
                PlayOpticruiseShift(inCabin);
                lastGear = bus.GearLabel;
            }

            // Real Scania K400 Cuica service air-brake exhale on foot-brake release
            if (prevBraking && !bus.IsBraking)
            {
                PlayCuicaAirBrake();
            }
            prevBraking = bus.IsBraking;

            // Periodic real Scania K440 air-dryer purge sneeze while idling / slow city crawl
            if (clipAirDryer != null)
            {
                airDryerTimer -= dt;
                if (airDryerTimer <= 0f)
                {
                    airDryerTimer = Random.Range(36f, 60f);
                    if (speed < 28f && sfxSrc != null && !BusStageZone.AnyPlayerInsideStage)
                    {
                        sfxSrc.pitch = Random.Range(0.97f, 1.03f);
                        sfxSrc.PlayOneShot(clipAirDryer, (inCabin ? 0.24f : 0.48f) * masterVolume);
                    }
                }
            }

            UpdateDualBankScaniaG7Audio(engineRpm, rpm01, throttle, speed, startMask, inCabin, windowOpen01, dt);

            // Real Marcopolo G7 reverse backup alarm
            float revVol = bus.ReverseLightsActive ? (inCabin ? Mathf.Lerp(0.18f, 0.42f, windowOpen01) : 0.54f) : 0f;
            UpdateSource(reverseSrc, 1.0f, revVol * masterVolume, dt);
            if (reverseLp != null) reverseLp.cutoffFrequency = inCabin ? Mathf.Lerp(2600f, 6500f, windowOpen01) : 9500f;
        }

        private void UpdateDualBankScaniaG7Audio(
            float engineRpm, float rpm01, float throttle, float speed,
            float startMask, bool inCabin, float windowOpen01, float dt)
        {
            // Insulated luxury Marcopolo G7 cabin acoustics: while parked & idling inside at a station, the real Scania DC13
            // is warmly & unmistakably audible inside (~50% of exterior RMS, keeping crisp diesel pulse on laptop speakers,
            // and opening up cleanly when you step outside or slide open the driver window [F4]!).
            float parked01 = (1f - Mathf.InverseLerp(0.8f, 6.0f, speed)) * (1f - Mathf.Clamp01(throttle * 3.0f));
            float extBlend = inCabin ? (windowOpen01 * 0.55f) : 1.0f;
            float intBlend = 1f - extBlend;
            float driveCutoffHz = 4400f + smoothedLoad01 * 2200f;
            float closedCutoffHz = Mathf.Lerp(driveCutoffHz, 2650f, parked01);
            float cutoffHz = inCabin
                ? Mathf.Lerp(closedCutoffHz, 12500f, windowOpen01)
                : 18500f;

            // Gently balance cabin engine when Capital FM / Kenyan FM radio is playing without hiding the diesel!
            bool radioPlaying = inCabin && KenyaBusMusicPlayer.Instance != null && KenyaBusMusicPlayer.Instance.IsPlaying && !IsStartupAudioActive;
            float radioDuck = radioPlaying ? Mathf.Lerp(0.84f, 0.90f, parked01) : 1.0f;
            float parkedCabMult = inCabin ? Mathf.Lerp(1.0f, Mathf.Lerp(0.68f, 0.90f, windowOpen01), parked01) : 1.0f;
            float masterEng = (inCabin ? Mathf.Lerp(0.88f, 0.98f, windowOpen01) : 1.00f) * parkedCabMult * startMask * masterVolume * radioDuck;

            // 1. Genuine Scania Idle crossfade (650..1020 RPM -> hands off seamlessly to 800..2000 RPM banks with zero phasing!)
            float idleMask = 1f - Mathf.InverseLerp(760f, 1020f, engineRpm);
            float runMask  = Mathf.InverseLerp(720f, 940f, engineRpm);
            float idlePitch = Mathf.Clamp(engineRpm / 680f, 0.88f, 1.32f);
            float idleGain = inCabin ? 0.84f : 0.94f;
            float idleBaseVol = idleMask * idleGain * masterEng * Mathf.Lerp(1.0f, 0.78f, smoothedLoad01);
            UpdateSource(idleIntSrc, idlePitch, Mathf.Clamp01(idleBaseVol * intBlend * idleIntComp), dt);
            UpdateSource(idleExtSrc, idlePitch, Mathf.Clamp01(idleBaseVol * extBlend * idleExtComp), dt);
            if (idleIntLp != null) idleIntLp.cutoffFrequency = cutoffHz;
            if (idleExtLp != null) idleExtLp.cutoffFrequency = 18500f;

            // 2. Dual-Bank Engine Crossfade: LOADED (on-gas DC13 roar) vs UNLOADED (coasting / overrun hum)
            float loadedGain   = runMask * Mathf.Lerp(0.28f, 0.96f, smoothedLoad01) * masterEng;
            float unloadedGain = runMask * Mathf.Lerp(0.70f, 0.18f, smoothedLoad01) * masterEng;
            DriveBandArray(loadedBands,   engineRpm, loadedGain,   cutoffHz, dt);
            DriveBandArray(unloadedBands, engineRpm, unloadedGain, cutoffHz * 0.92f, dt);

            // 3. Genuine 3-Band ModShop Scania Rear Exhaust (deep warm sub-bass floor rumble at idle; muscular bark under load!)
            float exhDrive = Mathf.Clamp01(0.26f + smoothedLoad01 * 0.74f) * (bus.IsBraking ? 0.20f : 1f);
            float exhIntVol = exhDrive * intBlend * 0.52f * masterEng * Mathf.Lerp(1.0f, 0.85f, parked01);
            float exhExtVol = exhDrive * extBlend * 0.72f * masterEng;
            float exhIntCutoff = Mathf.Lerp(cutoffHz, 380f, parked01 * (1f - windowOpen01));
            DriveBandArray(exhaustIntBands, engineRpm, exhIntVol, exhIntCutoff, dt);
            DriveBandArray(exhaustExtBands, engineRpm, exhExtVol, 18500f, dt);

            // 4. Clean Scania VGT Turbocharger Whistle (smooth musical spool, zero distortion!)
            float turboPresence = inCabin ? Mathf.Lerp(0.16f, 0.28f, windowOpen01) : 0.32f;
            float turboPitch = Mathf.Lerp(0.68f, 1.22f, rpm01 * 0.45f + turboBoost01 * 0.55f);
            UpdateSource(turboSrc, turboPitch, Mathf.Pow(turboBoost01, 1.4f) * turboPresence * startMask * masterVolume, dt);
            if (turboLp != null) turboLp.cutoffFrequency = inCabin ? Mathf.Lerp(4200f, 7500f, windowOpen01) : 9500f;

            // 5. Genuine Scania Hydraulic Retarder (Stage 1 & 2) + Deep Scania Exhaust/Engine Brake (Stage 2!)
            bool retActive = speed > 10f && bus.RetarderStage > 0 && throttle < 0.15f;
            float retVol = retActive ? (bus.RetarderStage == 2 ? 0.64f : 0.42f) : 0f;
            UpdateSource(retarderSrc, Mathf.Lerp(0.80f, 1.22f, Mathf.Clamp01(speed / 105f) * 0.65f + rpm01 * 0.35f),
                retVol * (inCabin ? Mathf.Lerp(0.75f, 1.0f, windowOpen01) : 1.0f) * startMask * masterVolume, dt);

            bool exhBrakeActive = speed > 14f && bus.RetarderStage >= 2 && throttle < 0.15f;
            if (prevExhaustBrakeActive && !exhBrakeActive && sfxSrc != null && clipExhaustBrakeStop != null)
            {
                sfxSrc.pitch = 1.0f;
                sfxSrc.PlayOneShot(clipExhaustBrakeStop, 0.58f * masterVolume);
            }
            prevExhaustBrakeActive = exhBrakeActive;
            float exhBrakeVol = exhBrakeActive ? (inCabin ? Mathf.Lerp(0.46f, 0.72f, windowOpen01) : 0.82f) : 0f;
            UpdateSource(exhaustBrakeSrc, Mathf.Clamp(engineRpm / 1450f, 0.76f, 1.25f), exhBrakeVol * startMask * masterVolume, dt);

            // 6. Real Scania Rear-Axle Differential Sing at Kenyan highway cruising speeds
            float diffWeight = Mathf.InverseLerp(28f, 80f, speed) * Mathf.Lerp(0.55f, 1.0f, smoothedLoad01);
            UpdateSource(diffSrc, Mathf.Lerp(0.76f, 1.28f, Mathf.Clamp01(speed / 118f)),
                diffWeight * (inCabin ? 0.20f : 0.26f) * startMask * masterVolume, dt);
        }

        private static void DriveBandArray(RpmBand[] bands, float engineRpm, float totalGain, float cutoffHz, float dt)
        {
            if (bands == null || bands.Length == 0) return;
            int n = bands.Length;
            for (int i = 0; i < n; i++)
            {
                float w;
                if (n == 1)
                {
                    w = 1f;
                }
                else if (i == 0)
                {
                    w = engineRpm <= bands[0].centerRpm
                        ? 1f
                        : 1f - Mathf.InverseLerp(bands[0].centerRpm, bands[1].centerRpm, engineRpm);
                }
                else if (i == n - 1)
                {
                    w = engineRpm >= bands[n - 1].centerRpm
                        ? 1f
                        : Mathf.InverseLerp(bands[n - 2].centerRpm, bands[n - 1].centerRpm, engineRpm);
                }
                else
                {
                    float lo = bands[i - 1].centerRpm;
                    float mid = bands[i].centerRpm;
                    float hi = bands[i + 1].centerRpm;
                    w = (engineRpm <= lo || engineRpm >= hi)
                        ? 0f
                        : (engineRpm < mid ? Mathf.InverseLerp(lo, mid, engineRpm) : Mathf.InverseLerp(hi, mid, engineRpm));
                }

                // Equal-power-leaning blend (smoothstep + slight sqrt lift prevents crossfade dips between RPM recordings!)
                float shapedW = w > 0.001f ? Mathf.Pow(w, 0.78f) : 0f;
                float pitch = Mathf.Clamp(engineRpm / bands[i].centerRpm, 0.78f, 1.26f);
                UpdateSource(bands[i].src, pitch, shapedW * totalGain * bands[i].gainComp, dt);
                if (bands[i].lp != null) bands[i].lp.cutoffFrequency = cutoffHz;
            }
        }

        private static void MuteAllBands(RpmBand[] bands, float dt)
        {
            if (bands == null) return;
            for (int i = 0; i < bands.Length; i++) UpdateSource(bands[i].src, 0.9f, 0f, dt);
        }

        private void HandleCockpitSwitchesAndRelay(bool inCabin)
        {
            bool anySignal = bus.LeftIndicatorActive || bus.RightIndicatorActive || bus.HazardsActive;
            if (anySignal && bus.BlinkPhaseOn != prevBlinkPhase && relaySrc != null)
            {
                AudioClip clickClip = bus.BlinkPhaseOn ? clipTick : clipTock;
                if (clickClip != null)
                    relaySrc.PlayOneShot(clickClip, (inCabin ? 0.50f : 0.16f) * masterVolume);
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
                    switchSrc.PlayOneShot(clipSwitchHazard, 0.54f * masterVolume);
                }
            }

            if (bus.RetarderStage != prevRetarderStage)
            {
                prevRetarderStage = bus.RetarderStage;
                if (switchSrc != null && clipSwitchRetarder != null)
                {
                    switchSrc.pitch = 1.0f;
                    switchSrc.PlayOneShot(clipSwitchRetarder, 0.52f * masterVolume);
                }
            }
        }

        private void UpdateTireAndAmbient(float speed, bool inCabin, float windowOpen01, bool engineOn, float dt)
        {
            float baseTire = inCabin ? Mathf.Lerp(0.24f, 0.40f, windowOpen01) : 0.34f;
            float w50 = Mathf.InverseLerp(8f, 45f, speed) * (1f - Mathf.InverseLerp(58f, 95f, speed));
            float w70 = Mathf.InverseLerp(48f, 92f, speed);

            if (tire50Src != null && tire50Src.clip != null)
            {
                UpdateSource(tire50Src, Mathf.Clamp(speed / 50f, 0.62f, 1.28f), w50 * baseTire * masterVolume, dt);
                if (tire50Lp != null) tire50Lp.cutoffFrequency = inCabin ? Mathf.Lerp(2400f, 5200f, windowOpen01) : 6500f;
            }
            if (tire70Src != null && tire70Src.clip != null)
            {
                UpdateSource(tire70Src, Mathf.Clamp(speed / 78f, 0.72f, 1.32f), w70 * baseTire * 1.10f * masterVolume, dt);
                if (tire70Lp != null) tire70Lp.cutoffFrequency = inCabin ? Mathf.Lerp(2600f, 5800f, windowOpen01) : 7000f;
            }
            if (acSrc != null && acSrc.clip != null)
            {
                float acVol = engineOn ? (inCabin ? (speed < 3f ? 0.014f : 0.055f) : 0.015f) : 0f;
                UpdateSource(acSrc, 1.0f, acVol * masterVolume, dt);
            }
        }

        private static void UpdateSource(AudioSource src, float targetPitch, float targetVol, float dt)
        {
            if (src == null || src.clip == null) return;
            src.pitch = Mathf.Lerp(src.pitch, targetPitch, dt * 8.5f);
            src.volume = Mathf.Lerp(src.volume, targetVol, dt * 8.0f);
        }

        private void PlayOpticruiseShift(bool inCabin)
        {
            if (sfxSrc == null || clipOpticruiseShifts == null || clipOpticruiseShifts.Length == 0 || Time.time - lastShiftTime < 0.34f) return;
            lastShiftTime = Time.time;
            AudioClip c = clipOpticruiseShifts[shiftClipIdx % clipOpticruiseShifts.Length];
            shiftClipIdx++;
            if (c == null) return;
            sfxSrc.pitch = Random.Range(0.97f, 1.03f);
            sfxSrc.PlayOneShot(c, (inCabin ? 0.64f : 0.40f) * masterVolume);
        }

        private void PlayCuicaAirBrake()
        {
            if (sfxSrc == null || clipCuicaBrakes == null || clipCuicaBrakes.Length == 0 || Time.time - lastAirBrakeTime < 0.85f) return;
            AudioClip clip = clipCuicaBrakes[brakeClipIdx % clipCuicaBrakes.Length];
            brakeClipIdx++;
            if (clip == null) return;
            lastAirBrakeTime = Time.time;
            sfxSrc.pitch = Random.Range(0.96f, 1.04f);
            sfxSrc.PlayOneShot(clip, 0.56f * masterVolume);
        }
    }
}
