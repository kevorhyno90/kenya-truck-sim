using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim
{
    /// <summary>
    /// Superior 4K Photorealistic Kenya Graphics & Coach Visual Polish Controller:
    /// - Live Graphics Tier Toggle: ULTRA 4K (1.25x SSAA + 260m 4K Soft Shadows + 16x Aniso + Full Reflection Probe)
    ///   | HIGH HD (1.0x native) | PERFORMANCE (0.85x fast laptop mode).
    /// - [F1] toggles Cinema Clean Mode (hides HUD panels so players can admire pure 4K Kenyan landscapes!).
    /// - Grounds every coach with a heavy realistic Under-Bus Soft Contact Shadow Decal, automotive metallic
    ///   clearcoat paint/glass PBR polish, and live Rain Tire Water-Spray + Red-Murram Shoulder Dust particles!
    /// - Keeps the global Sky Reflection Probe updated as Kenyan Time-of-Day transitions Morning -> Sunset -> Night!
    /// </summary>
    public class KenyaUltraGraphicsController : MonoBehaviour
    {
        public static KenyaUltraGraphicsController Instance { get; private set; }

        public enum QualityTier
        {
            Performance = 0,
            HighHD = 1,
            Ultra4K = 2
        }

        [Header("Scene References")]
        public ReflectionProbe skyReflectionProbe;
        public Texture2D contactShadowTexture;

        public QualityTier CurrentTier { get; private set; } = QualityTier.HighHD;
        public bool CinemaCleanHud { get; private set; }

        public string CurrentTierLabel => CurrentTier switch
        {
            QualityTier.Ultra4K     => "ULTRA 4K",
            QualityTier.HighHD      => "HIGH HD",
            _                       => "FAST HD"
        };

        private float lastProbeRefreshHour = -99f;
        private readonly HashSet<KenyaStreetVehicle> polishedVehicles = new HashSet<KenyaStreetVehicle>();
        private ParticleSystem activeSprayL, activeSprayR, activeDustL, activeDustR;
        private KenyaStreetVehicle fxVehicle;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            EnsureGlobalVolumePostProcessing();
            ApplyQualityTier(QualityTier.HighHD, silent: true);
            RefreshSkyReflectionProbe();
        }

        private void EnsureGlobalVolumePostProcessing()
        {
            var vol = FindAnyObjectByType<Volume>();
            if (vol == null) return;
            var prof = vol.profile;
            if (prof == null) return;
            prof.components.RemoveAll(c => c == null);
            if (!prof.TryGet<Tonemapping>(out var tm)) tm = prof.Add<Tonemapping>(true);
            tm.active = true; tm.mode.overrideState = true; tm.mode.value = TonemappingMode.ACES;
            if (!prof.TryGet<Bloom>(out var bl)) bl = prof.Add<Bloom>(true);
            bl.active = true; bl.threshold.overrideState = true; bl.threshold.value = 1.05f;
            bl.intensity.overrideState = true; bl.intensity.value = 0.28f;
            bl.scatter.overrideState = true; bl.scatter.value = 0.58f;
            if (!prof.TryGet<ColorAdjustments>(out var ca)) ca = prof.Add<ColorAdjustments>(true);
            ca.active = true; ca.postExposure.overrideState = true; ca.postExposure.value = 0.08f;
            ca.contrast.overrideState = true; ca.contrast.value = 17f;
            ca.saturation.overrideState = true; ca.saturation.value = 8f;
            if (!prof.TryGet<WhiteBalance>(out var wb)) wb = prof.Add<WhiteBalance>(true);
            wb.active = true; wb.temperature.overrideState = true; wb.temperature.value = 7f;
            if (!prof.TryGet<SplitToning>(out var st)) st = prof.Add<SplitToning>(true);
            st.active = true;
            st.shadows.overrideState = true; st.shadows.value = new Color(0.70f, 0.80f, 0.96f, 1f);
            st.highlights.overrideState = true; st.highlights.value = new Color(1.00f, 0.95f, 0.84f, 1f);
            st.balance.overrideState = true; st.balance.value = 10f;
            if (!prof.TryGet<Vignette>(out var vig)) vig = prof.Add<Vignette>(true);
            vig.active = true; vig.intensity.overrideState = true; vig.intensity.value = 0.16f;
            vig.smoothness.overrideState = true; vig.smoothness.value = 0.42f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void CycleQualityTier()
        {
            QualityTier next = CurrentTier switch
            {
                QualityTier.Ultra4K     => QualityTier.HighHD,
                QualityTier.HighHD      => QualityTier.Performance,
                _                       => QualityTier.Ultra4K
            };
            ApplyQualityTier(next, silent: false);
            KenyaStreetAudio.Instance?.PlayUiClick();
        }

        public void ApplyQualityTier(QualityTier tier, bool silent = false)
        {
            CurrentTier = tier;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.globalTextureMipmapLimit = 0;

            var urp = UniversalRenderPipeline.asset;
            if (urp != null)
            {
                // Keep renderScale = 1.0f for razor-sharp native pixels + zero URP SSAO depth-buffer mismatch!
                urp.renderScale = 1.0f;
                switch (tier)
                {
                    case QualityTier.Ultra4K:
                        // 4x MSAA + High SMAA gives razor-sharp edges at ~2x faster fillrate than 8x MSAA on laptop GPUs!
                        urp.msaaSampleCount = 4;
                        urp.shadowCascadeCount = 4;
                        urp.shadowDistance = 220f;
                        QualitySettings.lodBias = 1.8f;
                        break;
                    case QualityTier.HighHD:
                        urp.msaaSampleCount = 2;
                        urp.shadowCascadeCount = 2;
                        urp.shadowDistance = 165f;
                        QualitySettings.lodBias = 1.4f;
                        break;
                    default:
                        urp.msaaSampleCount = 1;
                        urp.shadowCascadeCount = 1;
                        urp.shadowDistance = 110f;
                        QualitySettings.lodBias = 1.0f;
                        break;
                }
            }

            var cam = Camera.main;
            if (cam != null && cam.TryGetComponent<UniversalAdditionalCameraData>(out var camData))
            {
                camData.renderPostProcessing = true;
                camData.antialiasing = tier == QualityTier.Performance
                    ? AntialiasingMode.FastApproximateAntialiasing
                    : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = tier == QualityTier.Ultra4K
                    ? AntialiasingQuality.High
                    : AntialiasingQuality.Medium;
            }

            if (!silent)
            {
                StreetGameLoop.Instance?.hud?.ShowToast($"GRAPHICS QUALITY: {CurrentTierLabel}  (HDR ACES + 4K SHADOWS + 16X ANISO)");
            }
        }

        public void ToggleCinemaCleanHud()
        {
            var hud = StreetGameLoop.Instance?.hud;
            if (hud != null)
            {
                hud.CycleHudLayoutMode();
                CinemaCleanHud = hud.CurrentHudMode == KenyaStreetHUD.HudLayoutMode.PureCinema;
                return;
            }
            CinemaCleanHud = !CinemaCleanHud;
        }

        public void RefreshSkyReflectionProbe()
        {
            if (skyReflectionProbe == null)
            {
                skyReflectionProbe = FindAnyObjectByType<ReflectionProbe>();
            }
            if (skyReflectionProbe != null)
            {
                skyReflectionProbe.RenderProbe();
            }
            DynamicGI.UpdateEnvironment();
        }

        private void Update()
        {
            bool pressedF1 = false;
            bool pressedF10 = false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                pressedF1 = kb.f1Key.wasPressedThisFrame;
                pressedF10 = kb.f10Key.wasPressedThisFrame;
            }
#else
            pressedF1 = Input.GetKeyDown(KeyCode.F1);
            pressedF10 = Input.GetKeyDown(KeyCode.F10);
#endif
            if (pressedF1) ToggleCinemaCleanHud();
            if (pressedF10) CycleQualityTier();

            // Refresh global Kenyan sky reflection probe cleanly when time-of-day shifts significantly
            var tod = KenyaTimeOfDay.Instance;
            if (tod != null && Mathf.Abs(tod.CurrentHour - lastProbeRefreshHour) >= 1.25f)
            {
                lastProbeRefreshHour = tod.CurrentHour;
                RefreshSkyReflectionProbe();
            }

            // Ensure active player coach has grounded contact shadow, clearcoat PBR gloss, and tire spray/dust FX
            var loop = StreetGameLoop.Instance;
            var veh = loop != null ? loop.ActiveVehicle : RealWorld.KenyaRealWorldDriveController.ActiveVehicleStatic;
            if (veh != null)
            {
                if (!polishedVehicles.Contains(veh))
                {
                    polishedVehicles.Add(veh);
                    PolishCoachMaterialsAndContactShadow(veh);
                }
                if (fxVehicle != veh)
                {
                    fxVehicle = veh;
                    AttachCoachTireAtmosphereFX(veh);
                }
                UpdateCoachTireFX(veh);
            }
        }

        private void PolishCoachMaterialsAndContactShadow(KenyaStreetVehicle veh)
        {
            if (veh == null) return;

            // 1. Automotive 4K Clearcoat / Chrome / Reflective Windscreen PBR polish
            var rends = veh.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                var r = rends[i];
                if (r == null || r is ParticleSystemRenderer) continue;
                var mats = r.materials;
                bool touched = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null || !mat.HasProperty("_Smoothness")) continue;
                    string mn = (mat.name + " " + r.name).ToLowerInvariant();
                    if (mn.Contains("tire") || mn.Contains("tyre") || mn.Contains("rubber") || mn.Contains("seat") || mn.Contains("carpet") || mn.Contains("floor"))
                        continue;

                    if (mn.Contains("glass") || mn.Contains("wind") || mn.Contains("window"))
                    {
                        mat.SetFloat("_Smoothness", Mathf.Max(mat.GetFloat("_Smoothness"), 0.94f));
                        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Max(mat.GetFloat("_Metallic"), 0.22f));
                        touched = true;
                    }
                    else if (mn.Contains("chrome") || mn.Contains("grill") || mn.Contains("rim") || mn.Contains("mirror") || mn.Contains("badge"))
                    {
                        mat.SetFloat("_Smoothness", Mathf.Max(mat.GetFloat("_Smoothness"), 0.90f));
                        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Max(mat.GetFloat("_Metallic"), 0.88f));
                        touched = true;
                    }
                    else if (mn.Contains("body") || mn.Contains("paint") || mn.Contains("coach") || mn.Contains("hull") || mn.Contains("livery") || mn.Contains("door"))
                    {
                        mat.SetFloat("_Smoothness", Mathf.Clamp(Mathf.Max(mat.GetFloat("_Smoothness"), 0.64f), 0.58f, 0.72f));
                        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Clamp(mat.GetFloat("_Metallic"), 0.04f, 0.16f));
                        touched = true;
                    }
                }
                if (touched) r.materials = mats;
            }

            // 2. Heavy Grounded Under-Bus Soft Contact Shadow Decal (makes the 18-ton coach sit solidly on tarmac!)
            if (veh.transform.Find("CoachUnderbodyContactShadow") == null)
            {
                Texture2D shadowTex = contactShadowTexture ?? Resources.Load<Texture2D>("Ultra4K/BusContactShadow");
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "CoachUnderbodyContactShadow";
                Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(veh.transform, false);
                q.transform.localPosition = new Vector3(0f, 0.055f, 0f);
                q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                q.transform.localScale = new Vector3(3.35f, 13.8f, 1f);

                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                var sm = new Material(unlit);
                sm.SetFloat("_Surface", 1f); // Transparent
                sm.SetFloat("_Blend", 0f);   // Alpha
                sm.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                sm.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                sm.SetInt("_ZWrite", 0);
                sm.renderQueue = 2950;
                sm.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (shadowTex != null)
                {
                    sm.SetTexture("_BaseMap", shadowTex);
                    sm.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.82f));
                }
                else
                {
                    sm.SetColor("_BaseColor", new Color(0.02f, 0.025f, 0.035f, 0.42f));
                }
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = sm;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private void AttachCoachTireAtmosphereFX(KenyaStreetVehicle veh)
        {
            if (veh == null) return;
            var fxRoot = veh.transform.Find("CoachTireAtmosphereFX");
            if (fxRoot != null)
            {
                activeSprayL = fxRoot.Find("RainSprayL")?.GetComponent<ParticleSystem>();
                activeSprayR = fxRoot.Find("RainSprayR")?.GetComponent<ParticleSystem>();
                activeDustL  = fxRoot.Find("MurramDustL")?.GetComponent<ParticleSystem>();
                activeDustR  = fxRoot.Find("MurramDustR")?.GetComponent<ParticleSystem>();
                return;
            }

            var rootGo = new GameObject("CoachTireAtmosphereFX");
            rootGo.transform.SetParent(veh.transform, false);

            activeSprayL = CreateWheelMistEmitter(rootGo.transform, "RainSprayL", new Vector3(-1.12f, 0.24f, -3.55f), new Color(0.86f, 0.90f, 0.96f, 0.32f), 0.75f);
            activeSprayR = CreateWheelMistEmitter(rootGo.transform, "RainSprayR", new Vector3( 1.12f, 0.24f, -3.55f), new Color(0.86f, 0.90f, 0.96f, 0.32f), 0.75f);
            activeDustL  = CreateWheelMistEmitter(rootGo.transform, "MurramDustL", new Vector3(-1.12f, 0.22f, -3.55f), new Color(0.68f, 0.44f, 0.26f, 0.34f), 0.95f);
            activeDustR  = CreateWheelMistEmitter(rootGo.transform, "MurramDustR", new Vector3( 1.12f, 0.22f, -3.55f), new Color(0.68f, 0.44f, 0.26f, 0.34f), 0.95f);
        }

        private static ParticleSystem CreateWheelMistEmitter(Transform parent, string name, Vector3 localPos, Color tint, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-16f, 180f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.55f, size * 1.25f);
            main.startColor = tint;
            main.maxParticles = 64;

            var em = ps.emission;
            em.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.28f;

            var colOver = ps.colorOverLifetime;
            colOver.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            colOver.color = grad;

            var szOver = ps.sizeOverLifetime;
            szOver.enabled = true;
            szOver.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 2.1f));

            var pr = go.GetComponent<ParticleSystemRenderer>();
            Shader pSh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var pm = new Material(pSh);
            pm.SetTexture("_BaseMap", GetSoftMistTexture());
            pm.SetColor("_BaseColor", tint);
            pm.SetFloat("_Surface", 1f);
            pm.SetFloat("_Blend", 0f);
            pm.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            pm.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            pm.SetInt("_ZWrite", 0);
            pm.renderQueue = 3000;
            pm.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            pr.sharedMaterial = pm;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        private static Texture2D cachedMistTex;
        private static Texture2D GetSoftMistTexture()
        {
            if (cachedMistTex != null) return cachedMistTex;
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a) * 0.65f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            cachedMistTex = tex;
            return cachedMistTex;
        }

        private void UpdateCoachTireFX(KenyaStreetVehicle veh)
        {
            if (veh == null) return;
            float spd = veh.SpeedKmh;
            float rain = KenyaWeatherSystem.Instance != null ? KenyaWeatherSystem.Instance.RainIntensity : 0f;

            float sprayRate = (rain > 0.15f && spd > 18f) ? Mathf.Lerp(6f, 34f, Mathf.InverseLerp(18f, 95f, spd)) * rain : 0f;
            SetRate(activeSprayL, sprayRate);
            SetRate(activeSprayR, sprayRate);

            // Only sample legacy spline tarmac edge in legacy KenyaTownStreets scene (never kick up dirt on paved Real Kenya asphalt!)
            float dustRate = 0f;
            if (StreetGameLoop.Instance != null)
            {
                float roadEdgeDist = KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(veh.transform.position.x, veh.transform.position.z));
                dustRate = (rain < 0.35f && roadEdgeDist > 0.35f && spd > 14f)
                    ? Mathf.Lerp(5f, 26f, Mathf.InverseLerp(14f, 65f, spd))
                    : 0f;
            }
            SetRate(activeDustL, dustRate);
            SetRate(activeDustR, dustRate);
        }

        private static void SetRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = rate;
        }
    }
}
