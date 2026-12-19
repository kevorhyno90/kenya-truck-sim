using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim
{
    /// <summary>
    /// Continuous 24-Hour Authentic Kenyan Time-of-Day Engine:
    /// - Automatically progresses clock in real time while driving (e.g., Mombasa-bound buses depart at 16:30 / 4:30 PM
    ///   so golden evening sunset turns into authentic Kenyan night highway driving and morning dawn arrives at the Coast!).
    /// - Smoothly drives directional sun arc, skybox exposure/textures, atmospheric horizon haze, street lamps,
    ///   and bus station / highway hotel lighting. Press [T] anytime to jump +3 hours!
    /// </summary>
    public class KenyaTimeOfDay : MonoBehaviour
    {
        public enum TimePreset { Day, Sunset, Night }

        public static KenyaTimeOfDay Instance { get; private set; }

        [Header("Scene Lighting References")]
        public Light sunLight;
        public Material skyboxMaterial;
        public Texture2D daySkyPanoramic;
        public Texture2D sunsetSkyPanoramic;
        public Texture2D nightSkyPanoramic;
        public Light[] streetPointLights;
        public Renderer[] lampGlowRenderers;

        [Header("Automatic Kenyan 24-Hour Clock")]
        [Tooltip("Game hours elapsed per real-time minute (~0.28h/min -> generous sunlit Kenyan daylight before golden sunset & starry night!)")]
        public float gameHoursPerRealMinute = 0.28f;
        public bool autoAdvanceClock = true;

        /// <summary>Current 24-hour Kenyan time (0.0 .. 24.0). Default 10.5 = 10:30 AM crisp bright Kenyan morning sun!</summary>
        public float CurrentHour { get; private set; } = 10.5f;

        public TimePreset CurrentPreset
        {
            get
            {
                if (CurrentHour >= 19.2f || CurrentHour < 5.4f) return TimePreset.Night;
                if ((CurrentHour >= 16.8f && CurrentHour < 19.2f) || (CurrentHour >= 5.4f && CurrentHour < 7.2f)) return TimePreset.Sunset;
                return TimePreset.Day;
            }
        }

        public string FormattedClock24
        {
            get
            {
                int h = Mathf.FloorToInt(CurrentHour) % 24;
                int m = Mathf.FloorToInt((CurrentHour - Mathf.Floor(CurrentHour)) * 60f) % 60;
                return $"{h:00}:{m:00}";
            }
        }

        public string PhaseName
        {
            get
            {
                if (CurrentHour >= 5.5f && CurrentHour < 7.2f) return "DAWN";
                if (CurrentHour >= 7.2f && CurrentHour < 12.0f) return "MORNING";
                if (CurrentHour >= 12.0f && CurrentHour < 16.5f) return "AFTERNOON";
                if (CurrentHour >= 16.5f && CurrentHour < 18.8f) return "EVENING SUNSET";
                return "NIGHT HIGHWAY";
            }
        }

        private MaterialPropertyBlock lampMpb;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private Texture2D lastSkyTex;
        private float lastLampUpdateHour = -99f;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            lampMpb = new MaterialPropertyBlock();
        }

        private void Start()
        {
            SetClockHour(10.5f, silent: true); // Default 10:30 AM crisp bright Kenyan highland daylight!
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            var loop = StreetGameLoop.Instance;
            bool running = (loop != null && loop.State == StreetGameLoop.RunState.Running)
                        || RealWorld.KenyaRealWorldDriveController.IsDrivingActive;

            if (running)
            {
                if (autoAdvanceClock)
                {
                    CurrentHour = Mathf.Repeat(CurrentHour + (gameHoursPerRealMinute / 60f) * Time.deltaTime, 24f);
                }

                bool pressed = false;
#if ENABLE_INPUT_SYSTEM
                pressed = Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame;
#else
                pressed = Input.GetKeyDown(KeyCode.T);
#endif
                if (pressed && !EnaCoachKenyaMapBridge.IsActiveMapBridge)
                {
                    CyclePreset();
                }

                ApplyContinuousLighting();
            }
        }

        public void SetClockHour(float hour24, bool silent = true)
        {
            CurrentHour = Mathf.Repeat(hour24, 24f);
            ApplyContinuousLighting(forceLamps: true);
            if (!silent)
            {
                string msg = $"KENYA CLOCK: {FormattedClock24}  ({PhaseName})";
                if (StreetGameLoop.Instance?.hud != null)
                    StreetGameLoop.Instance.hud.ShowToast(msg);
                else
                    RealWorld.KenyaRealWorldDriveController.ShowGlobalToast(msg);
            }
        }

        public void CyclePreset()
        {
            // Advance clock cleanly by +3 hours (Afternoon -> Sunset -> Night -> Dawn -> Morning!)
            SetClockHour(CurrentHour + 3.0f, silent: false);
            KenyaStreetAudio.Instance?.PlayUiClick();
        }

        public void ApplyPreset(TimePreset preset)
        {
            float targetH = preset switch
            {
                TimePreset.Day => 11.0f,
                TimePreset.Sunset => 17.6f,
                _ => 21.5f
            };
            SetClockHour(targetH, silent: true);
        }

        private void ApplyContinuousLighting(bool forceLamps = false)
        {
            if (sunLight == null) sunLight = RenderSettings.sun;

            // Compute smooth 0..1 daylight factor and sunset/dawn golden factor across 24h Kenya equatorial arc (Sunrise 6:15, Sunset 18:30!)
            float h = CurrentHour;
            // Equatorial sun angle: 0° at 6:00, 90° zenith at 12:00, 180° at 18:00
            float sunPhase = (h - 6.0f) / 12.0f; // 0..1 daytime
            float sunElevDeg = Mathf.Sin(Mathf.Clamp01(sunPhase) * Mathf.PI) * 68f;
            float dayFactor = SmoothPulse(5.6f, 7.4f, 17.2f, 18.9f, h);
            float duskGlow = Mathf.Clamp01(
                Mathf.Exp(-Mathf.Pow((h - 18.0f) / 1.05f, 2f)) +
                Mathf.Exp(-Mathf.Pow((h - 6.2f) / 0.95f, 2f)));
            float nightFactor = 1f - Mathf.Clamp01(dayFactor + duskGlow * 0.55f);
            // Drive global Nairobi architectural window & streetlamp glow cleanly across dusk and night!
            Shader.SetGlobalFloat("_NairobiNightGlow", Mathf.Clamp01(nightFactor + duskGlow * 0.45f));

            // Allow weather rain darkening to blend smoothly on top
            float rainDim = KenyaWeatherSystem.Instance != null ? KenyaWeatherSystem.Instance.RainIntensity : 0f;
            float lightningBoost = KenyaWeatherSystem.Instance != null ? KenyaWeatherSystem.Instance.LightningFlash01 : 0f;

            if (sunLight != null)
            {
                Color sunColDay = Palette.SunKey;
                Color sunColDusk = Palette.Hex("#FF964C");
                Color sunColNight = Palette.Hex("#789CE0");

                Color c = Color.Lerp(sunColNight, sunColDay, dayFactor);
                c = Color.Lerp(c, sunColDusk, duskGlow * 0.85f);
                c = Color.Lerp(c, Color.white, lightningBoost * 0.85f);
                sunLight.color = c;

                float baseInt = Mathf.Lerp(0.28f, 2.05f, dayFactor) + duskGlow * 0.42f;
                baseInt *= Mathf.Lerp(1.0f, 0.64f, rainDim);
                sunLight.intensity = baseInt + lightningBoost * 2.1f;

                float pitch = (nightFactor > 0.7f) ? 46f : Mathf.Max(22f, sunElevDeg * 0.78f);
                float yaw = Mathf.Lerp(-78f, 78f, Mathf.Clamp01(sunPhase));
                sunLight.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            }

            // Sculptural sunlight-to-shadow ratio with clean playable twilight & night visibility
            Color ambSky = Color.Lerp(Palette.Hex("#16233C"), Palette.AmbientSky * 0.88f, dayFactor);
            ambSky = Color.Lerp(ambSky, Palette.Hex("#786088"), duskGlow * 0.62f);
            Color ambEq = Color.Lerp(Palette.Hex("#1A263C"), Palette.AmbientEquator * 0.90f, dayFactor);
            ambEq = Color.Lerp(ambEq, Palette.Hex("#DE8C5C"), duskGlow * 0.72f);
            Color ambGnd = Color.Lerp(Palette.Hex("#0E1422"), Palette.AmbientGround * 0.80f, dayFactor);
            RenderSettings.ambientSkyColor = Color.Lerp(ambSky, Color.white * 0.72f, lightningBoost * 0.5f);
            RenderSettings.ambientEquatorColor = ambEq;
            RenderSettings.ambientGroundColor = ambGnd;

            Color fogCol = Color.Lerp(Palette.Hex("#070B14"), new Color(0.72f, 0.82f, 0.93f, 1f), dayFactor);
            fogCol = Color.Lerp(fogCol, Palette.Hex("#C98966"), duskGlow * 0.72f);
            fogCol = Color.Lerp(fogCol, new Color(0.42f, 0.48f, 0.56f, 1f), rainDim * 0.65f);
            RenderSettings.fogColor = fogCol;

            // Choose best panoramic skybox texture & exposure for current clock phase
            Texture2D targetSky = (nightFactor > 0.55f && nightSkyPanoramic != null) ? nightSkyPanoramic
                                : (duskGlow > 0.40f && sunsetSkyPanoramic != null) ? sunsetSkyPanoramic
                                : daySkyPanoramic;
            float skyExp = Mathf.Lerp(0.20f, 0.84f, dayFactor) * Mathf.Lerp(1.0f, 0.58f, rainDim) + lightningBoost * 0.65f;
            if (skyboxMaterial != null && targetSky != null)
            {
                if (targetSky != lastSkyTex && skyboxMaterial.HasProperty("_MainTex"))
                {
                    skyboxMaterial.SetTexture("_MainTex", targetSky);
                    lastSkyTex = targetSky;
                }
                if (skyboxMaterial.HasProperty("_Exposure"))
                {
                    skyboxMaterial.SetFloat("_Exposure", skyExp);
                }
            }

            // Update street lamps & glowing canopies when crossing dusk/dawn or every ~0.12 game-hours
            if (forceLamps || Mathf.Abs(h - lastLampUpdateHour) > 0.12f)
            {
                lastLampUpdateHour = h;
                bool lampsOn = nightFactor > 0.25f || duskGlow > 0.45f;
                float lampIntensity = lampsOn ? Mathf.Lerp(26f, 64f, nightFactor) : 0f;
                Color lampEmission = lampsOn
                    ? Palette.LampGlow * Mathf.Lerp(2.2f, 4.6f, nightFactor)
                    : Palette.LampGlow * 0.35f;

                if (streetPointLights != null)
                {
                    for (int i = 0; i < streetPointLights.Length; i++)
                    {
                        if (streetPointLights[i] == null) continue;
                        streetPointLights[i].enabled = lampsOn;
                        streetPointLights[i].intensity = lampIntensity;
                    }
                }

                if (lampGlowRenderers != null && lampMpb != null)
                {
                    for (int i = 0; i < lampGlowRenderers.Length; i++)
                    {
                        var r = lampGlowRenderers[i];
                        if (r == null) continue;
                        r.GetPropertyBlock(lampMpb);
                        lampMpb.SetColor(EmissionColorId, lampEmission);
                        r.SetPropertyBlock(lampMpb);
                    }
                }
            }
        }

        private static float SmoothPulse(float riseStart, float riseEnd, float fallStart, float fallEnd, float x)
        {
            float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(riseStart, riseEnd, x));
            float down = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fallStart, fallEnd, x));
            return up * down;
        }
    }
}
