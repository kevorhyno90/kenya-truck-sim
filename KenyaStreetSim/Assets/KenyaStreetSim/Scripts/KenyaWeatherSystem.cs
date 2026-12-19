using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim
{
    /// <summary>
    /// Photorealistic Kenyan Highland Weather System:
    /// - Soft feathered volumetric painted cloud layers (NO blocky spheres!) + dynamic overcast skybox darkening
    /// - Genuine soft translucent slender raindrop streaks (proper URP transparency + feathered teardrop texture)
    /// - Subtle wet tarmac ground splash mist & glossy wet road sheen during rain showers
    /// - Periodic automatic Kenyan highland rain showers + instant manual toggle ([R] key)
    /// </summary>
    public class KenyaWeatherSystem : MonoBehaviour
    {
        public static KenyaWeatherSystem Instance { get; private set; }

        [Header("References")]
        public Material highwayTarmacMaterial;
        public Light sunLight;

        public enum WeatherPhase
        {
            ClearSunny = 0,
            GatheringClouds = 1,
            LightShower = 2,
            DryingOut = 3
        }

        public WeatherPhase CurrentPhase { get; private set; } = WeatherPhase.ClearSunny;
        public bool IsRaining => CurrentPhase == WeatherPhase.LightShower;
        public float RainIntensity { get; private set; } // 0 = dry, 0.3..0.85 = realistic Nairobi shower
        public float CloudCover01 { get; private set; }  // 0 = clear sunny sky, 1 = heavy dark rain clouds
        public float TarmacWetness { get; private set; } // 0 = dry, 0.85 = wet sheen that gradually evaporates after rain
        public float LightningFlash01 { get; private set; } // Volumetric storm flash consumed smoothly by KenyaTimeOfDay!

        public string PhaseLabel => CurrentPhase switch
        {
            WeatherPhase.GatheringClouds => "CLOUDS",
            WeatherPhase.LightShower => "RAIN",
            WeatherPhase.DryingOut => "DRYING",
            _ => "CLEAR"
        };

        private float nextLightningTimer = 18f;
        private float pendingThunderDelay = -1f;

        private ParticleSystem rainParticles;
        private ParticleSystem groundSplashParticles;
        private Transform rainAnchor;
        private Transform splashAnchor;
        private Transform cloudLayerRoot;
        private Material cloudMat;
        private Material rainMat;
        private Material splashMat;
        private Texture2D softCloudTex;
        private Texture2D rainStreakTex;
        private Texture2D splashRingTex;
        private readonly List<Transform> cloudLayers = new List<Transform>();
        private float phaseTimer;
        private float phaseDurationSec = 520f; // Real Nairobi sunshine lasts 7-11 minutes before clouds gather!
        private Color dryTarmacColor = new Color(0.533f, 0.549f, 0.580f, 1f);
        private float dryTarmacSmooth = 0.24f;
        private Color clearFogColor = new Color(0.76f, 0.84f, 0.92f, 1f);
        private bool probeRefreshedForRain;

        // Cockpit Windshield Raindrops & Twin-Pantograph Wiper-Clear Sweep System
        private struct WindshieldDrop
        {
            public float x01;
            public float y01;
            public float sizePx;
            public float speedY;
            public float alpha;
            public float streakLen;
            public bool wiped;
        }
        private WindshieldDrop[] windshieldDrops;
        private Texture2D dropDotTex;
        private float wiperClearFlash01;
        private float prevWiperSin;
        private float wiperSweepNorm01; // 0 = parked low along cowl, 1 = swept across glass!

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            if (highwayTarmacMaterial != null)
            {
                if (highwayTarmacMaterial.HasProperty("_BaseColor")) dryTarmacColor = highwayTarmacMaterial.GetColor("_BaseColor");
                if (highwayTarmacMaterial.HasProperty("_Smoothness")) dryTarmacSmooth = highwayTarmacMaterial.GetFloat("_Smoothness");
            }
            clearFogColor = RenderSettings.fogColor;

            softCloudTex = GenerateSoftPaintedCloudTexture(256);
            rainStreakTex = GenerateFeatheredRainStreakTexture(32, 128);
            splashRingTex = GenerateSoftSplashTexture(64);

            CreateVolumetricCloudDeck();
            CreateRealRainParticles();
            CreateGroundSplashParticles();
            InitWindshieldDrops();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (highwayTarmacMaterial != null)
            {
                if (highwayTarmacMaterial.HasProperty("_BaseColor")) highwayTarmacMaterial.SetColor("_BaseColor", dryTarmacColor);
                if (highwayTarmacMaterial.HasProperty("_Smoothness")) highwayTarmacMaterial.SetFloat("_Smoothness", dryTarmacSmooth);
            }
            if (cloudMat != null) Destroy(cloudMat);
            if (rainMat != null) Destroy(rainMat);
            if (splashMat != null) Destroy(splashMat);
            if (softCloudTex != null) Destroy(softCloudTex);
            if (rainStreakTex != null) Destroy(rainStreakTex);
            if (splashRingTex != null) Destroy(splashRingTex);
            if (dropDotTex != null) Destroy(dropDotTex);
        }

        public void SetRaining(bool raining, bool showToast = true)
        {
            SetWeatherPhase(raining ? WeatherPhase.LightShower : WeatherPhase.DryingOut, showToast);
        }

        public void CycleWeatherPhase(bool showToast = true)
        {
            WeatherPhase next = CurrentPhase switch
            {
                WeatherPhase.ClearSunny => WeatherPhase.GatheringClouds,
                WeatherPhase.GatheringClouds => WeatherPhase.LightShower,
                WeatherPhase.LightShower => WeatherPhase.DryingOut,
                _ => WeatherPhase.ClearSunny
            };
            SetWeatherPhase(next, showToast);
        }

        public void SetWeatherPhase(WeatherPhase phase, bool showToast = true)
        {
            CurrentPhase = phase;
            phaseTimer = 0f;
            phaseDurationSec = phase switch
            {
                WeatherPhase.ClearSunny => Random.Range(450f, 660f), // 7.5 - 11 real minutes of clear Nairobi sunshine!
                WeatherPhase.GatheringClouds => Random.Range(75f, 105f),  // ~1.5 min visible dark rain-cloud buildup!
                WeatherPhase.LightShower => Random.Range(65f, 95f),   // ~1.3 min gentle realistic Nairobi highland shower!
                WeatherPhase.DryingOut => Random.Range(95f, 130f),  // ~2.0 min post-rain sun & gradual tarmac drying!
                _ => 520f
            };

            if (showToast)
            {
                string msg = phase switch
                {
                    WeatherPhase.GatheringClouds => "WEATHER: NAIROBI RAIN CLOUDS GATHERING OVERHEAD [F8]",
                    WeatherPhase.LightShower => "WEATHER: LIGHT NAIROBI HIGHLAND SHOWER [F8]  •  TAP WIPER [K]",
                    WeatherPhase.DryingOut => "WEATHER: RAIN STOPPED  •  ROADS GRADUALLY DRYING IN SUNSHINE [F8]",
                    _ => "WEATHER: CLEAR SUNNY NAIROBI HIGHLAND SKIES [F8]"
                };
                if (EnaCoachKenyaMapBridge.IsActiveMapBridge)
                {
                    EnaCoachKenyaMapBridge.Instance?.rig?.ShowHudToast($"WEATHER: {PhaseLabel} [F10]", 2.2f);
                }
                else if (StreetGameLoop.Instance != null && StreetGameLoop.Instance.hud != null)
                    StreetGameLoop.Instance.hud.ShowToast(msg);
                else
                    RealWorld.KenyaRealWorldDriveController.ShowGlobalToast(msg);
            }
        }

        private static Material CreateTransparentUrpParticleMat(Texture2D mainTex, Color baseColor)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var m = new Material(sh);
            m.SetTexture("_BaseMap", mainTex);
            m.mainTexture = mainTex;
            m.SetColor("_BaseColor", baseColor);
            // Properly configure URP Particle Unlit Transparent Surface + Keywords so alpha feathers smoothly!
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.SetFloat("_ColorMode", 0f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.SetFloat("_Cull", 0f); // Double-sided so overhead clouds render cleanly from below!
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.DisableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return m;
        }

        private void CreateVolumetricCloudDeck()
        {
            cloudMat = CreateTransparentUrpParticleMat(softCloudTex, new Color(0.96f, 0.98f, 1.0f, 0.22f));

            cloudLayerRoot = new GameObject("KenyaPaintedCloudDeck").transform;
            cloudLayerRoot.SetParent(transform, false);

            // 32 wide, soft-feathered atmospheric cloud sheets drifting high overhead (ZERO blocky spheres!)
            var rng = new System.Random(2541);
            for (int i = 0; i < 32; i++)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = $"CloudSheet_{i}";
                Destroy(quad.GetComponent<Collider>());
                quad.transform.SetParent(cloudLayerRoot, false);

                float angle = (i / 32f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.45f;
                float dist = 70f + (float)rng.NextDouble() * 620f;
                float height = 145f + (float)rng.NextDouble() * 75f;
                quad.transform.localPosition = new Vector3(Mathf.Cos(angle) * dist, height, Mathf.Sin(angle) * dist);
                // Face downward toward the earth with gentle random sky rotation
                quad.transform.localRotation = Quaternion.Euler(90f, (float)rng.NextDouble() * 360f, 0f);
                float sx = 140f + (float)rng.NextDouble() * 180f;
                float sy = 110f + (float)rng.NextDouble() * 140f;
                quad.transform.localScale = new Vector3(sx, sy, 1f);

                var r = quad.GetComponent<Renderer>();
                r.sharedMaterial = cloudMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                cloudLayers.Add(quad.transform);
            }
        }

        private void CreateRealRainParticles()
        {
            var go = new GameObject("KenyaRealRainCurtain");
            go.transform.SetParent(transform, false);
            rainAnchor = go.transform;

            rainParticles = go.AddComponent<ParticleSystem>();
            var main = rainParticles.main;
            main.loop = true;
            main.startLifetime = 0.65f;
            main.startSpeed = 36f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.032f);
            main.maxParticles = 2600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.86f, 0.93f, 1.0f, 0.24f);

            var emission = rainParticles.emission;
            emission.rateOverTime = 0f;

            var shape = rainParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 1f, 42f);
            go.transform.localRotation = Quaternion.Euler(96f, 0f, 0f);

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 16f;
            rend.velocityScale = 0.025f;
            rainMat = CreateTransparentUrpParticleMat(rainStreakTex, new Color(0.88f, 0.94f, 1.0f, 0.26f));
            rend.sharedMaterial = rainMat;

            rainParticles.Play();
        }

        private void CreateGroundSplashParticles()
        {
            var go = new GameObject("KenyaRainGroundSplashes");
            go.transform.SetParent(transform, false);
            splashAnchor = go.transform;

            groundSplashParticles = go.AddComponent<ParticleSystem>();
            var main = groundSplashParticles.main;
            main.loop = true;
            main.startLifetime = 0.24f;
            main.startSpeed = 0.35f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            main.maxParticles = 450;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.85f, 0.92f, 1.0f, 0.18f);

            var emission = groundSplashParticles.emission;
            emission.rateOverTime = 0f;

            var shape = groundSplashParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 0.1f, 34f);

            var colOverLife = groundSplashParticles.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.0f, 0f), new GradientAlphaKey(0.65f, 0.25f), new GradientAlphaKey(0.0f, 1f) });
            colOverLife.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            splashMat = CreateTransparentUrpParticleMat(splashRingTex, new Color(0.86f, 0.93f, 1.0f, 0.22f));
            rend.sharedMaterial = splashMat;

            groundSplashParticles.Play();
        }

        private void Update()
        {
            var loop = StreetGameLoop.Instance;
            bool rwActive = RealWorld.KenyaRealWorldDriveController.IsDrivingActive;
            bool running = (loop != null && loop.State == StreetGameLoop.RunState.Running) || rwActive;

            if (running)
            {
                if (!EnaCoachKenyaMapBridge.IsActiveMapBridge && WasRainTogglePressed())
                {
                    CycleWeatherPhase(showToast: true);
                }

                // Realistic gradual Nairobi highland weather cycle (7-11 min sun -> gathering clouds -> light shower -> drying!)
                phaseTimer += Time.deltaTime;
                if (phaseTimer >= phaseDurationSec)
                {
                    CycleWeatherPhase(showToast: false);
                }
            }

            float phaseT = Mathf.Clamp01(phaseTimer / Mathf.Max(1f, phaseDurationSec));
            float targetCloud = CurrentPhase switch
            {
                WeatherPhase.ClearSunny => 0.08f,
                WeatherPhase.GatheringClouds => Mathf.Lerp(0.15f, 0.94f, Mathf.SmoothStep(0f, 1f, phaseT)),
                WeatherPhase.LightShower => 0.92f,
                WeatherPhase.DryingOut => Mathf.Lerp(0.78f, 0.10f, Mathf.SmoothStep(0f, 1f, phaseT)),
                _ => 0.08f
            };
            // Gentle bell-shaped shower: light drizzle onset -> mild shower -> gentle taper off!
            float targetRain = CurrentPhase == WeatherPhase.LightShower
                ? Mathf.Sin(phaseT * Mathf.PI) * 0.72f + 0.14f
                : 0f;

            CloudCover01 = Mathf.MoveTowards(CloudCover01, targetCloud, Time.deltaTime * 0.06f);
            RainIntensity = Mathf.MoveTowards(RainIntensity, targetRain, Time.deltaTime * 0.12f);

            // Wet tarmac builds during rain and evaporates slowly in the sun after rain stops!
            if (RainIntensity > 0.05f)
                TarmacWetness = Mathf.MoveTowards(TarmacWetness, Mathf.Clamp01(RainIntensity * 1.15f), Time.deltaTime * 0.045f);
            else
                TarmacWetness = Mathf.MoveTowards(TarmacWetness, 0f, Time.deltaTime * 0.0085f); // ~95-115 s realistic drying!

            Vector3 anchorCenter = Vector3.zero;
            float speedKmh = 0f;
            var bridge = EnaCoachKenyaMapBridge.Instance;
            if (bridge != null && bridge.bus != null)
            {
                anchorCenter = bridge.bus.transform.position;
                speedKmh = bridge.bus.CurrentSpeedKmh;
            }
            else
            {
                var activeVeh = loop != null ? loop.ActiveVehicle : RealWorld.KenyaRealWorldDriveController.ActiveVehicleStatic;
                if (activeVeh != null)
                {
                    anchorCenter = activeVeh.transform.position;
                    speedKmh = activeVeh.SpeedKmh;
                }
                else if (Camera.main != null)
                {
                    anchorCenter = Camera.main.transform.position;
                }
            }

            // Drift soft painted high-altitude cloud sheets & shift into real overcast storm clouds when raining!
            if (cloudLayerRoot != null)
            {
                cloudLayerRoot.position = new Vector3(anchorCenter.x, 0f, anchorCenter.z);
                for (int i = 0; i < cloudLayers.Count; i++)
                {
                    var c = cloudLayers[i];
                    Vector3 lp = c.localPosition;
                    lp.x += (4.5f + (i % 3) * 1.6f) * Time.deltaTime;
                    if (lp.x > 680f) lp.x -= 1360f;
                    c.localPosition = lp;
                }
                if (cloudMat != null)
                {
                    // Soft sunlit white cumulus -> visibly dark slate-grey Nairobi rain clouds BEFORE rain starts!
                    Color clearCloud = new Color(0.98f, 0.99f, 1.0f, 0.14f);
                    Color stormCloud = new Color(0.28f, 0.33f, 0.41f, 0.76f);
                    cloudMat.SetColor("_BaseColor", Color.Lerp(clearCloud, stormCloud, CloudCover01));
                }
            }

            Vector3 fwd = Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();

            // Slender translucent rain streaks with realistic speed wind-slant — strictly pushed AHEAD/OUTSIDE the coach cabin
            // when in Cockpit mode so raindrops NEVER fall through the roof or appear inside the bus!
            if (rainParticles != null && rainAnchor != null)
            {
                bool inCab = false;
                if (bridge != null && bridge.rig != null)
                    inCab = bridge.rig.cameraMode == 0 && !bridge.rig.IsBoardingCameraActive && !EnaDriverWalkController.IsOnFootStatic;
                else
                {
                    var activeCam = loop != null ? loop.streetCamera : RealWorld.KenyaRealWorldDriveController.ActiveCameraStatic;
                    inCab = activeCam != null && activeCam.CurrentMode == KenyaStreetCamera.CameraMode.CockpitRHD;
                }
                float fwdOffset = inCab ? 25f : 14f; // Starts strictly beyond the coach front windshield (nose ~+7m, halfZ=21m -> 25-21 = +4m clearance outside glass!)
                rainAnchor.position = anchorCenter + fwd * fwdOffset + Vector3.up * 21f;
                float windTilt = Mathf.Clamp(speedKmh * 0.28f, 0f, 24f);
                rainAnchor.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(96f + windTilt, 0f, 0f);

                var em = rainParticles.emission;
                em.rateOverTime = RainIntensity * (inCab ? 2250f : 1950f);
            }

            // Elevation-accurate wet tarmac raindrop splashes around the vehicle (works across Rift Valley highlands!)
            if (groundSplashParticles != null && splashAnchor != null)
            {
                float sx = anchorCenter.x + fwd.x * 11f;
                float sz = anchorCenter.z + fwd.z * 11f;
                float groundY = ((loop == null && RealWorld.KenyaRealWorldDriveController.HasActiveWorldController) || BusStageZone.AnyPlayerInsideStage)
                    ? anchorCenter.y
                    : KenyaNetworkData.GetElevationAt(sx, sz);
                splashAnchor.position = new Vector3(sx, groundY + 0.08f, sz);
                var em = groundSplashParticles.emission;
                em.rateOverTime = RainIntensity * 480f;
            }

            // Dynamic glossy wet highway tarmac sheen during rain & gradual post-rain drying!
            if (highwayTarmacMaterial != null)
            {
                if (highwayTarmacMaterial.HasProperty("_Smoothness"))
                {
                    highwayTarmacMaterial.SetFloat("_Smoothness", Mathf.Lerp(dryTarmacSmooth, 0.84f, TarmacWetness));
                }
                if (highwayTarmacMaterial.HasProperty("_BaseColor"))
                {
                    Color wetCol = dryTarmacColor * 0.48f;
                    wetCol.a = 1f;
                    highwayTarmacMaterial.SetColor("_BaseColor", Color.Lerp(dryTarmacColor, wetCol, TarmacWetness));
                }
            }
            bool nowWet = TarmacWetness > 0.35f;
            if (nowWet != probeRefreshedForRain)
            {
                probeRefreshedForRain = nowWet;
                KenyaUltraGraphicsController.Instance?.RefreshSkyReflectionProbe();
            }

            // Subtle distant Nairobi highland rumble only at peak shower (no constant lightning flashes!)
            if (RainIntensity > 0.65f)
            {
                nextLightningTimer -= Time.deltaTime;
                if (nextLightningTimer <= 0f)
                {
                    LightningFlash01 = 0.65f;
                    nextLightningTimer = Random.Range(22.0f, 45.0f);
                    pendingThunderDelay = Random.Range(1.4f, 3.0f);
                }
            }
            if (LightningFlash01 > 0f)
            {
                LightningFlash01 = Mathf.MoveTowards(LightningFlash01, 0f, Time.deltaTime * 4.5f);
            }
            if (pendingThunderDelay > 0f)
            {
                pendingThunderDelay -= Time.deltaTime;
                if (pendingThunderDelay <= 0f)
                {
                    pendingThunderDelay = -1f;
                    KenyaStreetAudio.Instance?.PlayMuffledThunder();
                }
            }

            // Synchronized Fog Tightening (guarantees clearStart < clearEnd at every cameraFarClip!)
            float farClip = KenyaWorldPerformanceManager.Instance != null
                ? Mathf.Max(260f, KenyaWorldPerformanceManager.Instance.cameraFarClip)
                : 1180f;
            float clearEnd = farClip * 0.98f;
            float clearStart = Mathf.Min(clearEnd * 0.65f, Mathf.Max(260f, farClip * 0.55f));
            RenderSettings.fogStartDistance = Mathf.Lerp(clearStart, 95f, RainIntensity);
            RenderSettings.fogEndDistance = Mathf.Lerp(clearEnd, Mathf.Min(clearEnd, 380f), RainIntensity);
            RenderSettings.fogDensity = Mathf.Lerp(0.00024f, 0.0022f, RainIntensity);

            UpdateWindshieldDrops(loop, speedKmh);
            KenyaStreetAudio.Instance?.SetRainIntensity(RainIntensity);
        }

        private void InitWindshieldDrops()
        {
            const int count = 175;
            windshieldDrops = new WindshieldDrop[count];
            for (int i = 0; i < count; i++)
            {
                windshieldDrops[i] = new WindshieldDrop
                {
                    x01 = Random.Range(0.08f, 0.92f),
                    y01 = Random.Range(0.18f, 0.68f),
                    sizePx = Random.Range(9f, 21f),
                    speedY = Random.Range(0.028f, 0.14f),
                    alpha = Random.Range(0.42f, 0.85f),
                    streakLen = Random.Range(1.3f, 3.8f),
                    wiped = false
                };
            }
            // High-clarity glossy raindrop bead texture with crisp refractive lower crescent + upper specular highlight!
            int sz = 32;
            dropDotTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            dropDotTex.wrapMode = TextureWrapMode.Clamp;
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float inside = Mathf.Clamp01((1f - r) * 3.5f);
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.78f) * 5.2f) * 0.65f;
                    float bottomGlow = Mathf.Clamp01(-dy) * inside * 0.48f;
                    float spec = Mathf.Clamp01(1f - Mathf.Sqrt((dx + 0.25f) * (dx + 0.25f) + (dy - 0.30f) * (dy - 0.30f)) * 2.5f) * 0.95f;
                    float a = Mathf.Clamp01(inside * (0.22f + rim + bottomGlow + spec));
                    float lum = Mathf.Clamp01(0.76f + spec * 0.24f);
                    dropDotTex.SetPixel(x, y, new Color(lum * 0.90f, lum * 0.96f, 1.0f, a));
                }
            }
            dropDotTex.Apply();
        }

        private void UpdateWindshieldDrops(StreetGameLoop loop, float speedKmh)
        {
            if (windshieldDrops == null || RainIntensity < 0.02f) return;
            var bridge = EnaCoachKenyaMapBridge.Instance;
            bool inCockpit;
            bool wipersOn;
            float wPhase = 0f;
            if (bridge != null && bridge.rig != null && bridge.bus != null)
            {
                inCockpit = bridge.rig.cameraMode == 0 && !bridge.rig.IsBoardingCameraActive && !EnaDriverWalkController.IsOnFootStatic;
                wipersOn = bridge.bus.WipersOn;
                wPhase = bridge.rig.WiperPhase;
            }
            else
            {
                var activeCam = loop != null ? loop.streetCamera : RealWorld.KenyaRealWorldDriveController.ActiveCameraStatic;
                inCockpit = activeCam != null && activeCam.CurrentMode == KenyaStreetCamera.CameraMode.CockpitRHD;
                var activeVeh = loop != null ? loop.ActiveVehicle : RealWorld.KenyaRealWorldDriveController.ActiveVehicleStatic;
                var dw = activeVeh != null ? activeVeh.GetComponent<KenyaVehicleDoorAndWipers>() : null;
                wipersOn = dw != null && dw.WipersOn;
                wPhase = dw != null ? dw.WiperPhase : 0f;
            }
            if (!inCockpit) return;

            if (wipersOn)
            {
                float s = Mathf.Sin(wPhase);
                if (Mathf.Sign(s) != Mathf.Sign(prevWiperSin)) wiperClearFlash01 = 1f;
                prevWiperSin = s;
            }
            wiperClearFlash01 = Mathf.MoveTowards(wiperClearFlash01, 0f, Time.deltaTime * 2.2f);

            wiperSweepNorm01 = wipersOn ? (0.5f - 0.5f * Mathf.Cos(wPhase)) : 0f;
            float speedSlide = 1f + Mathf.Clamp01(speedKmh / 90f) * 2.2f;
            float dt = Time.deltaTime;
            // Exact twin-fan wiper blade pivot coordinates matching the coach's butterfly pantograph wipers (Left & Right halves!)
            const float pivLX = 0.28f, pivRX = 0.72f, pivY = 0.72f, bladeLen = 0.52f;
            float bladeAngL = Mathf.Lerp(-68f, 4f, wiperSweepNorm01) * Mathf.Deg2Rad;
            float bladeAngR = Mathf.Lerp(68f, -4f, wiperSweepNorm01) * Mathf.Deg2Rad;
            Vector2 dirL = new(Mathf.Sin(bladeAngL), -Mathf.Cos(bladeAngL));
            Vector2 dirR = new(Mathf.Sin(bladeAngR), -Mathf.Cos(bladeAngR));

            for (int i = 0; i < windshieldDrops.Length; i++)
            {
                var d = windshieldDrops[i];
                // At high speed airflow lifts light beads softly upward/outward; while slow/stopped gravity pulls them down!
                float flowDir = speedKmh > 42f ? -0.45f : 1.0f;
                d.y01 += d.speedY * speedSlide * flowDir * dt;
                d.x01 += (d.x01 - 0.5f) * 0.08f * Mathf.Clamp01(speedKmh / 95f) * dt;

                // Wipe droplets crystal-clear directly along BOTH swept physical blade arms (real ETS2 fan-arc clear!)
                if (wipersOn && d.y01 >= 0.16f && d.y01 <= 0.70f)
                {
                    Vector2 p = new(d.x01, d.y01);
                    Vector2 vL = p - new Vector2(pivLX, pivY);
                    float projL = Mathf.Clamp(Vector2.Dot(vL, dirL), 0.06f, bladeLen);
                    float distL = Vector2.Distance(vL, dirL * projL);

                    Vector2 vR = p - new Vector2(pivRX, pivY);
                    float projR = Mathf.Clamp(Vector2.Dot(vR, dirR), 0.06f, bladeLen);
                    float distR = Vector2.Distance(vR, dirR * projR);

                    if (distL < 0.045f || distR < 0.045f)
                    {
                        d.alpha = 0.0f;
                        d.wiped = true;
                    }
                }
                // Fresh rain steadily re-beads across the glass (faster outside wiper arcs!)
                d.alpha = Mathf.MoveTowards(d.alpha, 0.86f * RainIntensity, dt * (d.wiped ? 0.14f : 0.36f));
                if (d.alpha > 0.25f) d.wiped = false;

                if (d.y01 > 0.70f || d.y01 < 0.16f || d.x01 < 0.06f || d.x01 > 0.94f)
                {
                    d.x01 = Random.Range(0.08f, 0.92f);
                    d.y01 = speedKmh > 42f ? Random.Range(0.42f, 0.68f) : Random.Range(0.18f, 0.44f);
                    d.alpha = Random.Range(0.32f, 0.78f) * RainIntensity;
                    d.wiped = false;
                }
                windshieldDrops[i] = d;
            }
        }

        private void OnGUI()
        {
            if (RainIntensity < 0.05f || windshieldDrops == null || dropDotTex == null) return;
            var loop = StreetGameLoop.Instance;
            bool running = (loop != null && loop.State == StreetGameLoop.RunState.Running)
                        || RealWorld.KenyaRealWorldDriveController.IsDrivingActive;
            if (!running) return;
            var bridge = EnaCoachKenyaMapBridge.Instance;
            if (bridge != null && bridge.rig != null)
            {
                if (bridge.rig.cameraMode != 0 || bridge.rig.IsBoardingCameraActive || EnaDriverWalkController.IsOnFootStatic) return;
                if (bridge.rig.IsJobBoardOpen || EnaCoachKenyaMapBridge.IsFullMapOpenStatic || EnaCoachUpgradeAndEconomy.AnyModalOpenStatic) return;
            }
            else
            {
                var activeCam = loop != null ? loop.streetCamera : RealWorld.KenyaRealWorldDriveController.ActiveCameraStatic;
                if (activeCam == null || activeCam.CurrentMode != KenyaStreetCamera.CameraMode.CockpitRHD) return;
                if (KenyaBussidGarageUI.Instance != null && KenyaBussidGarageUI.Instance.IsGarageOpen) return;
            }

            float w = Screen.width;
            float h = Screen.height;
            Color prevCol = GUI.color;
            for (int i = 0; i < windshieldDrops.Length; i++)
            {
                var d = windshieldDrops[i];
                // Mask strictly to visible front windshield pane (never bleed over dark upper sunstrip or lower dashboard!)
                if (d.y01 < 0.16f || d.y01 > 0.69f || d.x01 < 0.07f || d.x01 > 0.93f) continue;
                float a = d.alpha * RainIntensity;
                if (a < 0.03f) continue;
                GUI.color = new Color(0.88f, 0.95f, 1.0f, a);
                float px = d.x01 * w;
                float py = d.y01 * h;
                float sz = d.sizePx * (h / 720f);
                GUI.DrawTexture(new Rect(px - sz * 0.5f, py - sz * 0.5f, sz, sz * d.streakLen), dropDotTex);
            }
            GUI.color = prevCol;
        }

        private static Texture2D GenerateSoftPaintedCloudTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float inv = 1f / size;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x * inv * 2f - 1f;
                    float v = y * inv * 2f - 1f;
                    float radial = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                    // Multi-octave organic fBM puffiness with ultra-soft feathered edge (ZERO hard borders!)
                    float n = Mathf.PerlinNoise(x * inv * 3.6f + 11.3f, y * inv * 3.6f + 7.1f) * 0.55f
                            + Mathf.PerlinNoise(x * inv * 7.8f + 23.7f, y * inv * 7.8f + 19.4f) * 0.30f
                            + Mathf.PerlinNoise(x * inv * 15.5f + 4.1f, y * inv * 15.5f + 31.2f) * 0.15f;
                    float alpha = Mathf.Clamp01(Mathf.Pow(radial, 1.55f) * Mathf.SmoothStep(0.24f, 0.86f, n));
                    float shade = Mathf.Lerp(0.78f, 1.0f, n);
                    tex.SetPixel(x, y, new Color(shade, shade, shade, alpha));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateFeatheredRainStreakTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                // Tapered teardrop profile: fades softly at top & bottom, brightest slightly toward leading drop tip
                float yEnv = Mathf.Sin(ny * Mathf.PI) * Mathf.Lerp(0.35f, 1.0f, 1f - ny);
                for (int x = 0; x < w; x++)
                {
                    float nx = Mathf.Abs(((float)x / (w - 1)) * 2f - 1f);
                    float xEnv = Mathf.Pow(Mathf.Clamp01(1f - nx), 2.4f);
                    float a = Mathf.Clamp01(xEnv * yEnv);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateSoftSplashTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float puff = Mathf.Pow(Mathf.Clamp01(1f - d), 1.9f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, puff));
                }
            }
            tex.Apply();
            return tex;
        }

        private static bool WasRainTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.f8Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F8);
#endif
        }
    }
}
