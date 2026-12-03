using System.Collections.Generic;
using KenyaStreetSim.RealWorld;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Pillar 2 (ETS2 x GTA VI Cinematic URP Atmosphere, Dynamic Night Skyline & Wet Storm Reflections):
    /// - Drives the scene's URP Volume (ACES Tonemapping, Time-Synced Bloom, SplitToning, ColorAdjustments & Vignette)
    /// - Smooth Nairobi highland distance fog haze (crisp azure noon, golden-violet sunset, deep indigo night, stormy mist)
    /// - Dynamic 6-Light Moving Streetlight Pool: smoothly repositions 6 real URP Point Lights to the 6 nearest
    ///   Nairobi highway/CBD streetlamps around the player coach at Dusk/Night (zero GPU cost from 220 lamps!)
    /// - Automatic Night Skyscraper Window & Lamp-Head Emission ramp + Wet-Road Storm Specular Reflections!
    /// </summary>
    public sealed class NairobiAaaAtmosphereController : MonoBehaviour
    {
        public static NairobiAaaAtmosphereController Instance { get; private set; }

        public KenyaRealWorldAssetBank assetBank;
        public List<Vector3> lampLightAnchors = new List<Vector3>(256);
        public List<Renderer> lampGlowRenderers = new List<Renderer>(8);

        private Volume globalVolume;
        private Bloom bloom;
        private ColorAdjustments colorAdj;
        private SplitToning splitToning;
        private Vignette vignette;

        private readonly Light[] dynamicLampPool = new Light[6];
        private MaterialPropertyBlock lampMpb;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        private float baseTarmacSmoothness = 0.18f;
        private float nextPoolRefreshTime;
        private bool originalFogEnabled;

        private void Awake()
        {
            Instance = this;
            lampMpb = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            // Restore shared tarmac smoothness cleanly when exiting Play Mode!
            if (assetBank != null && assetBank.matTarmac != null && assetBank.matTarmac.HasProperty(SmoothnessId))
                assetBank.matTarmac.SetFloat(SmoothnessId, baseTarmacSmoothness);
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (assetBank == null) assetBank = FindAnyObjectByType<KenyaRealWorldAssetBank>();
            if (assetBank != null && assetBank.matTarmac != null && assetBank.matTarmac.HasProperty(SmoothnessId))
                baseTarmacSmoothness = assetBank.matTarmac.GetFloat(SmoothnessId);

            SetupCinematicUrpVolume();
            SetupDynamicStreetlightPool();

            originalFogEnabled = RenderSettings.fog;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
        }

        private void SetupCinematicUrpVolume()
        {
            // Ensure Main Camera has URP post-processing enabled
            var cam = Camera.main;
            if (cam != null && cam.TryGetComponent<UniversalAdditionalCameraData>(out var camData))
            {
                camData.renderPostProcessing = true;
            }

            globalVolume = FindAnyObjectByType<Volume>();
            if (globalVolume == null)
            {
                var go = new GameObject("NairobiAaaGlobalVolume");
                go.transform.SetParent(transform, false);
                globalVolume = go.AddComponent<Volume>();
                globalVolume.isGlobal = true;
                globalVolume.priority = 10f;
                globalVolume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            }

            // Use instantiated runtime profile so we never mutate shared project assets on disk!
            var prof = globalVolume.profile;
            if (prof == null)
            {
                prof = ScriptableObject.CreateInstance<VolumeProfile>();
                globalVolume.profile = prof;
            }

            if (!prof.TryGet<Tonemapping>(out var tone)) tone = prof.Add<Tonemapping>(true);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            if (!prof.TryGet(out bloom)) bloom = prof.Add<Bloom>(true);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.92f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.42f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.68f;

            if (!prof.TryGet(out colorAdj)) colorAdj = prof.Add<ColorAdjustments>(true);
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.10f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 11f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 8f;

            if (!prof.TryGet(out splitToning)) splitToning = prof.Add<SplitToning>(true);
            splitToning.highlights.overrideState = true;
            splitToning.highlights.value = new Color(1.00f, 0.94f, 0.84f);
            splitToning.shadows.overrideState = true;
            splitToning.shadows.value = new Color(0.76f, 0.84f, 0.98f);
            splitToning.balance.overrideState = true;
            splitToning.balance.value = 12f;

            if (!prof.TryGet(out vignette)) vignette = prof.Add<Vignette>(true);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.18f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.45f;
        }

        private void SetupDynamicStreetlightPool()
        {
            var poolRoot = new GameObject("NairobiDynamicStreetlightPool").transform;
            poolRoot.SetParent(transform, false);
            for (int i = 0; i < dynamicLampPool.Length; i++)
            {
                var lGo = new GameObject($"PooledStreetLamp_{i}");
                lGo.transform.SetParent(poolRoot, false);
                var l = lGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.00f, 0.84f, 0.56f); // Authentic Nairobi warm sodium/LED glow!
                l.range = 34f;
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                l.enabled = false;
                dynamicLampPool[i] = l;
            }
        }

        private void Update()
        {
            float h = KenyaTimeOfDay.Instance != null ? KenyaTimeOfDay.Instance.CurrentHour : 10.5f;
            var wx = KenyaWeatherSystem.Instance;
            float rain = wx != null ? wx.RainIntensity : 0f;
            float clouds = wx != null ? wx.CloudCover01 : 0f;
            float wetness = wx != null ? wx.TarmacWetness : rain;

            // Compute smooth 0..1 night & golden sunset factors
            float dusk = Mathf.Clamp01(
                Mathf.Exp(-Mathf.Pow((h - 18.0f) / 1.15f, 2f)) +
                Mathf.Exp(-Mathf.Pow((h - 6.2f) / 0.95f, 2f)));
            float night = (h >= 19.0f || h <= 5.5f) ? 1f
                        : (h > 17.0f ? Mathf.InverseLerp(17.0f, 19.0f, h)
                        : (h < 7.0f ? Mathf.InverseLerp(7.0f, 5.5f, h) : 0f));

            // 1) Cinematic URP Bloom & Color Grade modulation (subtle day -> gathering overcast clouds -> luminous night!)
            if (bloom != null)
            {
                bloom.threshold.value = Mathf.Lerp(0.95f, 0.72f, Mathf.Max(night, dusk * 0.7f));
                bloom.intensity.value = Mathf.Lerp(0.36f, 0.88f, Mathf.Max(night, dusk * 0.65f));
            }
            if (colorAdj != null)
            {
                colorAdj.postExposure.value = Mathf.Lerp(0.10f, 0.24f, night) - clouds * 0.14f - rain * 0.08f;
                colorAdj.contrast.value = Mathf.Lerp(11f, 16f, dusk);
                colorAdj.saturation.value = Mathf.Lerp(8f, -6f, Mathf.Max(rain, clouds * 0.65f)) + dusk * 10f;
            }
            if (splitToning != null)
            {
                splitToning.highlights.value = Color.Lerp(new Color(1.00f, 0.95f, 0.86f), new Color(1.00f, 0.74f, 0.44f), dusk);
                splitToning.shadows.value = Color.Lerp(new Color(0.78f, 0.86f, 0.98f), new Color(0.38f, 0.50f, 0.82f), night);
            }

            // 2) Atmospheric Highland Distance Fog (gives real depth & scale to KICC, GTC & Ngong Hills!)
            RenderSettings.fogStartDistance = Mathf.Lerp(260f, 120f, Mathf.Max(rain, clouds * 0.45f));
            RenderSettings.fogEndDistance = Mathf.Lerp(2250f, 880f, Mathf.Max(rain * 0.85f, Mathf.Max(clouds * 0.40f, night * 0.35f)));

            // 3) Wet-Tarmac Specular Reflections during Nairobi Showers & Post-Rain Drying!
            if (assetBank != null && assetBank.matTarmac != null && assetBank.matTarmac.HasProperty(SmoothnessId))
            {
                float targetSmooth = Mathf.Lerp(baseTarmacSmoothness, 0.78f, wetness);
                assetBank.matTarmac.SetFloat(SmoothnessId, targetSmooth);
            }

            // 4) Nighttime Skyscraper Illuminated Windows & Highway Streetlight Glow Heads!
            float glowStrength = Mathf.Clamp01(night * 1.0f + dusk * 0.65f + rain * 0.35f);
            if (assetBank != null && assetBank.matGlassEmissive != null)
            {
                assetBank.matGlassEmissive.EnableKeyword("_EMISSION");
                Color winCol = new Color(1.00f, 0.88f, 0.62f) * Mathf.Lerp(0.25f, 3.6f, glowStrength);
                assetBank.matGlassEmissive.SetColor(EmissionColorId, winCol);
            }
            if (lampMpb != null && lampGlowRenderers.Count > 0)
            {
                Color lCol = new Color(1.00f, 0.86f, 0.56f) * Mathf.Lerp(0.15f, 4.8f, glowStrength);
                for (int i = 0; i < lampGlowRenderers.Count; i++)
                {
                    var r = lampGlowRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(lampMpb);
                    lampMpb.SetColor(EmissionColorId, lCol);
                    r.SetPropertyBlock(lampMpb);
                }
            }

            // 5) Dynamic 6-Light Streetlamp Pool snapped to the 6 nearest lamp heads around the player bus at Dusk/Night!
            if (Time.time >= nextPoolRefreshTime)
            {
                nextPoolRefreshTime = Time.time + 0.35f;
                bool lampsActive = glowStrength > 0.25f && lampLightAnchors.Count > 0;
                if (!lampsActive)
                {
                    for (int i = 0; i < dynamicLampPool.Length; i++)
                        if (dynamicLampPool[i] != null) dynamicLampPool[i].enabled = false;
                }
                else
                {
                    var veh = KenyaRealWorldDriveController.ActiveVehicleStatic;
                    Vector3 refPos = veh != null ? veh.transform.position : Vector3.zero;
                    UpdateNearestPooledLamps(refPos, Mathf.Lerp(14f, 42f, glowStrength));
                }
            }
        }

        private void UpdateNearestPooledLamps(Vector3 refPos, float intensity)
        {
            int kCount = dynamicLampPool.Length;
            float[] bestDist = new float[kCount];
            int[] bestIdx = new int[kCount];
            for (int k = 0; k < kCount; k++) { bestDist[k] = float.MaxValue; bestIdx[k] = -1; }

            for (int i = 0; i < lampLightAnchors.Count; i++)
            {
                Vector3 a = lampLightAnchors[i];
                float dx = a.x - refPos.x;
                float dz = a.z - refPos.z;
                float d2 = dx * dx + dz * dz;
                if (d2 > 180f * 180f) continue;

                // Insert into top-6 nearest
                for (int k = 0; k < kCount; k++)
                {
                    if (d2 < bestDist[k])
                    {
                        for (int m = kCount - 1; m > k; m--)
                        {
                            bestDist[m] = bestDist[m - 1];
                            bestIdx[m] = bestIdx[m - 1];
                        }
                        bestDist[k] = d2;
                        bestIdx[k] = i;
                        break;
                    }
                }
            }

            for (int k = 0; k < kCount; k++)
            {
                var l = dynamicLampPool[k];
                if (l == null) continue;
                if (bestIdx[k] >= 0)
                {
                    l.transform.position = lampLightAnchors[bestIdx[k]];
                    l.intensity = intensity;
                    l.enabled = true;
                }
                else
                {
                    l.enabled = false;
                }
            }
        }
    }
}
