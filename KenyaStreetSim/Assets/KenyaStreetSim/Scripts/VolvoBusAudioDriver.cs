using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Standalone 5-layer Real Field-Recorded Volvo Turbo Coach Audio Engine for the Marcopolo Paradiso 1800 DD
    /// Test Drive scene (uses the exact same real CC Volvo diesel, turbocharger spool, wastegate blow-off,
    /// VEB+ exhaust retarder, starter crank, pneumatic air-brake hiss & bus door WAVs from Resources/Audio/).
    /// </summary>
    public class VolvoBusAudioDriver : MonoBehaviour
    {
        public MarcopoloBusController bus;
        public MarcopoloTestDriveCamera camController;
        [Range(0f, 1f)] public float masterVolume = 0.85f;

        private AudioSource idleSrc;
        private AudioSource loadSrc;
        private AudioSource highSrc;
        private AudioSource turboSrc;
        private AudioSource retarderSrc;
        private AudioSource sfxSrc;

        private AudioLowPassFilter idleLp;
        private AudioLowPassFilter loadLp;
        private AudioLowPassFilter highLp;
        private AudioLowPassFilter turboLp;

        private AudioClip clipStart;
        private AudioClip clipBlowoff;
        private AudioClip clipAirBrake;
        private AudioClip clipDoor;
        private AudioClip clipHorn;
        private AudioSource hornSrc;
        private bool prevEngineRunning = true;

        private float turboBoost01;
        private float prevTurboBoost01;
        private float startupDuckTimer;
        private float shutdownSpoolTimer;
        private string lastGear = "N";
        private bool prevBraking;
        private bool prevParkingBrake;
        private bool prevDoorOpen;
        private float lastAirBrakeTime = -5f;
        private float lastBlowoffTime = -5f;

        private void Awake()
        {
            if (bus == null) bus = GetComponent<MarcopoloBusController>();
            if (camController == null) camController = FindAnyObjectByType<MarcopoloTestDriveCamera>();

            clipStart    = Resources.Load<AudioClip>("Audio/Volvo_Engine_Start");
            clipBlowoff  = Resources.Load<AudioClip>("Audio/Volvo_Turbo_Blowoff");
            clipAirBrake = Resources.Load<AudioClip>("Audio/Volvo_AirBrake_Hiss");
            clipDoor     = Resources.Load<AudioClip>("Audio/Volvo_Door_Pneumatic");
            clipHorn     = Resources.Load<AudioClip>("Audio/Volvo_Horn_DualAir");

            idleSrc = MakeLoop("VolvoIdleLoop", Resources.Load<AudioClip>("Audio/Volvo_Engine_Idle"), out idleLp, 1600f);
            loadSrc = MakeLoop("VolvoLoadLoop", Resources.Load<AudioClip>("Audio/Volvo_Engine_Load"), out loadLp, 2400f);
            highSrc = MakeLoop("VolvoHighLoop", Resources.Load<AudioClip>("Audio/Volvo_Engine_High"), out highLp, 3600f);
            turboSrc = MakeLoop("VolvoTurboLoop", Resources.Load<AudioClip>("Audio/Volvo_Turbo_Spool"), out turboLp, 5200f);
            retarderSrc = MakeLoop("VolvoRetarderLoop", Resources.Load<AudioClip>("Audio/Volvo_Retarder_Brake"), out _, 0f);

            var sfxGo = new GameObject("VolvoSfxOneShot");
            sfxGo.transform.SetParent(transform, false);
            sfxSrc = sfxGo.AddComponent<AudioSource>();
            sfxSrc.playOnAwake = false;
            sfxSrc.loop = false;
            sfxSrc.spatialBlend = 0f;

            var hornGo = new GameObject("VolvoHornOneShot");
            hornGo.transform.SetParent(transform, false);
            hornSrc = hornGo.AddComponent<AudioSource>();
            hornSrc.playOnAwake = false;
            hornSrc.loop = false;
            hornSrc.spatialBlend = 0f;
        }

        public void PlayRealAirHorn()
        {
            if (hornSrc != null && clipHorn != null)
            {
                hornSrc.Stop();
                hornSrc.clip = clipHorn;
                hornSrc.volume = 0.72f * masterVolume;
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
                startupDuckTimer = 2.4f;
                sfxSrc.pitch = 0.96f;
                sfxSrc.PlayOneShot(clipStart, 0.72f * masterVolume);
            }
        }

        private void Start()
        {
            if (sfxSrc != null && clipStart != null)
            {
                startupDuckTimer = 2.6f;
                sfxSrc.pitch = 0.96f;
                sfxSrc.PlayOneShot(clipStart, 0.72f * masterVolume);
            }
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

        private void Update()
        {
            if (bus == null) return;
            float dt = Time.deltaTime;
            if (startupDuckTimer > 0f) startupDuckTimer = Mathf.Max(0f, startupDuckTimer - dt);
            if (shutdownSpoolTimer > 0f) shutdownSpoolTimer = Mathf.Max(0f, shutdownSpoolTimer - dt);
            float startMask = startupDuckTimer > 0f ? Mathf.InverseLerp(2.4f, 0.4f, startupDuckTimer) : 1f;

            // Track Engine Ignition ON / OFF transitions on Marcopolo Test Drive!
            if (bus.EngineRunning != prevEngineRunning)
            {
                if (!bus.EngineRunning && !bus.IsCranking) shutdownSpoolTimer = 1.15f;
                prevEngineRunning = bus.EngineRunning;
            }
            if (!bus.EngineRunning)
            {
                float spool = shutdownSpoolTimer > 0f ? Mathf.Clamp01(shutdownSpoolTimer / 1.15f) : 0f;
                UpdateSource(idleSrc, Mathf.Lerp(0.45f, 0.85f, spool), spool * 0.24f * masterVolume, dt);
                UpdateSource(loadSrc, 0.72f, 0f, dt);
                UpdateSource(highSrc, 0.75f, 0f, dt);
                UpdateSource(turboSrc, 0.72f, 0f, dt);
                UpdateSource(retarderSrc, 0.80f, 0f, dt);
                return;
            }

            bool inCabin = camController != null && camController.mode == 1;
            float speed = bus.CurrentSpeedKmh;
            float rpm = Mathf.InverseLerp(650f, 2350f, bus.EngineRpm);
            float throttle = Mathf.Clamp01(Mathf.Abs(bus.ThrottleInput));
            float load = Mathf.Clamp01(throttle * 0.76f + rpm * 0.36f);

            // Real physical Volvo turbocharger boost lag + gentle gear-shift blow-off!
            float boostTarget = !bus.IsBraking
                ? Mathf.Clamp01(throttle * (0.45f + 0.55f * rpm) + Mathf.Max(0f, rpm - 0.35f) * 0.45f)
                : 0f;
            turboBoost01 = Mathf.MoveTowards(turboBoost01, boostTarget, (boostTarget > turboBoost01 ? 1.85f : (bus.IsBraking ? 4.2f : 2.6f)) * dt);

            if ((!bus.IsBraking && prevTurboBoost01 > 0.68f && throttle < 0.08f && speed > 32f)
                || (bus.GearLabel != lastGear && bus.GearLabel.StartsWith("D") && lastGear.StartsWith("D") && turboBoost01 > 0.40f))
            {
                PlayBlowoff();
            }
            lastGear = bus.GearLabel;
            prevTurboBoost01 = turboBoost01;

            // Clean single pneumatic air-brake exhale ONLY on brake release or parking brake toggle!
            if ((prevBraking && !bus.IsBraking) || (bus.ParkingBrakeOn != prevParkingBrake))
            {
                PlayAirBrake();
            }
            prevBraking = bus.IsBraking;
            prevParkingBrake = bus.ParkingBrakeOn;

            // Real bus pneumatic door hiss!
            if (bus.DoorOpen != prevDoorOpen)
            {
                prevDoorOpen = bus.DoorOpen;
                if (sfxSrc != null && clipDoor != null)
                {
                    sfxSrc.pitch = bus.DoorOpen ? 1.02f : 0.92f;
                    sfxSrc.PlayOneShot(clipDoor, 0.48f * masterVolume);
                }
            }

            float pitchOffset = 0.95f; // Deep 11-13L Volvo inline-6 character
            float idleWeight = Mathf.InverseLerp(0.68f, 0.05f, rpm) * (1f - throttle * 0.38f);
            float midBand = Mathf.Sin(Mathf.Clamp01(rpm * 1.15f) * Mathf.PI);
            float highWeight = Mathf.InverseLerp(0.32f, 0.92f, rpm) * (0.55f + 0.45f * Mathf.Clamp01(speed / 65f));
            float brakeEase = bus.IsBraking ? 0.35f : 1.0f;

            UpdateSource(idleSrc, Mathf.Lerp(0.92f, 1.32f, rpm * 0.80f + throttle * 0.12f) * pitchOffset,
                Mathf.Lerp(0.10f, 0.42f, idleWeight) * startMask * masterVolume, dt);
            UpdateSource(loadSrc, Mathf.Lerp(0.76f, 1.24f, rpm * 0.85f + throttle * 0.15f) * pitchOffset,
                Mathf.Lerp(0.03f, 0.52f, Mathf.Clamp01(load * (0.45f + 0.55f * midBand) + throttle * 0.35f)) * brakeEase * startMask * masterVolume, dt);
            UpdateSource(highSrc, Mathf.Lerp(0.80f, 1.26f, rpm * 0.82f + Mathf.Clamp01(speed / 120f) * 0.18f) * pitchOffset,
                Mathf.Lerp(0.0f, 0.46f, highWeight) * (bus.IsBraking ? 0.50f : 1.0f) * startMask * masterVolume, dt);
            UpdateSource(turboSrc, Mathf.Lerp(0.74f, 1.42f, rpm * 0.62f + turboBoost01 * 0.38f),
                Mathf.Lerp(0.0f, 0.34f, Mathf.Pow(turboBoost01, 1.35f)) * startMask * masterVolume, dt);

            float retStrength = (speed > 14f && bus.RetarderStage > 0) ? (bus.RetarderStage == 2 ? 0.75f : 0.42f) : 0f;
            UpdateSource(retarderSrc, Mathf.Lerp(0.80f, 1.18f, rpm) * pitchOffset,
                retStrength * 0.32f * startMask * masterVolume, dt);

            float cabScale = inCabin ? 0.72f : 1.0f;
            if (idleLp != null) idleLp.cutoffFrequency = Mathf.Lerp(1100f, 2400f, rpm * 0.6f + throttle * 0.4f) * cabScale;
            if (loadLp != null) loadLp.cutoffFrequency = Mathf.Lerp(1500f, 3800f, load) * cabScale;
            if (highLp != null) highLp.cutoffFrequency = Mathf.Lerp(2000f, 5200f, rpm) * cabScale;
            if (turboLp != null) turboLp.cutoffFrequency = inCabin ? 4200f : 6500f;
        }

        private static void UpdateSource(AudioSource src, float targetPitch, float targetVol, float dt)
        {
            if (src == null || src.clip == null) return;
            src.pitch = Mathf.Lerp(src.pitch, targetPitch, dt * 6.5f);
            src.volume = Mathf.Lerp(src.volume, targetVol, dt * 5.5f);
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
            if (sfxSrc == null || clipAirBrake == null || Time.time - lastAirBrakeTime < 1.15f) return;
            lastAirBrakeTime = Time.time;
            sfxSrc.pitch = Random.Range(0.96f, 1.04f);
            sfxSrc.PlayOneShot(clipAirBrake, 0.36f * masterVolume);
        }
    }
}
