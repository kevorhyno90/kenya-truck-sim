using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Procedural audio system using synthesized PCM AudioClips (with 5 ms fade envelopes)
    /// and a unified static gain layer (MusicVolume, SfxVolume, pause ducking).
    /// Covers street ambient bed, turbo-diesel Scania/Isuzu engine loop, pneumatic air-brake hiss,
    /// turn-indicator relay tick-tock, boarding blip, milestone sting, Kenyan horns, impact thud, and UI click.
    /// </summary>
    public class KenyaStreetAudio : MonoBehaviour
    {
        public static KenyaStreetAudio Instance { get; private set; }

        public enum EngineProfile
        {
            HeavyCoachDiesel,
            VolvoCoachTurbo,
            IsuzuCargoDiesel,
            PoliceLandCruiserV8
        }

        [Header("Real Field-Recorded Audio Assets (Wikimedia Commons CC0 / CC BY 4.0)")]
        public AudioClip realCoachEngineClip;
        public AudioClip realTruckEngineClip;
        public AudioClip realLandCruiserEngineClip;
        public AudioClip realRainWindowClip;
        public AudioClip realPoliceSirenClip;
        public AudioClip realBusDoorClip;
        public AudioClip realCoachHornClip;
        public AudioClip realCarHornClip;

        [Header("Gain Layer (0..1)")]
        [Range(0f, 1f)] public float musicVolume = 0.75f;
        [Range(0f, 1f)] public float sfxVolume = 0.85f;

        private bool isPausedDuck;
        private const float PauseDuckMultiplier = 0.5f; // ~ -6 dB

        private AudioSource ambientSource;
        private AudioSource engineSource;
        private AudioSource engineLoadSource;
        private AudioSource engineHighSource;
        private AudioSource turboSource;
        private AudioSource retarderSource;
        private AudioLowPassFilter engineLowPass;
        private AudioLowPassFilter engineLoadLowPass;
        private AudioLowPassFilter engineHighLowPass;
        private AudioLowPassFilter turboLowPass;
        private AudioSource sirenSource;
        private AudioSource rainSource;
        private AudioLowPassFilter rainLowPass;
        private AudioSource hornSource;
        private AudioSource doorSource;
        private AudioSource sfxSource;
        private AudioSource uiSource;

        // ETS2+ Multi-Layer Surface, Wind, Pneumatic & Doppler Immersion Sources
        private AudioSource roadHumSource;
        private AudioSource wetSpraySource;
        private AudioSource gravelSource;
        private AudioSource windSource;
        private AudioSource lowAirBuzzerSource;
        private AudioSource trafficPassSource;

        private AudioClip roadHumClip;
        private AudioClip wetSprayClip;
        private AudioClip gravelCrunchClip;
        private AudioClip windRushClip;
        private AudioClip lowAirBuzzerClip;
        private AudioClip gearShiftClunkClip;
        private AudioClip governorPurgeClip;
        private AudioClip suspensionThumpClip;
        private AudioClip trafficPassClip;

        private float currentRoadHumVol;
        private float currentRoadHumPitch = 0.85f;
        private float currentWetSprayVol;
        private float currentGravelVol;
        private float currentWindVol;
        private float currentLowAirVol;
        private float lastSuspensionThumpTime = -5f;
        private float lastTrafficWhooshTime = -5f;
        private float cabinOpenBlend;

        private AudioClip volvoStartRealClip;
        private AudioClip scaniaIdleStudioClip;
        private AudioClip scaniaLoadStudioClip;
        private AudioClip volvoHighRealClip;
        private AudioClip scaniaTurboSpoolClip;
        private AudioClip scaniaTurboFlutterClip;
        private AudioClip volvoRetarderRealClip;
        private AudioClip scaniaAirBrakeStudioClip;
        private AudioClip scaniaDoorStudioClip;
        private AudioClip volvoHornStockAirClip;
        private AudioClip volvoHornParariraSweetClip;
        private AudioClip volvoHornPararira17Clip;
        private AudioClip volvoHornParariraStecuClip;
        private AudioClip volvoHornDualAirClip;
        private AudioClip volvoHornExpressChimeClip;
        private AudioClip volvoHornAlpine3ToneClip;
        private AudioClip volvoHornBasuriRealClip;

        private float currentLoadVolumeFactor = 0.0f;
        private float currentLoadPitch = 0.88f;
        private float currentHighVolumeFactor = 0.0f;
        private float currentHighPitch = 0.86f;
        private float currentTurboVolumeFactor = 0.0f;
        private float currentTurboPitch = 0.82f;
        private float currentRetarderVolumeFactor = 0.0f;
        private float currentRetarderPitch = 0.90f;
        private float turboBoost01 = 0.0f;
        private float prevTurboBoost01 = 0.0f;
        private float startupDuckTimer = 0.0f;
        private float shutdownSpoolTimer = 0.0f;
        private float lastFlutterTime = -5f;

        private AudioClip ambientClip;
        private AudioClip coachEngineClip;
        private AudioClip isuzuEngineClip;
        private AudioClip landCruiserEngineClip;
        private AudioClip policeSirenClip;
        private AudioClip rainLoopClip;
        private AudioClip pickupBlipClip;
        private AudioClip milestoneStingClip;
        private AudioClip uiClickClip;
        private AudioClip enaHornClip;
        private AudioClip isuzuHornClip;
        private AudioClip policeHornClip;
        private AudioClip doorOpenClip;
        private AudioClip doorCloseClip;
        private AudioClip wiperSwishClip;
        private AudioClip bumpClip;
        private AudioClip airBrakeClip;
        private AudioClip indicatorTickClip;
        private AudioClip[] teloletClips;

        public int ActiveHornIndex { get; private set; } = 0; // 0 = Sweet Pararira, 1 = Pararira 17, 2 = Pararira Stecu, 3 = Dual Air Trumpet
        public string ActiveHornLabel => ActiveHornIndex switch
        {
            1 => "PARARIRA 17 MELODY",
            2 => "PARARIRA STECU MELODY",
            3 => "DUAL-TRUMPET AIR HORN",
            _ => "SWEET PARARIRA HORN"
        };
        public string ActiveHornShortLabel => ActiveHornIndex switch
        {
            1 => "PARARIRA 17",
            2 => "STECU",
            3 => "DUAL AIR",
            _ => "PARARIRA"
        };

        private EngineProfile currentEngineProfile = EngineProfile.HeavyCoachDiesel;
        private float currentEngineVolumeFactor = 0.22f;
        private float currentEnginePitch = 0.85f;
        private float currentRainIntensity = 0f;
        private bool isHornPlaying;
        private float lastAirBrakeTime = -5f;

        public AudioSource AmbientSource => ambientSource;
        public AudioSource EngineSource => engineSource;
        public AudioSource SfxSource => sfxSource;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            BuildClips();
            BuildSources();
            ApplyVolumes();
        }

        private void OnDisable()
        {
            SilenceAllLoops();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private bool loopsSilenced;

        /// <summary>Stops &amp; permanently mutes all legacy procedural engine/ambient/drone loops (used when VolvoBusAudioDriver owns coach audio).</summary>
        public void SilenceAllLoops()
        {
            loopsSilenced = true;
            currentEngineVolumeFactor = 0f;
            currentLoadVolumeFactor = 0f;
            currentHighVolumeFactor = 0f;
            currentTurboVolumeFactor = 0f;
            currentRetarderVolumeFactor = 0f;
            currentRoadHumVol = 0f;
            currentWetSprayVol = 0f;
            currentGravelVol = 0f;
            currentWindVol = 0f;
            currentLowAirVol = 0f;
            AudioSource[] all = { ambientSource, engineSource, engineLoadSource, engineHighSource, turboSource, retarderSource, sirenSource, roadHumSource, wetSpraySource, gravelSource, windSource, lowAirBuzzerSource, hornSource, doorSource, rainSource };
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                all[i].volume = 0f;
                if (all[i].isPlaying) all[i].Stop();
            }
        }

        private void BuildSources()
        {
            ambientSource = CreateSource("AmbientBed", loop: true, spatial: false);
            ambientSource.clip = ambientClip;
            ambientSource.Play();

            engineSource = CreateSource("EngineLoop", loop: true, spatial: false);
            engineSource.clip = scaniaIdleStudioClip != null ? scaniaIdleStudioClip : (realCoachEngineClip != null ? realCoachEngineClip : coachEngineClip);
            engineSource.pitch = 0.96f;
            engineLowPass = engineSource.gameObject.AddComponent<AudioLowPassFilter>();
            engineLowPass.cutoffFrequency = 1850f;
            engineSource.Play();

            engineLoadSource = CreateSource("EngineLoadLoop", loop: true, spatial: false);
            engineLoadSource.clip = scaniaLoadStudioClip != null ? scaniaLoadStudioClip : engineSource.clip;
            engineLoadSource.pitch = 0.86f;
            engineLoadSource.volume = 0f;
            engineLoadLowPass = engineLoadSource.gameObject.AddComponent<AudioLowPassFilter>();
            engineLoadLowPass.cutoffFrequency = 2600f;
            engineLoadSource.Play();

            engineHighSource = CreateSource("EngineHighCruiseLoop", loop: true, spatial: false);
            engineHighSource.clip = volvoHighRealClip != null ? volvoHighRealClip : engineLoadSource.clip;
            engineHighSource.pitch = 0.88f;
            engineHighSource.volume = 0f;
            engineHighLowPass = engineHighSource.gameObject.AddComponent<AudioLowPassFilter>();
            engineHighLowPass.cutoffFrequency = 3800f;
            if (engineHighSource.clip != null) engineHighSource.Play();

            turboSource = CreateSource("TurboSpoolLoop", loop: true, spatial: false);
            turboSource.clip = scaniaTurboSpoolClip;
            turboSource.pitch = 0.78f;
            turboSource.volume = 0f;
            turboLowPass = turboSource.gameObject.AddComponent<AudioLowPassFilter>();
            turboLowPass.cutoffFrequency = 5600f;
            if (scaniaTurboSpoolClip != null) turboSource.Play();

            retarderSource = CreateSource("VolvoRetarderLoop", loop: true, spatial: false);
            retarderSource.clip = volvoRetarderRealClip;
            retarderSource.pitch = 0.92f;
            retarderSource.volume = 0f;
            if (volvoRetarderRealClip != null) retarderSource.Play();

            sirenSource = CreateSource("PoliceSirenLoop", loop: true, spatial: false);
            sirenSource.clip = realPoliceSirenClip != null ? realPoliceSirenClip : policeSirenClip;
            sirenSource.volume = 0f;

            rainSource = CreateSource("RainLoop", loop: true, spatial: false);
            rainSource.clip = realRainWindowClip != null ? realRainWindowClip : rainLoopClip;
            rainSource.volume = 0f;
            rainLowPass = rainSource.gameObject.AddComponent<AudioLowPassFilter>();
            rainLowPass.cutoffFrequency = 1150f; // Cozy muffled cabin rain — pleasant & natural, ZERO harsh static!

            hornSource = CreateSource("HornSource", loop: false, spatial: false);
            doorSource = CreateSource("DoorSource", loop: false, spatial: false);
            sfxSource = CreateSource("SfxOneShot", loop: false, spatial: false);
            uiSource = CreateSource("UiOneShot", loop: false, spatial: false);

            // ETS2+ Multi-Layer Road, Spray, Murram Gravel, Wind, Low-Air & Traffic Doppler Sources
            roadHumSource = CreateSource("RoadTireHumLoop", loop: true, spatial: false);
            roadHumSource.clip = roadHumClip;
            roadHumSource.volume = 0f;
            if (roadHumClip != null) roadHumSource.Play();

            wetSpraySource = CreateSource("WetTarmacSprayLoop", loop: true, spatial: false);
            wetSpraySource.clip = wetSprayClip;
            wetSpraySource.volume = 0f;
            if (wetSprayClip != null) wetSpraySource.Play();

            gravelSource = CreateSource("MurramGravelLoop", loop: true, spatial: false);
            gravelSource.clip = gravelCrunchClip;
            gravelSource.volume = 0f;
            if (gravelCrunchClip != null) gravelSource.Play();

            windSource = CreateSource("AeroWindRushLoop", loop: true, spatial: false);
            windSource.clip = windRushClip;
            windSource.volume = 0f;
            if (windRushClip != null) windSource.Play();

            lowAirBuzzerSource = CreateSource("LowAirWarningBuzzer", loop: true, spatial: false);
            lowAirBuzzerSource.clip = lowAirBuzzerClip;
            lowAirBuzzerSource.volume = 0f;
            if (lowAirBuzzerClip != null) lowAirBuzzerSource.Play();

            trafficPassSource = CreateSource("TrafficPassDoppler", loop: false, spatial: false);
        }

        private AudioSource CreateSource(string childName, bool loop, bool spatial)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = spatial ? 1f : 0f;
            return src;
        }

        public void SetMusicVolume(float value)
        {
            musicVolume = Mathf.Clamp01(value);
            ApplyVolumes();
        }

        public void SetSfxVolume(float value)
        {
            sfxVolume = Mathf.Clamp01(value);
            ApplyVolumes();
        }

        public void SetPausedDuck(bool paused)
        {
            isPausedDuck = paused;
            ApplyVolumes();
        }

        public void ApplyVolumes()
        {
            float duck = isPausedDuck ? PauseDuckMultiplier : 1f;
            float loopGate = loopsSilenced ? 0f : 1f;
            if (ambientSource != null)
            {
                ambientSource.volume = 0.06f * musicVolume * duck * loopGate; // Subtle natural breeze, zero annoying drone
            }
            if (engineSource != null)
            {
                engineSource.volume = currentEngineVolumeFactor * sfxVolume * duck * loopGate;
                engineSource.pitch = currentEnginePitch;
            }
            if (engineLoadSource != null)
            {
                engineLoadSource.volume = currentLoadVolumeFactor * sfxVolume * duck * loopGate;
                engineLoadSource.pitch = currentLoadPitch;
            }
            if (engineHighSource != null)
            {
                engineHighSource.volume = currentHighVolumeFactor * sfxVolume * duck * loopGate;
                engineHighSource.pitch = currentHighPitch;
            }
            if (turboSource != null)
            {
                turboSource.volume = currentTurboVolumeFactor * sfxVolume * duck * loopGate;
                turboSource.pitch = currentTurboPitch;
            }
            if (retarderSource != null)
            {
                retarderSource.volume = currentRetarderVolumeFactor * sfxVolume * duck * loopGate;
                retarderSource.pitch = currentRetarderPitch;
            }
            if (sirenSource != null)
            {
                sirenSource.volume = sirenSource.isPlaying ? 0.24f * sfxVolume * duck * loopGate : 0f;
            }
            if (rainSource != null)
            {
                // Gentle cozy cabin rain on glass — never loud or harsh!
                rainSource.volume = currentRainIntensity * 0.16f * sfxVolume * duck * loopGate;
            }
            if (hornSource != null) hornSource.volume = 0.65f * sfxVolume * duck;
            if (doorSource != null) doorSource.volume = 0.55f * sfxVolume * duck;
            if (sfxSource != null)
            {
                sfxSource.volume = sfxVolume * duck;
            }
            if (uiSource != null)
            {
                uiSource.volume = sfxVolume;
            }
            if (roadHumSource != null)
            {
                roadHumSource.volume = currentRoadHumVol * sfxVolume * duck;
                roadHumSource.pitch = currentRoadHumPitch;
            }
            if (wetSpraySource != null)
            {
                wetSpraySource.volume = currentWetSprayVol * sfxVolume * duck;
            }
            if (gravelSource != null)
            {
                gravelSource.volume = currentGravelVol * sfxVolume * duck;
            }
            if (windSource != null)
            {
                windSource.volume = currentWindVol * sfxVolume * duck;
            }
            if (lowAirBuzzerSource != null)
            {
                lowAirBuzzerSource.volume = currentLowAirVol * sfxVolume * duck;
            }
            if (trafficPassSource != null)
            {
                trafficPassSource.volume = 0.72f * sfxVolume * duck;
            }
        }

        public void SetVehicleAudioProfile(EngineProfile profile)
        {
            currentEngineProfile = profile;
            if (engineSource == null) return;
            // Always prefer our silky 44.1kHz Studio Scania DC13 / V8 audio layers for long-distance coaches!
            AudioClip target = scaniaIdleStudioClip != null
                ? scaniaIdleStudioClip
                : (realCoachEngineClip != null ? realCoachEngineClip : coachEngineClip);
            if (target != null && engineSource.clip != target)
            {
                engineSource.clip = target;
                engineSource.Play();
            }
            if (engineLoadSource != null && scaniaLoadStudioClip != null && engineLoadSource.clip != scaniaLoadStudioClip)
            {
                engineLoadSource.clip = scaniaLoadStudioClip;
                engineLoadSource.Play();
            }
        }

        public void SetRainIntensity(float intensity)
        {
            currentRainIntensity = Mathf.Clamp01(intensity);
            if (rainSource != null)
            {
                if (currentRainIntensity > 0.02f && !rainSource.isPlaying)
                {
                    rainSource.Play();
                }
                else if (currentRainIntensity <= 0.01f && rainSource.isPlaying)
                {
                    rainSource.Stop();
                }
            }
            ApplyVolumes();
        }

        public void PlayDoorPneumatic(bool open)
        {
            if (doorSource != null && scaniaDoorStudioClip != null)
            {
                CancelInvoke(nameof(StopDoorBurst));
                doorSource.clip = scaniaDoorStudioClip;
                doorSource.time = 0f;
                doorSource.pitch = open ? 1.02f : 0.90f;
                doorSource.Play();
                Invoke(nameof(StopDoorBurst), scaniaDoorStudioClip.length + 0.05f);
                return;
            }
            if (sfxSource == null) return;
            AudioClip clip = open ? doorOpenClip : doorCloseClip;
            if (clip == null) return;
            sfxSource.pitch = open ? 1.0f : 0.90f;
            sfxSource.PlayOneShot(clip, 0.52f);
        }

        private void StopDoorBurst()
        {
            if (doorSource != null && doorSource.isPlaying) doorSource.Stop();
        }

        public void PlayWiperSwish()
        {
            if (sfxSource == null || wiperSwishClip == null) return;
            sfxSource.pitch = Random.Range(0.95f, 1.05f);
            sfxSource.PlayOneShot(wiperSwishClip, 0.14f);
        }

        public void PlayEngineStartup()
        {
            if (loopsSilenced || EnaCoachKenyaMapBridge.IsActiveMapBridge) return;
            shutdownSpoolTimer = 0f;
            if (sfxSource == null || volvoStartRealClip == null) return;
            startupDuckTimer = 2.6f;
            sfxSource.pitch = currentEngineProfile == EngineProfile.VolvoCoachTurbo ? 0.96f : 1.0f;
            sfxSource.PlayOneShot(volvoStartRealClip, 0.72f);
        }

        public void PlayEngineShutdown()
        {
            startupDuckTimer = 0f;
            shutdownSpoolTimer = 1.15f;
            turboBoost01 = 0f;
            prevTurboBoost01 = 0f;
            PlayUiClick();
        }

        public void UpdateEngine(float speedKmh, float throttleAbs, bool isRunning, float rpmNormalized = 0f, int retarderStage = 0, bool isBraking = false, float externalTurbo01 = 0f, bool isOnMurram = false, bool lowAirWarning = false)
        {
            if (engineSource == null) return;
            float dt = Time.unscaledDeltaTime;
            if (startupDuckTimer > 0f) startupDuckTimer = Mathf.Max(0f, startupDuckTimer - dt);
            if (shutdownSpoolTimer > 0f) shutdownSpoolTimer = Mathf.Max(0f, shutdownSpoolTimer - dt);
            float startMask = startupDuckTimer > 0f ? Mathf.InverseLerp(2.4f, 0.4f, startupDuckTimer) : 1f;

            var activeCam = StreetGameLoop.Instance != null ? StreetGameLoop.Instance.streetCamera : RealWorld.KenyaRealWorldDriveController.ActiveCameraStatic;
            bool inCabin = activeCam != null && activeCam.CurrentMode == KenyaStreetCamera.CameraMode.CockpitRHD;

            // Acoustic door-open cabin contrast: opening Door [O] opens cabin acoustics to outside world!
            bool doorOpen = false;
            var activeVeh = StreetGameLoop.Instance != null ? StreetGameLoop.Instance.ActiveVehicle : RealWorld.KenyaRealWorldDriveController.ActiveVehicleStatic;
            if (activeVeh != null)
            {
                var dw = activeVeh.GetComponent<KenyaVehicleDoorAndWipers>();
                if (dw != null) doorOpen = dw.DoorOpen;
            }
            float targetOpenFactor = (!inCabin || doorOpen) ? 1f : 0f;
            cabinOpenBlend = Mathf.MoveTowards(cabinOpenBlend, targetOpenFactor, dt * 3.0f);

            // Continuous Surface, Wet Spray, Murram Gravel & Aero Wind Layers (active even when coasting with engine off!)
            float spd01 = Mathf.Clamp01(speedKmh / 105f);
            float cabinDamp = Mathf.Lerp(0.72f, 1.0f, cabinOpenBlend);
            float targetRoadVol = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 95f, speedKmh)) * 0.24f * cabinDamp;
            currentRoadHumVol = Mathf.Lerp(currentRoadHumVol, targetRoadVol, dt * 5f);
            currentRoadHumPitch = Mathf.Lerp(currentRoadHumPitch, Mathf.Lerp(0.74f, 1.38f, spd01), dt * 5f);

            float targetWetVol = currentRainIntensity * Mathf.InverseLerp(12f, 88f, speedKmh) * 0.26f * cabinDamp;
            currentWetSprayVol = Mathf.Lerp(currentWetSprayVol, targetWetVol, dt * 4f);

            float targetGravelVol = (isOnMurram && speedKmh > 6f) ? Mathf.InverseLerp(6f, 60f, speedKmh) * 0.28f * cabinDamp : 0f;
            currentGravelVol = Mathf.Lerp(currentGravelVol, targetGravelVol, dt * 7f);

            float targetWindVol = Mathf.InverseLerp(50f, 118f, speedKmh) * 0.16f * Mathf.Lerp(0.65f, 1.1f, cabinOpenBlend);
            currentWindVol = Mathf.Lerp(currentWindVol, targetWindVol, dt * 3.5f);

            // Low-air pressure cabin warning buzzer (< 5.5 bar while ignition on)
            float targetLowAirVol = (isRunning && lowAirWarning) ? 0.24f : 0f;
            currentLowAirVol = Mathf.Lerp(currentLowAirVol, targetLowAirVol, dt * 10f);

            // Rain low-pass opens when stepping outside or opening coach door!
            if (rainLowPass != null)
                rainLowPass.cutoffFrequency = Mathf.Lerp(1150f, 4400f, cabinOpenBlend);

            // When engine is switched OFF, organically spool diesel pitch & volume cleanly down to total silence!
            if (!isRunning)
            {
                turboBoost01 = Mathf.MoveTowards(turboBoost01, 0f, 3.8f * dt);
                prevTurboBoost01 = turboBoost01;
                float spoolDown = shutdownSpoolTimer > 0f ? Mathf.Clamp01(shutdownSpoolTimer / 1.15f) : 0f;
                currentEnginePitch = Mathf.Lerp(currentEnginePitch, Mathf.Lerp(0.42f, 0.85f, spoolDown), dt * 5f);
                currentEngineVolumeFactor = Mathf.Lerp(currentEngineVolumeFactor, spoolDown * 0.24f, dt * 6f);
                currentLoadVolumeFactor = Mathf.Lerp(currentLoadVolumeFactor, 0f, dt * 8f);
                currentHighVolumeFactor = Mathf.Lerp(currentHighVolumeFactor, 0f, dt * 8f);
                currentTurboVolumeFactor = Mathf.Lerp(currentTurboVolumeFactor, 0f, dt * 8f);
                currentRetarderVolumeFactor = Mathf.Lerp(currentRetarderVolumeFactor, 0f, dt * 8f);
                ApplyVolumes();
                return;
            }

            bool isVolvo = currentEngineProfile == EngineProfile.VolvoCoachTurbo;
            // Subtle Volvo D11/D13 inline-6 pitch character (deeper 11-13L resonance vs Scania/MAN)
            float pitchOffset = isVolvo ? 0.95f : 1.00f;

            float rpm = Mathf.Clamp01(rpmNormalized);
            float throttle = Mathf.Clamp01(throttleAbs);
            float load = Mathf.Clamp01(throttle * 0.76f + rpm * 0.36f);

            // Realistic physical Volvo turbocharger boost lag (blends real physics turbo bar + RPM spool!)
            float boostTarget = (isRunning && !isBraking)
                ? Mathf.Max(externalTurbo01, Mathf.Clamp01(throttle * (0.45f + 0.55f * rpm) + Mathf.Max(0f, rpm - 0.35f) * 0.45f))
                : 0f;
            float boostRate = boostTarget > turboBoost01 ? 1.85f : (isBraking ? 4.2f : 2.6f);
            turboBoost01 = Mathf.MoveTowards(turboBoost01, boostTarget, boostRate * dt);
            if (isRunning && !isBraking && prevTurboBoost01 > 0.68f && throttle < 0.08f && speedKmh > 32f)
            {
                PlayTurboFlutter();
            }
            prevTurboBoost01 = turboBoost01;

            // 1. Real Volvo Deep Inline-6 Idle Layer (strong warm purr at idle, smoothly yields to Mid & High bands)
            float idleWeight = Mathf.InverseLerp(0.68f, 0.05f, rpm) * (1f - throttle * 0.38f);
            float targetIdlePitch = (isRunning ? Mathf.Lerp(0.92f, 1.32f, rpm * 0.80f + throttle * 0.12f) : 0.88f) * pitchOffset;
            float targetIdleVol   = (isRunning ? Mathf.Lerp(0.10f, 0.42f, idleWeight) : 0.12f) * startMask;

            // 2. Real Volvo Mid-RPM Heavy Diesel Load Pull Layer
            float midBand = Mathf.Sin(Mathf.Clamp01(rpm * 1.15f) * Mathf.PI);
            float brakeEase = isBraking ? 0.35f : 1.0f;
            float targetLoadPitch = (isRunning ? Mathf.Lerp(0.76f, 1.24f, rpm * 0.85f + throttle * 0.15f) : 0.74f) * pitchOffset;
            float targetLoadVol   = (isRunning ? Mathf.Lerp(0.03f, 0.52f, Mathf.Clamp01(load * (0.45f + 0.55f * midBand) + throttle * 0.35f)) * brakeEase : 0.0f) * startMask;

            // 3. Real Volvo High-RPM Highway Cruise & Exhaust Roar Layer
            float highWeight = Mathf.InverseLerp(0.32f, 0.92f, rpm) * (0.55f + 0.45f * Mathf.Clamp01(speedKmh / 65f));
            float targetHighPitch = (isRunning ? Mathf.Lerp(0.80f, 1.26f, rpm * 0.82f + Mathf.Clamp01(speedKmh / 120f) * 0.18f) : 0.78f) * pitchOffset;
            float targetHighVol   = (isRunning ? Mathf.Lerp(0.0f, 0.46f, highWeight) * (isBraking ? 0.50f : 1.0f) : 0.0f) * startMask;

            // 4. Real Volvo Turbocharger Spool Whistle
            float targetTurboPitch = Mathf.Lerp(0.74f, 1.42f, rpm * 0.62f + turboBoost01 * 0.38f);
            float targetTurboVol   = (isRunning ? Mathf.Lerp(0.0f, isVolvo ? 0.34f : 0.28f, Mathf.Pow(turboBoost01, 1.35f)) : 0.0f) * startMask;

            // 5. Real 3-Stage VEB+ / Hydraulic Retarder
            float retStrength = 0f;
            if (isRunning && speedKmh > 12f && retarderStage > 0)
            {
                retStrength = retarderStage switch { 1 => 0.36f, 2 => 0.64f, _ => 0.90f };
            }
            float targetRetPitch = Mathf.Lerp(0.80f, 1.22f, rpm) * pitchOffset;
            float targetRetVol   = retStrength * 0.34f * startMask;

            currentEnginePitch = Mathf.Lerp(currentEnginePitch, targetIdlePitch, dt * 7f);
            currentEngineVolumeFactor = Mathf.Lerp(currentEngineVolumeFactor, targetIdleVol, dt * 6f);
            currentLoadPitch = Mathf.Lerp(currentLoadPitch, targetLoadPitch, dt * 7f);
            currentLoadVolumeFactor = Mathf.Lerp(currentLoadVolumeFactor, targetLoadVol, dt * 6f);
            currentHighPitch = Mathf.Lerp(currentHighPitch, targetHighPitch, dt * 6f);
            currentHighVolumeFactor = Mathf.Lerp(currentHighVolumeFactor, targetHighVol, dt * 5f);
            currentTurboPitch = Mathf.Lerp(currentTurboPitch, targetTurboPitch, dt * 4.5f);
            currentTurboVolumeFactor = Mathf.Lerp(currentTurboVolumeFactor, targetTurboVol, dt * 4.5f);
            currentRetarderPitch = Mathf.Lerp(currentRetarderPitch, targetRetPitch, dt * 6f);
            currentRetarderVolumeFactor = Mathf.Lerp(currentRetarderVolumeFactor, targetRetVol, dt * 5f);

            // Acoustic double-glazed coach cabin warmth inside Cockpit vs full open exhaust outside or when Door [O] opens!
            float cabinScale = Mathf.Lerp(0.68f, 1.0f, cabinOpenBlend);
            if (engineLowPass != null)
                engineLowPass.cutoffFrequency = Mathf.Lerp(1100f, 2500f, rpm * 0.6f + throttle * 0.4f) * cabinScale;
            if (engineLoadLowPass != null)
                engineLoadLowPass.cutoffFrequency = Mathf.Lerp(1500f, 3900f, load) * cabinScale;
            if (engineHighLowPass != null)
                engineHighLowPass.cutoffFrequency = Mathf.Lerp(2000f, 5400f, rpm) * cabinScale;
            if (turboLowPass != null)
                turboLowPass.cutoffFrequency = Mathf.Lerp(3800f, 6800f, cabinOpenBlend);

            ApplyVolumes();
        }

        public void PlayTurboFlutter()
        {
            if (sfxSource == null || scaniaTurboFlutterClip == null) return;
            if (Time.time - lastFlutterTime < 0.55f) return;
            lastFlutterTime = Time.time;
            sfxSource.pitch = Random.Range(0.95f, 1.06f);
            sfxSource.PlayOneShot(scaniaTurboFlutterClip, 0.28f);
        }

        public void SetPoliceSiren(bool active)
        {
            if (sirenSource == null || policeSirenClip == null) return;
            if (active && !sirenSource.isPlaying)
            {
                sirenSource.Play();
            }
            else if (!active && sirenSource.isPlaying)
            {
                sirenSource.Stop();
            }
            ApplyVolumes();
        }

        public void PlayAirBrakeHiss()
        {
            AudioClip clip = scaniaAirBrakeStudioClip != null ? scaniaAirBrakeStudioClip : airBrakeClip;
            if (sfxSource == null || clip == null) return;
            if (Time.time - lastAirBrakeTime < 0.85f) return;
            lastAirBrakeTime = Time.time;
            sfxSource.pitch = Random.Range(0.96f, 1.04f);
            sfxSource.PlayOneShot(clip, 0.36f);
        }

        public void PlayAirGovernorPurge()
        {
            AudioClip clip = governorPurgeClip ?? scaniaAirBrakeStudioClip ?? airBrakeClip;
            if (sfxSource == null || clip == null) return;
            sfxSource.pitch = Random.Range(1.06f, 1.16f);
            sfxSource.PlayOneShot(clip, 0.38f);
        }

        public void PlayGearShiftClunk()
        {
            if (sfxSource == null || gearShiftClunkClip == null) return;
            sfxSource.pitch = Random.Range(0.94f, 1.06f);
            sfxSource.PlayOneShot(gearShiftClunkClip, 0.32f);
        }

        public void PlaySuspensionBump(float intensity = 0.6f)
        {
            if (sfxSource == null || suspensionThumpClip == null) return;
            if (Time.time - lastSuspensionThumpTime < 0.24f) return;
            lastSuspensionThumpTime = Time.time;
            sfxSource.pitch = Random.Range(0.88f, 1.08f);
            sfxSource.PlayOneShot(suspensionThumpClip, Mathf.Clamp(intensity * 0.45f, 0.14f, 0.48f));
        }

        public void PlayTrafficPassWhoosh(float panLR, float relSpeedKmh, bool isHeavy)
        {
            if (loopsSilenced || BusStageZone.AnyPlayerInsideStage) return;
            if (trafficPassSource == null || trafficPassClip == null) return;
            if (Time.time - lastTrafficWhooshTime < 0.38f) return;
            lastTrafficWhooshTime = Time.time;
            float speedFactor = Mathf.Clamp01((relSpeedKmh - 24f) / 110f);
            float cabinFactor = Mathf.Lerp(0.55f, 1.0f, cabinOpenBlend);
            trafficPassSource.panStereo = Mathf.Clamp(panLR, -0.85f, 0.85f);
            trafficPassSource.pitch = (isHeavy ? 0.78f : 1.08f) + speedFactor * 0.26f;
            trafficPassSource.PlayOneShot(trafficPassClip, Mathf.Lerp(0.22f, 0.72f, speedFactor) * (isHeavy ? 1.15f : 0.82f) * cabinFactor);
        }

        public void PlayIndicatorTick(bool highTone)
        {
            if (uiSource == null || indicatorTickClip == null) return;
            uiSource.pitch = highTone ? 1.18f : 0.86f;
            uiSource.PlayOneShot(indicatorTickClip, 0.40f);
        }

        public void PlayPickupBlip()
        {
            if (sfxSource == null || pickupBlipClip == null) return;
            sfxSource.pitch = Random.Range(0.92f, 1.08f);
            sfxSource.PlayOneShot(pickupBlipClip, 0.85f);
        }

        public void PlayMilestoneSting()
        {
            if (sfxSource == null || milestoneStingClip == null) return;
            sfxSource.pitch = 1f;
            sfxSource.PlayOneShot(milestoneStingClip, 0.95f);
        }

        public void PlayUiClick()
        {
            if (uiSource == null || uiClickClip == null) return;
            uiSource.pitch = Random.Range(0.96f, 1.04f);
            uiSource.PlayOneShot(uiClickClip, 0.65f);
        }

        public void CycleCustomHornProfile() => CycleHornProfile();

        public void CycleHornProfile()
        {
            ActiveHornIndex = (ActiveHornIndex + 1) % 4;
            PlayerPrefs.SetInt("KenyaVolvo_HornIdx_v3", ActiveHornIndex);
            PlayUiClick();
            StreetGameLoop.Instance?.hud?.ShowToast($"CUSTOM HORN SELECTED: {ActiveHornLabel}  (PRESS [F5] OR DASH BUTTON)");
        }

        public void PlayStockHorn(bool isCoach = true)
        {
            AudioClip clip = volvoHornStockAirClip ?? volvoHornDualAirClip ?? enaHornClip;
            PlayHornClipDirect(clip, maxSeconds: 1.85f);
        }

        public void PlayCustomParariraHorn()
        {
            PlayRealCoachHorn(ActiveHornIndex);
        }

        public void PlaySelectedHornOnce()
        {
            PlayRealCoachHorn(ActiveHornIndex);
        }

        public void PlayTeloletRiff(int riffIndex)
        {
            PlayRealCoachHorn(Mathf.Clamp(riffIndex, 0, 3));
        }

        public void PlayRealCoachHorn(int hornIdx)
        {
            AudioClip clip = hornIdx switch
            {
                0 => volvoHornParariraSweetClip ?? volvoHornBasuriRealClip ?? volvoHornDualAirClip ?? enaHornClip,
                1 => volvoHornPararira17Clip    ?? volvoHornParariraSweetClip ?? volvoHornDualAirClip ?? enaHornClip,
                2 => volvoHornParariraStecuClip ?? volvoHornParariraSweetClip ?? volvoHornDualAirClip ?? enaHornClip,
                _ => volvoHornDualAirClip       ?? volvoHornStockAirClip ?? enaHornClip
            };
            PlayHornClipDirect(clip, maxSeconds: 8.5f);
        }

        private void PlayHornClipDirect(AudioClip clip, float maxSeconds)
        {
            if (clip == null || hornSource == null) return;

            CancelInvoke(nameof(StopHornBurst));
            CancelInvoke(nameof(ResetHornCooldown));
            isHornPlaying = true;
            hornSource.Stop();
            hornSource.clip = clip;
            hornSource.time = 0f;
            hornSource.pitch = 1.0f;
            hornSource.Play();
            float playLen = Mathf.Min(clip.length + 0.06f, maxSeconds);
            Invoke(nameof(StopHornBurst), playLen);
            Invoke(nameof(ResetHornCooldown), Mathf.Min(clip.length * 0.45f, 0.9f));

            BroadcastHornToTrafficAndPedestrians();
        }

        private void BroadcastHornToTrafficAndPedestrians()
        {
            var veh = StreetGameLoop.Instance != null
                ? StreetGameLoop.Instance.ActiveVehicle
                : RealWorld.KenyaRealWorldDriveController.ActiveVehicleStatic;
            if (veh == null) return;

            Vector3 vPos = veh.transform.position;
            Vector3 vFwd = veh.transform.forward;

            // Real Kenyan highway response: nearby/stopped vehicles ahead smoothly pull aside or move to give way!
            KenyaSplineTraffic.NotifyPlayerHorn(vPos, vFwd);
            KenyaTrafficVehicle.NotifyPlayerHorn(vPos, vFwd);

            // Nearby roadside Kenyan commuters & pedestrians look over and wave happily!
            foreach (var ped in FindObjectsByType<KenyaPedestrianAI>())
            {
                if (ped != null && (ped.transform.position - vPos).sqrMagnitude < 1600f)
                {
                    ped.TriggerTeloletWave();
                }
            }
        }

        public void PlayHorn(bool isCoach)
        {
            if (currentEngineProfile == EngineProfile.PoliceLandCruiserV8)
            {
                PlayHornForProfile(EngineProfile.PoliceLandCruiserV8);
                return;
            }
            PlayRealCoachHorn(ActiveHornIndex);
        }

        public void PlayHornForProfile(EngineProfile profile)
        {
            if (isHornPlaying) return;
            if (profile != EngineProfile.PoliceLandCruiserV8 && volvoHornDualAirClip != null)
            {
                PlayRealCoachHorn(ActiveHornIndex);
                return;
            }
            AudioClip clip = profile switch
            {
                EngineProfile.HeavyCoachDiesel => (volvoHornDualAirClip != null ? volvoHornDualAirClip : enaHornClip),
                EngineProfile.PoliceLandCruiserV8 => (realCarHornClip != null ? realCarHornClip : policeHornClip),
                _ => (volvoHornDualAirClip != null ? volvoHornDualAirClip : isuzuHornClip)
            };
            if (clip == null) return;
            isHornPlaying = true;

            if (hornSource != null)
            {
                CancelInvoke(nameof(StopHornBurst));
                hornSource.clip = clip;
                hornSource.time = 0f;
                hornSource.pitch = profile == EngineProfile.IsuzuCargoDiesel ? 0.88f : 1.0f;
                hornSource.Play();
                float dur = Mathf.Min(clip.length, 1.05f);
                Invoke(nameof(StopHornBurst), dur);
                Invoke(nameof(ResetHornCooldown), dur + 0.12f);
                BroadcastHornToTrafficAndPedestrians();
            }
            else if (sfxSource != null)
            {
                sfxSource.pitch = 1f;
                sfxSource.PlayOneShot(clip, 0.72f);
                Invoke(nameof(ResetHornCooldown), 0.65f);
                BroadcastHornToTrafficAndPedestrians();
            }
        }

        private void StopHornBurst()
        {
            if (hornSource != null && hornSource.isPlaying) hornSource.Stop();
        }

        private void ResetHornCooldown() => isHornPlaying = false;

        public void PlayBump(float intensity = 1f)
        {
            if (sfxSource == null || bumpClip == null) return;
            sfxSource.pitch = Random.Range(0.88f, 1.06f);
            sfxSource.PlayOneShot(bumpClip, Mathf.Clamp(intensity, 0.35f, 1f));
        }

        private void BuildClips()
        {
            // Load REAL field-recorded 44.1 kHz Volvo Turbo Coach engine, turbo, retarder, air-brake, door & pneumatic horn WAVs!
            volvoStartRealClip       = Resources.Load<AudioClip>("Audio/Volvo_Engine_Start");
            scaniaIdleStudioClip     = Resources.Load<AudioClip>("Audio/Volvo_Engine_Idle") ?? Resources.Load<AudioClip>("Audio/Scania_Engine_Idle");
            scaniaLoadStudioClip     = Resources.Load<AudioClip>("Audio/Volvo_Engine_Load") ?? Resources.Load<AudioClip>("Audio/Scania_Engine_Load");
            volvoHighRealClip        = Resources.Load<AudioClip>("Audio/Volvo_Engine_High");
            scaniaTurboSpoolClip     = Resources.Load<AudioClip>("Audio/Volvo_Turbo_Spool") ?? Resources.Load<AudioClip>("Audio/Scania_Turbo_Spool");
            scaniaTurboFlutterClip   = Resources.Load<AudioClip>("Audio/Volvo_Turbo_Blowoff") ?? Resources.Load<AudioClip>("Audio/Scania_Turbo_Flutter");
            volvoRetarderRealClip    = Resources.Load<AudioClip>("Audio/Volvo_Retarder_Brake");
            scaniaAirBrakeStudioClip = Resources.Load<AudioClip>("Audio/Volvo_AirBrake_Hiss") ?? Resources.Load<AudioClip>("Audio/Scania_AirBrake_Hiss");
            scaniaDoorStudioClip     = Resources.Load<AudioClip>("Audio/Volvo_Door_Pneumatic") ?? Resources.Load<AudioClip>("Audio/Scania_Door_Pneumatic");
            volvoHornStockAirClip      = Resources.Load<AudioClip>("Audio/Volvo_Horn_StockAir");
            volvoHornParariraSweetClip = Resources.Load<AudioClip>("Audio/Volvo_Horn_ParariraSweet");
            volvoHornPararira17Clip    = Resources.Load<AudioClip>("Audio/Volvo_Horn_Pararira17");
            volvoHornParariraStecuClip = Resources.Load<AudioClip>("Audio/Volvo_Horn_ParariraStecu");
            volvoHornDualAirClip       = Resources.Load<AudioClip>("Audio/Volvo_Horn_DualAir");
            volvoHornExpressChimeClip  = Resources.Load<AudioClip>("Audio/Volvo_Horn_ExpressChime");
            volvoHornAlpine3ToneClip   = Resources.Load<AudioClip>("Audio/Volvo_Horn_Alpine3Tone");
            volvoHornBasuriRealClip    = Resources.Load<AudioClip>("Audio/Volvo_Horn_BasuriReal");

            const int sr = 22050;
            ambientClip = SynthesizeAmbientBed(sr, 6.0f);
            coachEngineClip = SynthesizeTurboDieselEngine(sr, 2.0f);
            isuzuEngineClip = SynthesizeIsuzuCargoDiesel(sr, 2.0f);
            landCruiserEngineClip = SynthesizeLandCruiserV8Diesel(sr, 2.0f);
            policeSirenClip = SynthesizePoliceSiren(sr, 2.4f);
            rainLoopClip = SynthesizeRainLoop(sr, 4.0f);
            pickupBlipClip = SynthesizePickupBlip(sr, 0.11f);
            milestoneStingClip = SynthesizeMilestoneSting(sr);
            roadHumClip = SynthesizeRoadTireHum(sr, 3.0f);
            wetSprayClip = SynthesizeWetTarmacSpray(sr, 3.0f);
            gravelCrunchClip = SynthesizeMurramGravel(sr, 2.5f);
            windRushClip = SynthesizeAeroWindRush(sr, 3.5f);
            lowAirBuzzerClip = SynthesizeLowAirBuzzer(sr, 0.72f);
            gearShiftClunkClip = SynthesizeGearShiftClunk(sr, 0.16f);
            governorPurgeClip = SynthesizeGovernorPurge(sr, 0.42f);
            suspensionThumpClip = SynthesizeSuspensionThump(sr, 0.18f);
            trafficPassClip = SynthesizeTrafficPassWhoosh(sr, 0.78f);
            uiClickClip = SynthesizeUiClick(sr, 0.025f);
            enaHornClip = SynthesizeCoachHorn(sr, 0.65f);
            isuzuHornClip = SynthesizeTruckHorn(sr, 0.60f);
            policeHornClip = SynthesizeToyotaDualDiscHorn(sr, 0.42f);
            doorOpenClip = SynthesizePneumaticDoor(sr, 0.52f, opening: true);
            doorCloseClip = SynthesizePneumaticDoor(sr, 0.46f, opening: false);
            wiperSwishClip = SynthesizeWiperSwish(sr, 0.22f);
            bumpClip = SynthesizeBump(sr, 0.18f);
            airBrakeClip = SynthesizeAirBrake(sr, 0.42f);
            indicatorTickClip = SynthesizeIndicatorTick(sr, 0.018f);
            ActiveHornIndex = Mathf.Clamp(PlayerPrefs.GetInt("KenyaVolvo_HornIdx_v3", 0), 0, 3);
            teloletClips = new[]
            {
                volvoHornExpressChimeClip ?? volvoHornDualAirClip ?? enaHornClip,
                volvoHornAlpine3ToneClip ?? volvoHornDualAirClip ?? enaHornClip,
                volvoHornBasuriRealClip ?? volvoHornDualAirClip ?? enaHornClip
            };
            muffledThunderClip = SynthesizeMuffledCabinThunder(sr, 3.8f);
        }

        private AudioClip muffledThunderClip;

        public void PlayMuffledThunder()
        {
            if (sfxSource == null || muffledThunderClip == null) return;
            // Intentionally subtle & cozy muffled inside-cabin thunder (never loud or harsh!)
            sfxSource.PlayOneShot(muffledThunderClip, sfxVolume * 0.24f);
        }

        private static AudioClip SynthesizeMuffledCabinThunder(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(90901);
            // Triple low-pass cascade emulates thick coach glass & roof insulation muffling distant thunder!
            float lp1 = 0f, lp2 = 0f, lp3 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float nt = i / (float)n;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Rolling multi-boom cloud rumble envelope
                float boom = Mathf.Exp(-t * 1.15f) * (0.65f + 0.35f * Mathf.Sin(t * 7.2f))
                           + 0.48f * Mathf.Exp(-Mathf.Abs(t - 0.85f) * 2.4f)
                           + 0.28f * Mathf.Exp(-Mathf.Abs(t - 1.75f) * 2.0f);
                float attack = Mathf.Clamp01(t * 5.5f);
                float tail = Mathf.Clamp01((1f - nt) * 4f);
                // Very warm low-pass (~140 Hz cutoff -> deep muted distant rumble inside cabin!)
                lp1 += 0.022f * (white - lp1);
                lp2 += 0.018f * (lp1 - lp2);
                lp3 += 0.014f * (lp2 - lp3);
                float sub = Mathf.Sin(2f * Mathf.PI * 46f * t) * 0.22f * Mathf.Exp(-t * 1.4f);
                data[i] = Mathf.Clamp((lp3 * 9.5f + sub) * boom * attack * tail, -0.85f, 0.85f);
            }
            ApplyFade(data, sr, 0.05f);
            return CreateClip("MuffledCabinThunder", data, sr);
        }

        private static AudioClip SynthesizeTeloletMelody(int sr, (float freq, float dur)[] notes)
        {
            float totalSec = 0.05f;
            for (int i = 0; i < notes.Length; i++) totalSec += notes[i].dur + 0.025f;
            int totalSamples = Mathf.CeilToInt(sr * totalSec);
            float[] data = new float[totalSamples];

            int cursor = 0;
            for (int n = 0; n < notes.Length; n++)
            {
                float f = notes[n].freq;
                int len = Mathf.RoundToInt(notes[n].dur * sr);
                int gap = Mathf.RoundToInt(0.025f * sr);
                if (f > 20f)
                {
                    for (int i = 0; i < len && cursor + i < totalSamples; i++)
                    {
                        float t = i / (float)sr;
                        float nt = i / (float)Mathf.Max(1, len);
                        // Crisp pneumatic air-horn envelope with tiny brass pitch scoop
                        float env = Mathf.Min(1f, nt * 18f) * Mathf.Min(1f, (1f - nt) * 14f);
                        float scoop = f * (1f - 0.025f * Mathf.Exp(-t * 45f));
                        // Stacked brass air-horn reed harmonics (dual detuned trumpets!)
                        float s1 = Mathf.Sin(2f * Mathf.PI * scoop * t) * 0.48f
                                 + Mathf.Sin(2f * Mathf.PI * scoop * 2.0f * t) * 0.28f
                                 + Mathf.Sin(2f * Mathf.PI * scoop * 3.0f * t) * 0.15f
                                 + Mathf.Sin(2f * Mathf.PI * scoop * 4.0f * t) * 0.08f;
                        float s2 = Mathf.Sin(2f * Mathf.PI * (scoop * 1.006f) * t) * 0.36f
                                 + Mathf.Sin(2f * Mathf.PI * (scoop * 0.5f) * t) * 0.22f; // sub-octave bus bass horn!
                        float raw = (s1 + s2) * 0.42f;
                        // Warm brass soft-clipping
                        data[cursor + i] += Mathf.Clamp((float)System.Math.Tanh(raw * 1.35f) * env * 0.85f, -0.95f, 0.95f);
                    }
                }
                cursor += len + gap;
            }
            ApplyFade(data, sr, 0.008f);
            return CreateClip("TeloletBasuri", data, sr);
        }

        private static void ApplyFade(float[] samples, int sampleRate, float fadeSeconds = 0.005f)
        {
            int fadeCount = Mathf.Min(samples.Length / 2, Mathf.Max(1, Mathf.RoundToInt(sampleRate * fadeSeconds)));
            for (int i = 0; i < fadeCount; i++)
            {
                float w = (float)i / fadeCount;
                samples[i] *= w;
                samples[samples.Length - 1 - i] *= w;
            }
        }

        private static AudioClip CreateClip(string name, float[] data, int sr)
        {
            var clip = AudioClip.Create(name, data.Length, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeAmbientBed(int sr, float duration)
        {
            // Pure gentle Kenyan breeze with ZERO harsh hum/drone!
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(104729);
            float brown = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp((brown + 0.015f * white) * 0.995f, -1f, 1f);
                float swell = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * t / duration);
                data[i] = Mathf.Clamp(brown * swell * 0.35f, -0.5f, 0.5f);
            }
            ApplyFade(data, sr, 0.12f);
            return CreateClip("KenyaStreetAmbient", data, sr);
        }

        private static AudioClip SynthesizeTurboDieselEngine(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(4201);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float baseFreq = 38f; // Deep Scania/Isuzu 6-cylinder diesel firing rumble
                float rumble = 0.52f * Mathf.Sin(2f * Mathf.PI * baseFreq * t)
                             + 0.30f * Mathf.Sin(2f * Mathf.PI * baseFreq * 2f * t)
                             + 0.16f * Mathf.Sin(2f * Mathf.PI * baseFreq * 3f * t)
                             + 0.10f * Mathf.Sin(2f * Mathf.PI * baseFreq * 4.5f * t);
                // Subtle turbocharger whistle overtone
                float turbo = 0.045f * Mathf.Sin(2f * Mathf.PI * 1180f * t);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.86f + white * 0.14f;
                float pistonPulse = 0.82f + 0.18f * Mathf.Sin(2f * Mathf.PI * 14f * t);
                data[i] = Mathf.Clamp((rumble * 0.66f + lp * 0.30f + turbo) * pistonPulse * 0.48f, -0.92f, 0.92f);
            }
            ApplyFade(data, sr, 0.015f);
            return CreateClip("TurboDieselEngineLoop", data, sr);
        }

        private static AudioClip SynthesizePoliceSiren(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                // Kenyan Police Patrol wail + rapid yelp sweep (640 Hz <-> 1420 Hz)
                float wail = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t / (duration * 0.5f));
                float freq = Mathf.Lerp(640f, 1420f, wail);
                phase += 2f * Mathf.PI * freq / sr;
                float tone = 0.72f * Mathf.Sin(phase) + 0.22f * Mathf.Sin(phase * 2f) + 0.08f * Mathf.Sin(phase * 3f);
                data[i] = Mathf.Clamp(tone * 0.55f, -0.9f, 0.9f);
            }
            ApplyFade(data, sr, 0.015f);
            return CreateClip("KenyaPoliceSiren", data, sr);
        }

        private static AudioClip SynthesizeAirBrake(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(25401);
            float prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // High-pass filtered pneumatic hiss
                float hp = white - prev * 0.72f;
                prev = white;
                float env = Mathf.Sin(Mathf.Min(1f, u * 14f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 1.5f);
                data[i] = Mathf.Clamp(hp * env * 0.68f, -0.95f, 0.95f);
            }
            ApplyFade(data, sr, 0.006f);
            return CreateClip("PneumaticAirBrake", data, sr);
        }

        private static AudioClip SynthesizeIndicatorTick(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float t = (float)i / sr;
                float env = Mathf.Pow(1f - u, 2.8f);
                data[i] = Mathf.Sin(2f * Mathf.PI * 1450f * t) * env * 0.65f;
            }
            ApplyFade(data, sr, 0.002f);
            return CreateClip("IndicatorRelayTick", data, sr);
        }

        private static AudioClip SynthesizePickupBlip(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float freq = Mathf.Lerp(880f, 1320f, u);
                phase += 2f * Mathf.PI * freq / sr;
                float env = Mathf.Pow(1f - u, 1.4f);
                data[i] = Mathf.Sin(phase) * env * 0.65f;
            }
            ApplyFade(data, sr, 0.005f);
            return CreateClip("PickupBlip", data, sr);
        }

        private static AudioClip SynthesizeMilestoneSting(int sr)
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
            float step = 0.115f;
            float noteDur = 0.22f;
            float totalDur = step * (notes.Length - 1) + noteDur + 0.05f;
            int n = Mathf.RoundToInt(sr * totalDur);
            var data = new float[n];

            for (int k = 0; k < notes.Length; k++)
            {
                int startIdx = Mathf.RoundToInt(k * step * sr);
                int len = Mathf.RoundToInt(noteDur * sr);
                float freq = notes[k];
                for (int j = 0; j < len && startIdx + j < n; j++)
                {
                    float u = (float)j / len;
                    float t = (float)j / sr;
                    float env = Mathf.Sin(Mathf.Min(1f, u * 10f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 1.6f);
                    float wave = 0.75f * Mathf.Sin(2f * Mathf.PI * freq * t)
                               + 0.25f * Mathf.Sin(2f * Mathf.PI * freq * 2f * t);
                    data[startIdx + j] = Mathf.Clamp(data[startIdx + j] + wave * env * 0.45f, -0.9f, 0.9f);
                }
            }
            ApplyFade(data, sr, 0.006f);
            return CreateClip("MilestoneSting", data, sr);
        }

        private static AudioClip SynthesizeUiClick(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(773);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.55f + white * 0.45f;
                float env = Mathf.Pow(1f - u, 2.2f);
                data[i] = lp * env * 0.7f;
            }
            ApplyFade(data, sr, 0.003f);
            return CreateClip("UiClick", data, sr);
        }

        private static AudioClip SynthesizeCoachHorn(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float f1 = 349.23f;
                float f2 = 440.00f;
                float s1 = Mathf.Sin(2f * Mathf.PI * f1 * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * f1 * t);
                float s2 = Mathf.Sin(2f * Mathf.PI * f2 * t) + 0.30f * Mathf.Sin(4f * Mathf.PI * f2 * t);
                float env = Mathf.Sin(Mathf.Min(1f, u * 12f) * Mathf.PI * 0.5f) * Mathf.Clamp01((1f - u) * 7f);
                data[i] = Mathf.Clamp((s1 + s2) * 0.28f * env, -0.9f, 0.9f);
            }
            ApplyFade(data, sr, 0.008f);
            return CreateClip("EnaCoachHorn", data, sr);
        }

        private static AudioClip SynthesizeTruckHorn(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float f1 = 146.83f;
                float f2 = 220.00f;
                float s = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f1 * t)) * 0.32f
                        + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.45f;
                float env = Mathf.Sin(Mathf.Min(1f, u * 10f) * Mathf.PI * 0.5f) * Mathf.Clamp01((1f - u) * 6f);
                data[i] = Mathf.Clamp(s * 0.55f * env, -0.9f, 0.9f);
            }
            ApplyFade(data, sr, 0.008f);
            return CreateClip("IsuzuTruckHorn", data, sr);
        }

        private static AudioClip SynthesizeBump(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(9012);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float freq = Mathf.Lerp(145f, 48f, u);
                phase += 2f * Mathf.PI * freq / sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.25f * (1f - u);
                float env = Mathf.Pow(1f - u, 1.8f);
                data[i] = Mathf.Clamp((Mathf.Sin(phase) * 0.8f + noise) * env, -0.95f, 0.95f);
            }
            ApplyFade(data, sr, 0.005f);
            return CreateClip("TrafficBump", data, sr);
        }

        private static AudioClip SynthesizeIsuzuCargoDiesel(int sr, float duration)
        {
            // Authentic Kenyan Isuzu FRR / TX 4HK1/6HH1 diesel lorry clatter + deep exhaust thrum
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(5109);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float f = 45f;
                float exhaust = 0.44f * Mathf.Sin(2f * Mathf.PI * f * t)
                              + 0.34f * Mathf.Sin(2f * Mathf.PI * f * 2f * t)
                              + 0.20f * Mathf.Sin(2f * Mathf.PI * f * 3f * t)
                              + 0.14f * Mathf.Sin(2f * Mathf.PI * f * 5f * t);
                // Distinct mechanical diesel injector rattle pulse at 19 Hz
                float knockPulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 19f * t), 3f);
                float clatter = knockPulse * (0.24f * Mathf.Sin(2f * Mathf.PI * 620f * t) + 0.14f * Mathf.Sin(2f * Mathf.PI * 1140f * t));
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.78f + white * 0.22f;
                data[i] = Mathf.Clamp((exhaust * 0.62f + clatter + lp * 0.28f) * 0.52f, -0.92f, 0.92f);
            }
            ApplyFade(data, sr, 0.015f);
            return CreateClip("IsuzuCargoDieselLoop", data, sr);
        }

        private static AudioClip SynthesizeLandCruiserV8Diesel(int sr, float duration)
        {
            // Authentic Toyota Land Cruiser 79 4.5L V8 Turbo-Diesel growl (1VD-FTV)
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(7938);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float f1 = 52f;
                float f2 = 78f; // V8 90-degree firing interval fifth harmonic growl!
                float v8 = 0.48f * Mathf.Sin(2f * Mathf.PI * f1 * t)
                         + 0.38f * Mathf.Sin(2f * Mathf.PI * f2 * t)
                         + 0.22f * Mathf.Sin(2f * Mathf.PI * f1 * 3f * t)
                         + 0.12f * Mathf.Sin(2f * Mathf.PI * 208f * t);
                float burble = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 11.5f * t);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.82f + white * 0.18f;
                data[i] = Mathf.Clamp((v8 * 0.72f + lp * 0.22f) * burble * 0.50f, -0.92f, 0.92f);
            }
            ApplyFade(data, sr, 0.015f);
            return CreateClip("LandCruiserV8DieselLoop", data, sr);
        }

        private static AudioClip SynthesizeToyotaDualDiscHorn(int sr, float duration)
        {
            // Crisp authentic Toyota Land Cruiser dual-disc electric horn (400 Hz + 500 Hz major third)
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float a = Mathf.Sin(2f * Mathf.PI * 400f * t) + 0.42f * Mathf.Sin(2f * Mathf.PI * 800f * t) + 0.20f * Mathf.Sin(2f * Mathf.PI * 1200f * t);
                float b = Mathf.Sin(2f * Mathf.PI * 500f * t) + 0.38f * Mathf.Sin(2f * Mathf.PI * 1000f * t) + 0.18f * Mathf.Sin(2f * Mathf.PI * 1500f * t);
                float env = Mathf.Sin(Mathf.Min(1f, u * 18f) * Mathf.PI * 0.5f) * Mathf.Clamp01((1f - u) * 10f);
                data[i] = Mathf.Clamp((a + b) * 0.26f * env, -0.9f, 0.9f);
            }
            ApplyFade(data, sr, 0.006f);
            return CreateClip("ToyotaPoliceHorn", data, sr);
        }

        private static AudioClip SynthesizePneumaticDoor(int sr, float duration, bool opening)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(opening ? 3301 : 3302);
            float prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float t = (float)i / sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hiss = (white - prev * 0.65f) * Mathf.Sin(Mathf.Min(1f, u * 10f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 1.3f);
                prev = white;
                // Mechanical air-valve latch clunk at start (open) or end (close)
                float clunkU = opening ? u : (1f - u);
                float clunk = clunkU < 0.14f ? Mathf.Sin(2f * Mathf.PI * 165f * t) * (1f - clunkU / 0.14f) * 0.55f : 0f;
                data[i] = Mathf.Clamp(hiss * 0.55f + clunk, -0.92f, 0.92f);
            }
            ApplyFade(data, sr, 0.006f);
            return CreateClip(opening ? "BusDoorOpenPneumatic" : "BusDoorClosePneumatic", data, sr);
        }

        private static AudioClip SynthesizeWiperSwish(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(8842);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.72f + white * 0.28f;
                float env = Mathf.Sin(u * Mathf.PI);
                data[i] = Mathf.Clamp(lp * env * 0.45f, -0.8f, 0.8f);
            }
            ApplyFade(data, sr, 0.008f);
            return CreateClip("WiperSwish", data, sr);
        }

        private static AudioClip SynthesizeRainLoop(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(25409);
            float lp1 = 0f;
            float lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = lp1 * 0.62f + white * 0.38f;   // mid-high raindrop patter
                lp2 = lp2 * 0.94f + white * 0.06f;   // roof drum warmth
                // Occasional crisp raindrop tap on windshield
                float tap = rng.NextDouble() > 0.996 ? (float)(rng.NextDouble() * 0.42) : 0f;
                data[i] = Mathf.Clamp((lp1 * 0.44f + lp2 * 0.46f + tap) * 0.78f, -0.9f, 0.9f);
            }
            ApplyFade(data, sr, 0.08f);
            return CreateClip("KenyanHighlandRainLoop", data, sr);
        }

        private static AudioClip SynthesizeRoadTireHum(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(31001);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = lp1 * 0.91f + white * 0.09f; // deep tire carcass rumble (~90-180 Hz)
                lp2 = lp2 * 0.76f + white * 0.24f; // subtle asphalt tread grain
                float tread = Mathf.Sin(2f * Mathf.PI * 112f * t) * 0.12f + Mathf.Sin(2f * Mathf.PI * 168f * t) * 0.06f;
                data[i] = Mathf.Clamp((lp1 * 0.72f + (lp2 - lp1) * 0.28f + tread) * 0.85f, -0.85f, 0.85f);
            }
            ApplyFade(data, sr, 0.06f);
            return CreateClip("CoachRoadTireHum", data, sr);
        }

        private static AudioClip SynthesizeWetTarmacSpray(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(31002);
            float prev = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = white - prev * 0.72f;
                prev = white;
                lp = lp * 0.48f + hp * 0.52f;
                data[i] = Mathf.Clamp(lp * 0.62f, -0.82f, 0.82f);
            }
            ApplyFade(data, sr, 0.06f);
            return CreateClip("WetTarmacSpray", data, sr);
        }

        private static AudioClip SynthesizeMurramGravel(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(31003);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.82f + white * 0.18f;
                float pebble = rng.NextDouble() > 0.986 ? (float)(rng.NextDouble() * 2.0 - 1.0) * 0.65f : 0f;
                data[i] = Mathf.Clamp((lp * 0.55f + pebble) * 0.85f, -0.88f, 0.88f);
            }
            ApplyFade(data, sr, 0.05f);
            return CreateClip("MurramGravelCrunch", data, sr);
        }

        private static AudioClip SynthesizeAeroWindRush(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(31004);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = lp1 * 0.88f + white * 0.12f;
                lp2 = lp2 * 0.96f + lp1 * 0.04f;
                float gust = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * 0.65f * t);
                data[i] = Mathf.Clamp((lp1 - lp2 * 0.5f) * gust * 0.78f, -0.80f, 0.80f);
            }
            ApplyFade(data, sr, 0.08f);
            return CreateClip("AeroWindRush", data, sr);
        }

        private static AudioClip SynthesizeLowAirBuzzer(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float t = (float)i / sr;
                bool beepOn = u < 0.42f;
                float env = beepOn ? Mathf.Sin(Mathf.Clamp01(u / 0.42f) * Mathf.PI) : 0f;
                float tone = Mathf.Sin(2f * Mathf.PI * 840f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 1680f * t) * 0.22f;
                data[i] = tone * env * 0.55f;
            }
            ApplyFade(data, sr, 0.008f);
            return CreateClip("LowAirWarningBuzzer", data, sr);
        }

        private static AudioClip SynthesizeGearShiftClunk(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(31005);
            float prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float t = (float)i / sr;
                float mech = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(190f, 95f, u) * t) * Mathf.Exp(-u * 16f) * 0.68f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float pssht = (white - prev * 0.65f) * Mathf.Exp(-Mathf.Abs(u - 0.35f) * 14f) * 0.34f;
                prev = white;
                data[i] = Mathf.Clamp(mech + pssht, -0.88f, 0.88f);
            }
            ApplyFade(data, sr, 0.004f);
            return CreateClip("PneumaticGearShiftClunk", data, sr);
        }

        private static AudioClip SynthesizeGovernorPurge(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(31006);
            float prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float sharpHiss = (white - prev * 0.78f);
                prev = white;
                float burst = Mathf.Sin(Mathf.Min(1f, u * 18f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 6.5f);
                data[i] = Mathf.Clamp(sharpHiss * burst * 0.85f, -0.90f, 0.90f);
            }
            ApplyFade(data, sr, 0.005f);
            return CreateClip("AirGovernorPurge", data, sr);
        }

        private static AudioClip SynthesizeSuspensionThump(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float t = (float)i / sr;
                float freq = Mathf.Lerp(82f, 38f, u);
                float env = Mathf.Sin(Mathf.Min(1f, u * 14f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 9.5f);
                data[i] = Mathf.Clamp(Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.88f, -0.92f, 0.92f);
            }
            ApplyFade(data, sr, 0.004f);
            return CreateClip("SuspensionBumpThump", data, sr);
        }

        private static AudioClip SynthesizeTrafficPassWhoosh(int sr, float duration)
        {
            int n = Mathf.RoundToInt(sr * duration);
            var data = new float[n];
            var rng = new System.Random(31007);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float t = (float)i / sr;
                // Smooth symmetric Doppler bell curve peaking sharply at u = 0.46
                float env = Mathf.Exp(-Mathf.Pow((u - 0.46f) / 0.21f, 2f));
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cutoffCoeff = Mathf.Lerp(0.94f, 0.62f, env);
                lp = lp * cutoffCoeff + white * (1f - cutoffCoeff);
                // Falling Doppler pitch body tone
                float dopplerFreq = Mathf.Lerp(155f, 78f, u);
                float body = Mathf.Sin(2f * Mathf.PI * dopplerFreq * t) * 0.24f;
                data[i] = Mathf.Clamp((lp * 0.85f + body) * env * 0.92f, -0.90f, 0.90f);
            }
            ApplyFade(data, sr, 0.015f);
            return CreateClip("TrafficPassDopplerWhoosh", data, sr);
        }
    }
}
