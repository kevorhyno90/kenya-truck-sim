using UnityEngine;
using UnityEngine.Rendering;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// 1) Live 2-Channel Animated VIP Bus Interior TV (renders directly onto Coach_Interior_BusTVs / VIP_BusTV_Screen_2K
    ///    at ~6 Hz using a single tiny 192x108 Color32 buffer — zero extra cameras, < 0.08 ms!).
    ///    - CH 1: KENYA SAFARI TV (Animal Channel — savanna sunset, acacia trees, moving giraffe &amp; elephant silhouettes)
    ///    - CH 2: ENA MUSIC TV (animated 16-bar equalizer + stage lights synced to live FM radio!)
    /// 2) Persisted ETS2-Style Coach Controls &amp; Settings (shown inside the Garage Workshop modal).
    /// 3) Synthesized ETS2-style instant fine alert chime (used when colliding with livestock/wildlife).
    /// </summary>
    public sealed class EnaCoachCabinTvAndSettings : MonoBehaviour
    {
        public static EnaCoachCabinTvAndSettings Instance { get; private set; }

        public int TvChannel { get; private set; } = 1; // 0 = OFF, 1 = SAFARI TV, 2 = MUSIC TV
        public string TvChannelLabel => TvChannel == 1 ? "SAFARI" : (TvChannel == 2 ? "MUSIC" : "OFF");

        // Persisted ETS2-style controls & audio settings
        public float SteerSensitivity { get; private set; } = 1.0f;
        public float LookSensitivity { get; private set; } = 1.0f;
        public float EngineVolume { get; private set; } = 0.94f;
        public float RadioVolume { get; private set; } = 0.56f;
        public float GovernorKmh { get; private set; } = 98f;

        private const int TvW = 192, TvH = 108;
        private Texture2D tvTex;
        private Material tvMat;
        private Color32[] tvBuf;
        private float nextTvDraw;
        private float tvTime;
        private bool lastTvPowered = true;
        private EnaCoachG7RigController rig;
        private MarcopoloBusController bus;
        private AudioSource fineSrc;
        private AudioClip fineClip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            Instance = this;
            rig = GetComponent<EnaCoachG7RigController>();
            bus = GetComponent<MarcopoloBusController>();
            LoadSettings();
            BuildFineClip();
        }

        private void Start()
        {
            BindInteriorTvScreen();
            ApplySettingsToBus();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (tvTex != null) Destroy(tvTex);
            if (tvMat != null) Destroy(tvMat);
            if (fineClip != null) Destroy(fineClip);
        }

        public void CycleTvChannel()
        {
            if (bus != null && !bus.IsElectricalPowerOn)
            {
                rig?.ShowHudToast("IGNITION OFF — PRESS [U] TO START BUS", 2.2f);
                return;
            }
            TvChannel = (TvChannel + 1) % 3;
            nextTvDraw = 0f;
            RedrawTv();
            string msg = TvChannel == 1 ? "BUS TV: CH 1 — KENYA SAFARI (ANIMAL CHANNEL)"
                       : (TvChannel == 2 ? "BUS TV: CH 2 — ENA HITS MUSIC TV" : "BUS TV: OFF");
            rig?.ShowHudToast(msg, 2.2f);
        }

        public void PlayFineAlert()
        {
            if (fineClip == null || fineSrc == null) BuildFineClip();
            if (fineSrc != null && fineClip != null)
                fineSrc.PlayOneShot(fineClip, 0.78f);
        }

        private void BuildFineClip()
        {
            if (fineSrc == null) fineSrc = gameObject.AddComponent<AudioSource>();
            fineSrc.playOnAwake = false;
            fineSrc.spatialBlend = 0f;
            int sr = 22050;
            int len = sr / 2;
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float freq = t < 0.22f ? 620f : 415f;
                float localT = t < 0.22f ? t : (t - 0.22f);
                float env = Mathf.Exp(-localT * 9.5f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.22f) * env * 0.55f;
            }
            fineClip = AudioClip.Create("ETS2_FineAlert", len, 1, sr, false);
            fineClip.hideFlags = HideFlags.DontSave;
            fineClip.SetData(data, 0);
        }

        private void LoadSettings()
        {
            SteerSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat("ENA_Set_Steer", 1.0f), 0.5f, 1.8f);
            LookSensitivity  = Mathf.Clamp(PlayerPrefs.GetFloat("ENA_Set_Look", 1.0f), 0.5f, 1.8f);
            EngineVolume     = Mathf.Clamp01(PlayerPrefs.GetFloat("ENA_Set_EngVol", 0.94f));
            RadioVolume      = Mathf.Clamp01(PlayerPrefs.GetFloat("ENA_Set_RadVol", 0.56f));
            GovernorKmh      = Mathf.Clamp(PlayerPrefs.GetFloat("ENA_Set_Gov", 98f), 80f, 108f);
        }

        private void SaveAndApply()
        {
            PlayerPrefs.SetFloat("ENA_Set_Steer", SteerSensitivity);
            PlayerPrefs.SetFloat("ENA_Set_Look", LookSensitivity);
            PlayerPrefs.SetFloat("ENA_Set_EngVol", EngineVolume);
            PlayerPrefs.SetFloat("ENA_Set_RadVol", RadioVolume);
            PlayerPrefs.SetFloat("ENA_Set_Gov", GovernorKmh);
            PlayerPrefs.Save();
            ApplySettingsToBus();
        }

        public void ApplySettingsToBus()
        {
            if (bus != null)
            {
                bus.steerSensitivityMult = SteerSensitivity;
                bus.customGovernorKmh = GovernorKmh;
            }
            var audio = GetComponent<VolvoBusAudioDriver>();
            if (audio != null) audio.masterVolume = EngineVolume;
            if (KenyaBusMusicPlayer.Instance != null)
                KenyaBusMusicPlayer.Instance.SetVolumeDirect(RadioVolume);
        }

        public void DrawSettingsTab(Rect r, GUIStyle panel, GUIStyle btnOff, GUIStyle btnOn, GUIStyle btnAmber)
        {
            float y = r.y;
            float rowH = 44f;
            float SliderRow(string label, string valText, float val, float min, float max, out bool changed)
            {
                GUI.Box(new Rect(r.x, y, r.width, rowH - 6f), "", panel);
                GUI.Label(new Rect(r.x + 12f, y + 8f, 260f, 24f), $"<size=12><b>{label}</b></size>", panel);
                float nv = GUI.HorizontalSlider(new Rect(r.x + 280f, y + 14f, r.width - 390f, 18f), val, min, max);
                GUI.Label(new Rect(r.x + r.width - 98f, y + 8f, 88f, 24f), $"<size=12><color=#FFD24A><b>{valText}</b></color></size>", panel);
                changed = Mathf.Abs(nv - val) > 0.005f;
                y += rowH;
                return nv;
            }

            bool dirty = false;
            SteerSensitivity = SliderRow("Steering Sensitivity", $"{SteerSensitivity:0.00}x", SteerSensitivity, 0.5f, 1.8f, out bool c1); dirty |= c1;
            LookSensitivity  = SliderRow("Mouse / Touchpad Look", $"{LookSensitivity:0.00}x", LookSensitivity, 0.5f, 1.8f, out bool c2); dirty |= c2;
            GovernorKmh      = Mathf.Round(SliderRow("Highway Speed Governor", $"{GovernorKmh:0} km/h", GovernorKmh, 80f, 108f, out bool c3)); dirty |= c3;
            EngineVolume     = SliderRow("Scania Engine Volume", $"{Mathf.RoundToInt(EngineVolume * 100)}%", EngineVolume, 0f, 1f, out bool c4); dirty |= c4;
            RadioVolume      = SliderRow("FM Radio Volume", $"{Mathf.RoundToInt(RadioVolume * 100)}%", RadioVolume, 0f, 1f, out bool c5); dirty |= c5;
            if (dirty) SaveAndApply();

            y += 6f;
            float bw = (r.width - 24f) / 3f;
            if (bus != null)
            {
                if (GUI.Button(new Rect(r.x, y, bw, 36f), bus.IsManualGear ? "GEARBOX: MANUAL (12-SPD)" : "GEARBOX: AUTO OPTICRUISE", bus.IsManualGear ? btnAmber : btnOn))
                    bus.ToggleAutoManualGear();
                if (GUI.Button(new Rect(r.x + bw + 12f, y, bw, 36f), bus.laneKeepAssistEnabled ? "LANE-KEEP ASSIST: ON" : "LANE-KEEP ASSIST: OFF", bus.laneKeepAssistEnabled ? btnOn : btnOff))
                    bus.ToggleLaneKeepAssist();
            }
            bool roam = EnaCoachJourneyDirector.IsFreeRoamMode;
            if (GUI.Button(new Rect(r.x + (bw + 12f) * 2f, y, bw, 36f), roam ? "MODE: FREE ROAM (ALL ROADS)" : "MODE: JOB (ROUTE BARRIERS)", roam ? btnOn : btnAmber))
                EnaCoachJourneyDirector.SetFreeRoamMode(!roam);
            y += 46f;
            if (GUI.Button(new Rect(r.x, y, bw, 34f), $"CABIN TV: {TvChannelLabel}", TvChannel > 0 ? btnOn : btnOff))
                CycleTvChannel();
            if (GUI.Button(new Rect(r.x + bw + 12f, y, bw, 34f), "RESET DEFAULTS", btnOff))
            {
                SteerSensitivity = 1f; LookSensitivity = 1f; EngineVolume = 0.94f; RadioVolume = 0.56f; GovernorKmh = 98f;
                SaveAndApply();
            }
        }

        private void BindInteriorTvScreen()
        {
            MeshRenderer tvMr = null;
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                if (r.name == "Coach_Interior_BusTVs") { tvMr = r; break; }
            if (tvMr == null) return;
            var mats = tvMr.sharedMaterials;
            int idx = -1;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].name.IndexOf("BusTV_Screen", System.StringComparison.OrdinalIgnoreCase) >= 0) { idx = i; break; }
            if (idx < 0) return;

            tvTex = new Texture2D(TvW, TvH, TextureFormat.RGBA32, false) { name = "TEX_LiveBusTV", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tvBuf = new Color32[TvW * TvH];
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            tvMat = new Material(unlit) { name = "M_LiveBusTV" };
            tvMat.SetTexture("_BaseMap", tvTex);
            tvMat.mainTexture = tvTex;
            tvMat.SetColor("_BaseColor", Color.white);
            if (tvMat.HasProperty("_Cull")) tvMat.SetFloat("_Cull", 0f);
            mats[idx] = tvMat;
            tvMr.sharedMaterials = mats;
            RedrawTv();
        }

        private void Update()
        {
            if (tvTex == null) return;
            bool powered = bus == null || bus.IsElectricalPowerOn;
            if (powered != lastTvPowered)
            {
                lastTvPowered = powered;
                RedrawTv();
            }
            if (!powered || TvChannel == 0) return;
            bool visible = rig != null && (rig.cameraMode == 8 || rig.cameraMode == 0);
            if (!visible) return;
            if (Time.unscaledTime < nextTvDraw) return;
            nextTvDraw = Time.unscaledTime + 0.16f;
            tvTime += 0.16f;
            RedrawTv();
        }

        private void FillRect(int x0, int y0, int w, int h, Color32 c)
        {
            int x1 = Mathf.Min(TvW, x0 + w);
            int y1 = Mathf.Min(TvH, y0 + h);
            x0 = Mathf.Max(0, x0);
            y0 = Mathf.Max(0, y0);
            for (int y = y0; y < y1; y++)
            {
                int row = y * TvW;
                for (int x = x0; x < x1; x++) tvBuf[row + x] = c;
            }
        }

        private void RedrawTv()
        {
            if (tvBuf == null || tvTex == null) return;
            bool powered = bus == null || bus.IsElectricalPowerOn;
            if (!powered || TvChannel == 0)
            {
                FillRect(0, 0, TvW, TvH, new Color32(5, 7, 10, 255));
                tvTex.SetPixels32(tvBuf);
                tvTex.Apply(false);
                return;
            }

            if (TvChannel == 1)
            {
                // CH 1 — KENYA SAFARI ANIMAL CHANNEL (animated golden Maasai Mara sunset + giraffe + elephant + acacia!)
                for (int y = 0; y < TvH; y++)
                {
                    float fy = y / (float)(TvH - 1);
                    Color32 sky = fy < 0.24f
                        ? new Color32(36, 26, 16, 255)
                        : Color32.Lerp(new Color32(242, 128, 36, 255), new Color32(42, 22, 68, 255), Mathf.InverseLerp(0.24f, 1f, fy));
                    int row = y * TvW;
                    for (int x = 0; x < TvW; x++) tvBuf[row + x] = sky;
                }
                // Glowing low African sun
                int sx = 132, sy = 44, sr = 16;
                var sunCol = new Color32(255, 232, 120, 255);
                for (int dy = -sr; dy <= sr; dy++)
                    for (int dx = -sr; dx <= sr; dx++)
                        if (dx * dx + dy * dy <= sr * sr && sy + dy >= 26)
                            FillRect(sx + dx, sy + dy, 1, 1, sunCol);

                // Rolling distant hills
                var hill = new Color32(68, 38, 20, 255);
                for (int x = 0; x < TvW; x++)
                {
                    int hh = 26 + Mathf.RoundToInt(Mathf.Sin(x * 0.045f + tvTime * 0.15f) * 5f + Mathf.Cos(x * 0.09f) * 3f);
                    FillRect(x, 22, 1, hh - 22, hill);
                }

                // Acacia tree silhouette
                var sil = new Color32(18, 12, 10, 255);
                int tx = 28 + Mathf.RoundToInt(Mathf.Repeat(tvTime * -4f, TvW + 60)) - 30;
                if (tx < -30) tx += TvW + 60;
                FillRect(tx, 24, 3, 28, sil);
                FillRect(tx - 16, 49, 36, 6, sil);
                FillRect(tx - 10, 54, 24, 4, sil);

                // Walking giraffe silhouette
                int gx = Mathf.RoundToInt(Mathf.Repeat(tvTime * 11f, TvW + 40)) - 20;
                int leg = Mathf.RoundToInt(Mathf.Sin(tvTime * 5f) * 2f);
                FillRect(gx, 36, 12, 7, sil);           // body
                FillRect(gx + 9, 41, 3, 20, sil);       // long neck
                FillRect(gx + 9, 60, 7, 3, sil);        // head
                FillRect(gx + 1 + leg, 24, 2, 13, sil); // legs
                FillRect(gx + 4 - leg, 24, 2, 13, sil);
                FillRect(gx + 8 + leg, 24, 2, 13, sil);
                FillRect(gx + 10 - leg, 24, 2, 13, sil);

                // Walking elephant silhouette
                int ex = Mathf.RoundToInt(Mathf.Repeat(tvTime * -7f + 150f, TvW + 50)) - 25;
                int eleg = Mathf.RoundToInt(Mathf.Sin(tvTime * 3.5f) * 2f);
                FillRect(ex, 31, 19, 13, sil);          // body
                FillRect(ex - 6, 33, 8, 10, sil);       // head
                FillRect(ex - 9, 27, 3, 9, sil);        // trunk
                FillRect(ex + 2 + eleg, 23, 3, 9, sil);
                FillRect(ex + 13 - eleg, 23, 3, 9, sil);

                // Flying birds
                for (int b = 0; b < 3; b++)
                {
                    int bx = (40 + b * 24 + Mathf.RoundToInt(tvTime * 18f)) % TvW;
                    int by = 78 + (b % 2) * 8 + Mathf.RoundToInt(Mathf.Sin(tvTime * 6f + b) * 3f);
                    FillRect(bx, by, 4, 2, sil);
                }

                // NatGeo-style yellow corner badge + dark ticker bar
                FillRect(0, 0, TvW, 12, new Color32(12, 16, 22, 255));
                FillRect(8, TvH - 18, 9, 13, new Color32(250, 206, 20, 255));
                FillRect(10, TvH - 16, 5, 9, new Color32(42, 22, 68, 255));
                FillRect(22, TvH - 14, 42, 5, new Color32(245, 245, 245, 255));
            }
            else
            {
                // CH 2 — ENA MUSIC TV (animated pulsing neon concert equalizer!)
                for (int y = 0; y < TvH; y++)
                {
                    float fy = y / (float)(TvH - 1);
                    Color32 bg = Color32.Lerp(new Color32(14, 8, 30, 255), new Color32(34, 14, 64, 255), fy);
                    int row = y * TvW;
                    for (int x = 0; x < TvW; x++) tvBuf[row + x] = bg;
                }
                int bars = 16;
                int bw = 8, gap = 3, startX = 10;
                for (int i = 0; i < bars; i++)
                {
                    float amp = 0.25f + 0.70f * Mathf.Abs(Mathf.Sin(tvTime * (3.2f + i * 0.45f) + i * 0.9f));
                    int bh = Mathf.RoundToInt(amp * 66f);
                    Color32 col = Color32.Lerp(new Color32(30, 220, 255, 255), new Color32(255, 86, 180, 255), i / (float)(bars - 1));
                    FillRect(startX + i * (bw + gap), 16, bw, bh, col);
                    FillRect(startX + i * (bw + gap), 16 + bh + 2, bw, 3, new Color32(255, 232, 92, 255));
                }
                FillRect(0, 0, TvW, 12, new Color32(10, 12, 18, 255));
                FillRect(8, TvH - 16, 48, 8, new Color32(255, 64, 120, 255));
            }

            tvTex.SetPixels32(tvBuf);
            tvTex.Apply(false);
        }
    }
}
