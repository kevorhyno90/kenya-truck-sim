using System.Collections.Generic;
using TMPro;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim
{
    /// <summary>
    /// Bus Simulator Indonesia (BUSSID) + Kenyan Express Coach Customization & Live 3D Mod System!
    /// Attached to every playable vehicle in the fleet:
    ///  - 8 High-Craft BUSSID & Kenyan Express Liveries (metallic clearcoat tinting without touching glass/lights/wheels)
    ///  - Animated BUSSID Roof Strobe LED Lightbar ([U] toggle on highway or in 3D Garage!)
    ///  - Heavy Chrome Front Bullbar + Twin Rally Fog Lamps
    ///  - Underbody Nganya / BUSSID Street Neon Glow (5 selectable colors, lights tarmac at Dusk/Night!)
    ///  - Live Dynamic Front LED Route Destination Board (auto-displays your real next Kenyan town!)
    ///  - Persists your custom build cleanly in PlayerPrefs across restarts!
    /// </summary>
    public class KenyaBussidBusCustomizer : MonoBehaviour
    {
        public struct LiveryPreset
        {
            public string name;
            public Color primary;
            public Color accent;
            public string tagline;
        }

        public static readonly LiveryPreset[] Liveries =
        {
            new LiveryPreset { name = "SAVANNA ROYAL BURGUNDY", primary = new Color(0.54f, 0.06f, 0.11f), accent = new Color(0.95f, 0.74f, 0.14f), tagline = "SAVANNA EXPRESS VIP" },
            new LiveryPreset { name = "ENA EXECUTIVE PEARL",    primary = new Color(0.92f, 0.93f, 0.95f), accent = new Color(0.78f, 0.12f, 0.12f), tagline = "ENA COACH EXPRESS" },
            new LiveryPreset { name = "COASTLINE OCEAN VIP",    primary = new Color(0.06f, 0.34f, 0.68f), accent = new Color(0.98f, 0.78f, 0.10f), tagline = "MOMBASA COASTLINE" },
            new LiveryPreset { name = "HIGHLAND EMERALD",       primary = new Color(0.07f, 0.44f, 0.22f), accent = new Color(0.94f, 0.76f, 0.16f), tagline = "KERICHO HIGHLAND" },
            new LiveryPreset { name = "BUSSID NUSANTARA BLUE",  primary = new Color(0.08f, 0.42f, 0.84f), accent = new Color(0.98f, 0.48f, 0.08f), tagline = "NUSANTARA JETBUS" },
            new LiveryPreset { name = "NAIROBI NGANYA GOLD",    primary = new Color(0.90f, 0.60f, 0.06f), accent = new Color(0.76f, 0.10f, 0.16f), tagline = "NGANYA 254 STREET" },
            new LiveryPreset { name = "TRANS-RIFT MIDNIGHT",    primary = new Color(0.11f, 0.13f, 0.18f), accent = new Color(0.12f, 0.86f, 0.98f), tagline = "NIGHT EXPRESS VIP" },
            new LiveryPreset { name = "KENYA PRIDE EDITION",    primary = new Color(0.74f, 0.10f, 0.12f), accent = new Color(0.08f, 0.50f, 0.24f), tagline = "KENYA NATIONAL VIP" }
        };

        public static readonly (string name, Color col)[] NeonColors =
        {
            ("ELECTRIC CYAN",   new Color(0.08f, 0.90f, 1.00f)),
            ("NGANYA AMBER",    new Color(1.00f, 0.68f, 0.08f)),
            ("ROYAL CRIMSON",   new Color(1.00f, 0.14f, 0.24f)),
            ("SAVANNA EMERALD", new Color(0.12f, 0.96f, 0.42f)),
            ("ULTRA VIOLET",    new Color(0.72f, 0.24f, 1.00f))
        };

        public static readonly (string name, Color tint, float metallic, float smooth)[] WheelFinishes =
        {
            ("FACTORY ALLOY",    Color.white,                     0.70f, 0.72f),
            ("CHROME VIP RIM",   new Color(0.95f, 0.97f, 1.00f),  0.96f, 0.94f),
            ("NGANYA GOLD RIM",  new Color(0.98f, 0.78f, 0.22f),  0.92f, 0.88f),
            ("STEALTH MIDNIGHT", new Color(0.16f, 0.18f, 0.22f),  0.65f, 0.78f)
        };

        public static readonly string[] LedRoutePresets =
        {
            "AUTO GPS ROUTE",
            "NAIROBI EXPRESSWAY VIP",
            "SUPER METRO EXPRESS",
            "NGANYA 254 RONGA",
            "JKIA AIRPORT SHUTTLE",
            "KENYA COASTLINE VIP"
        };

        public int LiveryIndex { get; private set; }
        public bool HasStrobeBar { get; private set; } = true;
        public bool StrobeActive { get; private set; }
        public bool HasBullbar { get; private set; }
        public bool HasUnderbodyNeon { get; private set; }
        public int NeonColorIndex { get; private set; }
        public int WheelFinishIndex { get; private set; }
        public int LedPresetIndex { get; private set; }

        private KenyaStreetVehicle vehicle;
        private Transform modRoot;
        private GameObject strobeBarObj;
        private GameObject bullbarObj;
        private GameObject neonGroupObj;
        private Light neonGroundLight;
        private readonly List<Renderer> strobeModules = new List<Renderer>(12);
        private readonly List<Renderer> neonStrips = new List<Renderer>(4);
        private TextMeshPro dynamicLedText;
        private MaterialPropertyBlock mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private float ledUpdateTimer;
        private string lastLedText;
        private bool built;

        private string PrefPrefix => $"KenyaBussidMod_{name}_";

        private void Awake()
        {
            vehicle = GetComponent<KenyaStreetVehicle>();
            mpb = new MaterialPropertyBlock();
        }

        private void Start()
        {
            BuildModHardware();
            LoadSavedMods();
        }

        private void BuildModHardware()
        {
            if (built || vehicle == null) return;
            built = true;

            // Compute exact local vehicle hull bounds from BoxCollider so mods fit EVERY bus/matatu/lorry cleanly!
            float halfW = vehicle.isCoach ? 1.24f : 1.02f;
            float fullH = vehicle.isCoach ? 3.55f : 2.55f;
            float halfL = vehicle.isCoach ? 6.55f : 3.60f;
            var bc = GetComponent<BoxCollider>();
            if (bc != null)
            {
                halfW = Mathf.Clamp(bc.size.x * 0.5f, 0.92f, 1.36f);
                halfL = Mathf.Clamp(bc.size.z * 0.5f, 2.55f, 7.35f);
                fullH = Mathf.Clamp(bc.center.y + bc.size.y * 0.5f, 2.15f, 3.85f);
            }

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material matBlack  = MakeModMat(lit, "BussidMod_Black",  new Color(0.08f, 0.09f, 0.11f), 0.45f, 0.40f, Color.black);
            Material matChrome = MakeModMat(lit, "BussidMod_Chrome", new Color(0.88f, 0.91f, 0.94f), 0.94f, 0.92f, Color.black);
            Material matLamp   = MakeModMat(lit, "BussidMod_Fog",    new Color(1.0f, 0.94f, 0.78f),  0.85f, 0.10f, new Color(1.0f, 0.90f, 0.65f) * 2.4f);
            Material matStrobe = MakeModMat(lit, "BussidMod_Strobe", new Color(0.95f, 0.96f, 0.98f), 0.90f, 0.10f, Color.black);
            Material matNeon   = MakeModMat(lit, "BussidMod_Neon",   new Color(0.08f, 0.90f, 1.0f),  0.75f, 0.0f,  new Color(0.08f, 0.90f, 1.0f) * 3.0f);

            modRoot = new GameObject("BussidAccessoriesRoot").transform;
            modRoot.SetParent(transform, false);

            // 1. BUSSID ANIMATED ROOF STROBE LED BAR (10 sweeping multicolor LED cells above windshield!)
            strobeBarObj = new GameObject("BussidRoofStrobeBar");
            strobeBarObj.transform.SetParent(modRoot, false);
            bool isDoubleDecker = name.IndexOf("Marcopolo", System.StringComparison.OrdinalIgnoreCase) >= 0;
            float barW = halfW * (isDoubleDecker ? 1.44f : 1.62f);
            float barY = isDoubleDecker ? 3.62f : (fullH + 0.04f);
            float barZ = isDoubleDecker ? (halfL - 1.60f) : (halfL - 0.55f);
            AddPart("StrobeHousing", strobeBarObj.transform, new Vector3(0f, barY, barZ), new Vector3(barW, 0.11f, 0.18f), matBlack);
            strobeModules.Clear();
            const int cellCount = 10;
            for (int i = 0; i < cellCount; i++)
            {
                float fx = Mathf.Lerp(-barW * 0.44f, barW * 0.44f, i / (float)(cellCount - 1));
                var cell = AddPart($"StrobeCell_{i}", strobeBarObj.transform, new Vector3(fx, barY, barZ + 0.095f), new Vector3(barW * 0.075f, 0.075f, 0.03f), matStrobe);
                strobeModules.Add(cell.GetComponent<Renderer>());
            }

            // 2. HEAVY CHROME FRONT BULLBAR + TWIN RALLY FOG LAMPS
            bullbarObj = new GameObject("BussidChromeBullbar");
            bullbarObj.transform.SetParent(modRoot, false);
            float bbZ = halfL + 0.14f;
            float bbW = halfW * 1.42f;
            AddPart("BullbarLower", bullbarObj.transform, new Vector3(0f, 0.52f, bbZ), new Vector3(bbW, 0.075f, 0.075f), matChrome);
            AddPart("BullbarUpper", bullbarObj.transform, new Vector3(0f, 0.96f, bbZ), new Vector3(bbW * 0.92f, 0.075f, 0.075f), matChrome);
            AddPart("BullbarUprightL", bullbarObj.transform, new Vector3(-bbW * 0.30f, 0.74f, bbZ), new Vector3(0.08f, 0.50f, 0.08f), matChrome);
            AddPart("BullbarUprightR", bullbarObj.transform, new Vector3( bbW * 0.30f, 0.74f, bbZ), new Vector3(0.08f, 0.50f, 0.08f), matChrome);
            AddPart("BullbarSideL", bullbarObj.transform, new Vector3(-bbW * 0.48f, 0.74f, bbZ - 0.05f), new Vector3(0.065f, 0.46f, 0.065f), matChrome);
            AddPart("BullbarSideR", bullbarObj.transform, new Vector3( bbW * 0.48f, 0.74f, bbZ - 0.05f), new Vector3(0.065f, 0.46f, 0.065f), matChrome);
            AddPart("RallyFogL", bullbarObj.transform, new Vector3(-bbW * 0.16f, 1.07f, bbZ + 0.02f), new Vector3(0.18f, 0.14f, 0.10f), matLamp);
            AddPart("RallyFogR", bullbarObj.transform, new Vector3( bbW * 0.16f, 1.07f, bbZ + 0.02f), new Vector3(0.18f, 0.14f, 0.10f), matLamp);

            // 3. BUSSID / NGANYA UNDERBODY STREET NEON GLOW!
            neonGroupObj = new GameObject("BussidUnderbodyNeon");
            neonGroupObj.transform.SetParent(modRoot, false);
            neonStrips.Clear();
            neonStrips.Add(AddPart("NeonLeft",  neonGroupObj.transform, new Vector3(-halfW + 0.08f, 0.34f, 0f), new Vector3(0.06f, 0.05f, halfL * 1.48f), matNeon).GetComponent<Renderer>());
            neonStrips.Add(AddPart("NeonRight", neonGroupObj.transform, new Vector3( halfW - 0.08f, 0.34f, 0f), new Vector3(0.06f, 0.05f, halfL * 1.48f), matNeon).GetComponent<Renderer>());
            neonStrips.Add(AddPart("NeonFront", neonGroupObj.transform, new Vector3(0f, 0.34f, halfL - 0.25f),  new Vector3(halfW * 1.55f, 0.05f, 0.06f), matNeon).GetComponent<Renderer>());
            neonStrips.Add(AddPart("NeonRear",  neonGroupObj.transform, new Vector3(0f, 0.34f, -halfL + 0.25f), new Vector3(halfW * 1.55f, 0.05f, 0.06f), matNeon).GetComponent<Renderer>());

            var nlGo = new GameObject("NeonGroundGlow");
            nlGo.transform.SetParent(neonGroupObj.transform, false);
            nlGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            neonGroundLight = nlGo.AddComponent<Light>();
            neonGroundLight.type = LightType.Point;
            neonGroundLight.range = vehicle.isCoach ? 11f : 7.5f;
            neonGroundLight.intensity = 4.2f;
            neonGroundLight.shadows = LightShadows.None;

            // 4. Bind to existing LED route text if present on this coach (or create sleek subtle brow readout)
            foreach (var tmp in GetComponentsInChildren<TextMeshPro>(true))
            {
                if (tmp.name.Contains("LedRoute") || tmp.name.Contains("Dest"))
                {
                    dynamicLedText = tmp;
                    dynamicLedText.enableAutoSizing = false;
                    dynamicLedText.fontSize = 0.85f;
                    dynamicLedText.textWrappingMode = TextWrappingModes.NoWrap;
                    dynamicLedText.overflowMode = TextOverflowModes.Truncate;
                    dynamicLedText.rectTransform.sizeDelta = new Vector2(1.96f, 0.24f);
                    lastLedText = dynamicLedText.text;
                    break;
                }
            }
        }

        private void Update()
        {
            var loop = StreetGameLoop.Instance;
            bool rwActive = RealWorld.KenyaRealWorldDriveController.IsDrivingActive && RealWorld.KenyaRealWorldDriveController.ActiveVehicleStatic == vehicle;
            bool isActive = (loop != null && loop.ActiveVehicle == vehicle) || rwActive;
            bool running = (loop != null && loop.State == StreetGameLoop.RunState.Running) || rwActive;
            if (isActive && running && WasStrobeKeyPressed())
            {
                ToggleStrobeActive(showToast: true);
            }

            // Animate BUSSID Roof Strobe LED Sweep Pattern!
            if (strobeBarObj != null && strobeBarObj.activeSelf && strobeModules.Count > 0)
            {
                float t = Time.time * 9.5f;
                int sweepIdx = Mathf.FloorToInt(t) % strobeModules.Count;
                int mirrorIdx = (strobeModules.Count - 1) - sweepIdx;
                bool policePulse = (Mathf.FloorToInt(Time.time * 8f) % 2) == 0;

                for (int i = 0; i < strobeModules.Count; i++)
                {
                    var r = strobeModules[i];
                    if (r == null) continue;
                    Color emis = Color.black;
                    if (StrobeActive)
                    {
                        bool lit = (i == sweepIdx || i == mirrorIdx);
                        if (lit)
                        {
                            emis = (i < strobeModules.Count / 2)
                                ? (policePulse ? new Color(1.0f, 0.68f, 0.06f) * 4.5f : new Color(0.10f, 0.80f, 1.0f) * 4.5f)
                                : (policePulse ? new Color(0.10f, 0.80f, 1.0f) * 4.5f : new Color(1.0f, 0.68f, 0.06f) * 4.5f);
                        }
                        else if ((i % 2 == 0) == policePulse)
                        {
                            emis = new Color(1.0f, 0.72f, 0.12f) * 1.1f;
                        }
                    }
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor(EmissionColorId, emis);
                    r.SetPropertyBlock(mpb);
                }
            }

            // Update Front Coach LED Route Board every 1.2s with real live Kenyan destination!
            if (dynamicLedText != null && isActive)
            {
                ledUpdateTimer -= Time.deltaTime;
                if (ledUpdateTimer <= 0f)
                {
                    ledUpdateTimer = 1.2f;
                    var gps = KenyaGpsRouteGuide.Instance;
                    string sacco = KenyaBusCareerManager.Instance != null
                        ? KenyaBusCareerManager.Instance.SaccoName
                        : Liveries[Mathf.Clamp(LiveryIndex, 0, Liveries.Length - 1)].tagline;
                    string nextStop = gps != null
                        ? gps.NextStopName
                        : (rwActive ? RealWorld.KenyaRealWorldDriveController.CurrentPlaceLabelStatic : "NAIROBI");
                    string dest = gps != null
                        ? gps.FinalDestinationName
                        : (rwActive ? RealWorld.KenyaRealWorldDriveController.CurrentRouteDestinationStatic : "MOMBASA");
                    string shortStop = nextStop != null && nextStop.Length > 14 ? nextStop.Split(',')[0].Trim() : (nextStop ?? "NAIROBI");
                    string shortDest = dest != null && dest.Length > 14 ? dest.Split(',')[0].Trim() : (dest ?? "MOMBASA");
                    string shortSacco = sacco != null && sacco.Length > 14 ? sacco.Substring(0, 14).Trim() : (sacco ?? "ENA EXPRESS");
                    string nextLedText = LedPresetIndex > 0 && LedPresetIndex < LedRoutePresets.Length
                        ? $"{LedRoutePresets[LedPresetIndex]}  •  {shortDest}"
                        : $"{shortSacco} • {shortStop} -> {shortDest}";
                    if (!string.Equals(nextLedText, lastLedText, System.StringComparison.Ordinal))
                    {
                        lastLedText = nextLedText;
                        dynamicLedText.text = nextLedText;
                    }
                }
            }
        }

        public void SetLivery(int index, bool save = true)
        {
            LiveryIndex = ((index % Liveries.Length) + Liveries.Length) % Liveries.Length;
            var preset = Liveries[LiveryIndex];
            if (vehicle != null && LiveryIndex > 0)
            {
                vehicle.ApplySaccoPaintLivery(preset.primary);
            }
            else if (vehicle != null)
            {
                // Index 0 restores clean factory/Savanna Burgundy paint cleanly
                ClearCustomPaintPropertyBlocks();
            }
            if (save) SaveMods();
        }

        public void SetStrobeInstalled(bool installed, bool save = true)
        {
            HasStrobeBar = installed;
            if (strobeBarObj != null) strobeBarObj.SetActive(HasStrobeBar);
            if (!HasStrobeBar) StrobeActive = false;
            if (save) SaveMods();
        }

        public void ToggleStrobeActive(bool showToast = true)
        {
            if (!HasStrobeBar)
            {
                SetStrobeInstalled(true, save: true);
            }
            StrobeActive = !StrobeActive;
            KenyaStreetAudio.Instance?.PlayUiClick();
            if (showToast)
            {
                string msg = StrobeActive ? "BUSSID ROOF STROBES [F9]: ON" : "BUSSID ROOF STROBES [F9]: OFF";
                if (StreetGameLoop.Instance?.hud != null) StreetGameLoop.Instance.hud.ShowToast(msg);
                else RealWorld.KenyaRealWorldDriveController.ShowGlobalToast(msg);
            }
            SaveMods();
        }

        public void SetBullbar(bool installed, bool save = true)
        {
            HasBullbar = installed;
            if (bullbarObj != null) bullbarObj.SetActive(HasBullbar);
            if (save) SaveMods();
        }

        public void SetUnderbodyNeon(bool installed, int colorIdx = -1, bool save = true)
        {
            HasUnderbodyNeon = installed;
            if (colorIdx >= 0) NeonColorIndex = colorIdx % NeonColors.Length;
            if (neonGroupObj != null) neonGroupObj.SetActive(HasUnderbodyNeon);
            Color col = NeonColors[Mathf.Clamp(NeonColorIndex, 0, NeonColors.Length - 1)].col;
            for (int i = 0; i < neonStrips.Count; i++)
            {
                if (neonStrips[i] == null) continue;
                neonStrips[i].GetPropertyBlock(mpb);
                mpb.SetColor(BaseColorId, col);
                mpb.SetColor(EmissionColorId, col * 3.4f);
                neonStrips[i].SetPropertyBlock(mpb);
            }
            if (neonGroundLight != null)
            {
                neonGroundLight.color = col;
                neonGroundLight.enabled = HasUnderbodyNeon;
            }
            if (save) SaveMods();
        }

        public void CycleNeonColor()
        {
            NeonColorIndex = (NeonColorIndex + 1) % NeonColors.Length;
            SetUnderbodyNeon(true, NeonColorIndex, save: true);
        }

        public void SetWheelFinish(int index, bool save = true)
        {
            WheelFinishIndex = ((index % WheelFinishes.Length) + WheelFinishes.Length) % WheelFinishes.Length;
            if (vehicle != null && vehicle.wheels != null)
            {
                var wf = WheelFinishes[WheelFinishIndex];
                var wMpb = new MaterialPropertyBlock();
                for (int i = 0; i < vehicle.wheels.Length; i++)
                {
                    var wm = vehicle.wheels[i]?.visualMesh;
                    if (wm == null) continue;
                    foreach (var r in wm.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null) continue;
                        string mn = r.sharedMaterial != null ? r.sharedMaterial.name.ToLowerInvariant() : "";
                        // Apply finish cleanly to rim/hub/alloy materials while keeping rubber tires dark!
                        bool isTire = mn.Contains("tire") || mn.Contains("tyre") || mn.Contains("rubber");
                        if (isTire) continue;
                        if (WheelFinishIndex == 0)
                        {
                            r.SetPropertyBlock(new MaterialPropertyBlock());
                        }
                        else
                        {
                            r.GetPropertyBlock(wMpb);
                            wMpb.SetColor(BaseColorId, wf.tint);
                            r.SetPropertyBlock(wMpb);
                        }
                    }
                }
            }
            if (save) SaveMods();
        }

        public void SetLedPreset(int index, bool save = true)
        {
            LedPresetIndex = ((index % LedRoutePresets.Length) + LedRoutePresets.Length) % LedRoutePresets.Length;
            ledUpdateTimer = 0f; // Force immediate LED sign refresh!
            if (save) SaveMods();
        }

        private void ClearCustomPaintPropertyBlocks()
        {
            var empty = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || (modRoot != null && r.transform.IsChildOf(modRoot))) continue;
                r.SetPropertyBlock(empty);
            }
        }

        private void LoadSavedMods()
        {
            int savedLiv = PlayerPrefs.GetInt(PrefPrefix + "Livery", 0);
            bool savedStrobe = PlayerPrefs.GetInt(PrefPrefix + "Strobe", 1) == 1;
            bool savedStrobeOn = PlayerPrefs.GetInt(PrefPrefix + "StrobeOn", 0) == 1;
            bool savedBull = PlayerPrefs.GetInt(PrefPrefix + "Bullbar", 0) == 1;
            bool savedNeon = PlayerPrefs.GetInt(PrefPrefix + "Neon", 0) == 1;
            int savedNeonCol = PlayerPrefs.GetInt(PrefPrefix + "NeonCol", 0);
            int savedWheel = PlayerPrefs.GetInt(PrefPrefix + "WheelFinish", 0);
            int savedLed = PlayerPrefs.GetInt(PrefPrefix + "LedPreset", 0);

            SetLivery(savedLiv, save: false);
            SetStrobeInstalled(savedStrobe, save: false);
            StrobeActive = savedStrobe && savedStrobeOn;
            SetBullbar(savedBull, save: false);
            SetUnderbodyNeon(savedNeon, savedNeonCol, save: false);
            SetWheelFinish(savedWheel, save: false);
            SetLedPreset(savedLed, save: false);
        }

        private void SaveMods()
        {
            PlayerPrefs.SetInt(PrefPrefix + "Livery", LiveryIndex);
            PlayerPrefs.SetInt(PrefPrefix + "Strobe", HasStrobeBar ? 1 : 0);
            PlayerPrefs.SetInt(PrefPrefix + "StrobeOn", StrobeActive ? 1 : 0);
            PlayerPrefs.SetInt(PrefPrefix + "Bullbar", HasBullbar ? 1 : 0);
            PlayerPrefs.SetInt(PrefPrefix + "Neon", HasUnderbodyNeon ? 1 : 0);
            PlayerPrefs.SetInt(PrefPrefix + "NeonCol", NeonColorIndex);
            PlayerPrefs.SetInt(PrefPrefix + "WheelFinish", WheelFinishIndex);
            PlayerPrefs.SetInt(PrefPrefix + "LedPreset", LedPresetIndex);
            PlayerPrefs.Save();
        }

        private static GameObject AddPart(string partName, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static Material MakeModMat(Shader sh, string n, Color baseCol, float smooth, float metal, Color emis)
        {
            var m = new Material(sh) { name = n };
            m.SetColor("_BaseColor", baseCol);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emis.maxColorComponent > 0.01f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emis);
            }
            return m;
        }

        private static bool WasStrobeKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.f9Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F9);
#endif
        }
    }
}
