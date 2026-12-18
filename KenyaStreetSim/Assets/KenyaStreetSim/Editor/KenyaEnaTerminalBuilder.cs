using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

#pragma warning disable IDE0130
namespace KenyaStreetSim.Editor
#pragma warning restore IDE0130
{
    /// <summary>
    /// Builds authentic, presentable, 100% OFF-ROAD ENA Coach Booking Offices, Parcel Depots &amp;
    /// ETS2-style wide drive-through Flagship Mega-Terminals across all 47 Kenyan towns (zero cramped kiosks,
    /// zero narrow 90-degree front-wall choke points, zero road overlap!).
    /// - 6 Flagship ETS2 Mega-Terminals (Nairobi Wakulima HQ, Mombasa Mwembe Tayari, Kisii Paramount,
    ///   Migori Main Stage, Kisumu Melona House, Busia Border Stage): spacious open-front 44x96m drive-through
    ///   compound with dual 24m-wide overhead arches, 41m-wide flared highway slip-lanes, 14.6m obstacle-free
    ///   central boulevard, 2-story terminal building (Ticketing, Waiting Lounge, Parcels, Departures Board),
    ///   5 neatly parked + 1 live animated one-way sister ENA Coach Marcopolo G7 twin buses (each with its own
    ///   unique Kenyan number plate — never KDL 166V!), and glowing NEON-GREEN player Bay 1.
    /// - All other 41 towns: airy open-front 30x64m drive-through ENA Coach Booking &amp; Parcel Office compound
    ///   with a continuous 76m flared highway apron, dual 18m overhead arches (GateIN/GateOUT on all 47 hubs!),
    ///   parked twin G7 sister coach on Regional Hubs &amp; Major Cities, and glowing neon-green player Bay 1.
    /// </summary>
    public static class KenyaEnaTerminalBuilder
    {
        public const string PlayerPlateNumber = "KDL 166V";

        private const string FallbackCoachPath = "Assets/KenyaStreetSim/ImportedModels/OwnedFleet/ENA_Coach_Custom_001.glb";
        private const string FallbackCoachPath2 = "Assets/KenyaStreetSim/ImportedModels/OwnedFleet/Savanna_Express_Coach_2026.glb";

        // 20 reserved authentic Kenyan NTSA plates for the live highway twin sister ENA Coach fleet (never KDL 166V, no I/O/Q)
        public static readonly string[] HighwaySisterPlates =
        {
            "KDK 412B", "KDL 809M", "KDM 234R", "KDN 517C", "KDP 903K",
            "KDJ 678T", "KDL 351H", "KDM 742F", "KDN 186W", "KDP 629N",
            "KDH 495J", "KDJ 830L", "KDL 594P", "KDM 118V", "KDN 963E",
            "KDP 307G", "KDK 761X", "KDL 228S", "KDM 482A", "KDN 715D",
        };

        private static readonly string[] KenyanSeries =
        {
            "KDA", "KDB", "KDC", "KDD", "KDE", "KDF", "KDG",
            "KDH", "KDJ", "KDK", "KDL", "KDM", "KDN", "KDP",
        };

        private static readonly char[] KenyanSuffixLetters = "ABCDEFGHJKLMNPRSTUVWXYZ".ToCharArray();

        public readonly struct OfficeInfo
        {
            public readonly string title;
            public readonly string address;
            public readonly bool isFlagship;
            public OfficeInfo(string title, string address, bool isFlagship = false)
            {
                this.title = title;
                this.address = address;
                this.isFlagship = isFlagship;
            }
        }

        // Verified real-world ENA Coach Kenya booking office locations
        private static readonly Dictionary<int, OfficeInfo> Offices = new()
        {
            [0]  = new("ENA COACH HQ — WAKULIMA HOUSE",    "KPCU BLDG • HAILE SELASSIE AVE, NAIROBI", true),
            [38] = new("ENA COACH — MWEMBE TAYARI",        "MAJENGO (OPP. KCB BANK), MOMBASA",        true),
            [9]  = new("ENA COACH — KISII TERMINAL",       "PARAMOUNT BLDG • TOWN CENTRE, KISII",     true),
            [13] = new("ENA COACH — MIGORI TERMINAL",      "MIGORI MAIN STAGE • A1 HIGHWAY",          true),
            [23] = new("ENA COACH — KISUMU TERMINAL",      "MELONA HOUSE • OGINGA ODINGA ST, KISUMU", true),
            [46] = new("ENA COACH — BUSIA TERMINAL",       "BUSIA MAIN STAGE • BUSIA–KISUMU RD",      true),

            [1]  = new("ENA COACH — THIKA OFFICE",         "THIKA MAIN STAGE • A2 SUPERHIGHWAY"),
            [2]  = new("ENA COACH — MAI MAHIU OFFICE",     "MAI MAHIU JUNCTION • B3/C88"),
            [3]  = new("ENA COACH — NAROK OFFICE",         "MARA POINT • B3 HIGHWAY, NAROK"),
            [4]  = new("ENA COACH — BOMET OFFICE",         "BOMET MAIN STAGE • B3"),
            [6]  = new("ENA COACH — SOTIK OFFICE",         "SOTIK STAGE • B3 HIGHLANDS"),
            [8]  = new("ENA COACH — KEROKA OFFICE",        "KEROKA MARKET STAGE • B3"),
            [11] = new("ENA COACH — RONGO OFFICE",         "RONGO MAIN STAGE • A1"),
            [12] = new("ENA COACH — AWENDO OFFICE",        "AWENDO STAGE • A1 HIGHWAY"),
            [17] = new("ENA COACH — HOMA BAY OFFICE",      "OPP. EASY COACH • HOMA BAY TOWN"),
            [20] = new("ENA COACH — SONDU OFFICE",         "SONDU MARKET STAGE • A1"),
            [22] = new("ENA COACH — AHERO OFFICE",         "AHERO JUNCTION • A1/B1"),
            [25] = new("ENA COACH — KAKAMEGA OFFICE",      "KOTECHA HOSTELS (OPP. NALA HOSP.)"),
            [26] = new("ENA COACH — WEBUYE OFFICE",        "WEBUYE STAGE • A1/A104"),
            [28] = new("ENA COACH — KITALE OFFICE",        "KITALE MAIN STAGE • A1"),
            [29] = new("ENA COACH — BUNGOMA OFFICE",       "ANTONIOS HOTEL BLDG • BUNGOMA"),
            [30] = new("ENA COACH — MALABA OFFICE",        "MALABA BORDER STAGE • A104"),
            [31] = new("ENA COACH — NAIVASHA OFFICE",      "NAIVASHA MAIN STAGE • A104"),
            [32] = new("ENA COACH — NAKURU OFFICE",        "KFA BUILDING (NEAR RUBIS) • NAKURU"),
            [34] = new("ENA COACH — KERICHO OFFICE",       "MWANANCHI BUILDING • KERICHO"),
            [35] = new("ENA COACH — ELDORET OFFICE",       "ELDORET MAIN TERMINAL • A104"),
            [36] = new("ENA COACH — MTITO ANDEI OFFICE",   "MTITO ANDEI STAGE • A109"),
            [37] = new("ENA COACH — VOI OFFICE",           "VOI TOWN STAGE • A109"),
            [40] = new("ENA COACH — MALINDI OFFICE",       "MALINDI MAIN STAGE • B8"),
        };

        public static bool IsFlagshipHub(int hubIndex) => Offices.TryGetValue(hubIndex, out var info) && info.isFlagship;

        public static OfficeInfo GetOfficeInfo(int hubIndex, string hubName)
        {
            if (Offices.TryGetValue(hubIndex, out var info)) return info;
            return new OfficeInfo($"ENA COACH — {hubName.ToUpperInvariant()}", $"{hubName.ToUpperInvariant()} BOOKING & PARCEL OFFICE");
        }

        private static GameObject cachedTwinG7Prefab;
        private static GameObject[] cachedSeatedPax;
        private static Material cachedPlateWhite;
        private static Material cachedPlateYellow;
        private static Material cachedPlateBorder;
        private static bool assetsLoaded;
        private static readonly HashSet<string> UsedTerminalPlates = new(StringComparer.OrdinalIgnoreCase);
        private static int plateCursor;

        private static void EnsureAssets()
        {
            if (assetsLoaded) return;
            assetsLoaded = true;
            cachedTwinG7Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnaCoachG7Builder.PrefabPath)
                              ?? AssetDatabase.LoadAssetAtPath<GameObject>(FallbackCoachPath)
                              ?? AssetDatabase.LoadAssetAtPath<GameObject>(FallbackCoachPath2);
            cachedSeatedPax = new GameObject[8];
            for (int i = 0; i < 8; i++)
                cachedSeatedPax[i] = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Pax_Seated_{i}.glb");

            EnsurePlateMaterials();
            var parcelLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            KenyaRegionalParcelCatalog.EditorMaterialFactory = (key, col, sm, mt) => MakeMat("KParcel_" + key, parcelLit, col, sm, mt);
        }

        private static void EnsurePlateMaterials()
        {
            if (cachedPlateWhite != null && cachedPlateYellow != null && cachedPlateBorder != null) return;
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            cachedPlateWhite  = MakeMat("ENA_PlateWhiteFront", urpLit, new Color(0.96f, 0.96f, 0.95f, 1f), 0.35f, 0.02f);
            cachedPlateYellow = MakeMat("ENA_PlateYellowRear", urpLit, new Color(0.96f, 0.78f, 0.10f, 1f), 0.38f, 0.02f);
            cachedPlateBorder = MakeMat("ENA_PlateBorderBlk",  urpLit, new Color(0.06f, 0.06f, 0.07f, 1f), 0.25f, 0.08f);
        }

        public static void ResetCache()
        {
            assetsLoaded = false;
            cachedTwinG7Prefab = null;
            cachedSeatedPax = null;
            cachedPlateWhite = null;
            cachedPlateYellow = null;
            cachedPlateBorder = null;
            plateCursor = 0;
            UsedTerminalPlates.Clear();
            UsedTerminalPlates.Add(PlayerPlateNumber);
            for (int i = 0; i < HighwaySisterPlates.Length; i++)
                UsedTerminalPlates.Add(HighwaySisterPlates[i]);
        }

        public static string NextUniqueTerminalPlate()
        {
            if (UsedTerminalPlates.Count == 0)
            {
                UsedTerminalPlates.Add(PlayerPlateNumber);
                for (int i = 0; i < HighwaySisterPlates.Length; i++)
                    UsedTerminalPlates.Add(HighwaySisterPlates[i]);
            }
            for (int attempt = 0; attempt < 10000; attempt++)
            {
                int idx = plateCursor++;
                string series = KenyanSeries[(idx * 5 + 3) % KenyanSeries.Length];
                int num = 104 + ((idx * 173 + 61) % 883);
                char suf = KenyanSuffixLetters[(idx * 7 + 2) % KenyanSuffixLetters.Length];
                string plate = $"{series} {num:000}{suf}";
                if (UsedTerminalPlates.Add(plate)) return plate;
            }
            return $"KDP {900 + (plateCursor++ % 99)}Z";
        }

        /// <summary>
        /// Builds an exact visual copy of the player's 8K ENA Coach Marcopolo Paradiso G7 1200 with a custom
        /// Kenyan number plate (crisp white single-line front, yellow stacked 2-line rear — original KDL 166V
        /// removed). Strips all driving scripts, cameras, audio, lights, WheelColliders, colliders, Rigidbody
        /// and heavy cabin internals. Measures plate bounds unparented at world origin so sloped/rotated
        /// terminals get razor-aligned plates. Shared by both highway AI twins and all 47 station terminals!
        /// </summary>
        public static GameObject BuildTwinEnaCoach(
            Transform parent, string name, GameObject g7Prefab, string plateNumber,
            bool addCollider, out Transform[] wheelPivots,
            Vector3 localPos = default, float localYaw = 0f)
        {
            wheelPivots = Array.Empty<Transform>();
            if (g7Prefab == null) return null;
            EnsurePlateMaterials();

            // Instantiate UNPARENTED at world origin so original plate bounds are strictly axis-aligned
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(g7Prefab);
            if (PrefabUtility.IsPartOfPrefabInstance(inst))
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = name;
            inst.transform.SetParent(null, false);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            inst.transform.localScale = Vector3.one;

            foreach (var mb in inst.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
            foreach (var cam in inst.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(cam);
            foreach (var al in inst.GetComponentsInChildren<AudioListener>(true)) Object.DestroyImmediate(al);
            foreach (var src in inst.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(src);
            foreach (var lt in inst.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(lt);
            foreach (var wc in inst.GetComponentsInChildren<WheelCollider>(true)) Object.DestroyImmediate(wc);
            foreach (var col in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
            foreach (var rb in inst.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);

            bool hasFrontPlate = false, hasRearPlate = false;
            Bounds frontB = new(new Vector3(0f, 0.56f, 6.96f), new Vector3(0.56f, 0.14f, 0.04f));
            Bounds rearB = new(new Vector3(0f, 0.62f, -6.96f), new Vector3(0.36f, 0.22f, 0.04f));
            var toDelete = new List<GameObject>();
            var wheels = new List<Transform>(6);

            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t == inst.transform) continue;
                string n = t.name;
                if (n == "Front_LicensePlate_KDL166V")
                {
                    var r = t.GetComponentInChildren<Renderer>(true);
                    if (r != null) { frontB = r.bounds; hasFrontPlate = true; }
                    toDelete.Add(t.gameObject);
                    continue;
                }
                if (n == "Rear_LicensePlate_KDL166V")
                {
                    var r = t.GetComponentInChildren<Renderer>(true);
                    if (r != null) { rearB = r.bounds; hasRearPlate = true; }
                    toDelete.Add(t.gameObject);
                    continue;
                }
                if (n.StartsWith("VisPivot_Wheel_", StringComparison.Ordinal))
                {
                    wheels.Add(t);
                    continue;
                }
                if (n == "WheelColliders" || n == "CabinCameraAnchor" || n == "CockpitCameraAnchor" ||
                    n == "Coach_PassengerCabin_44Seats" || n == "Coach_Interior_BusTVs" ||
                    n == "Coach_Luxury_DriverSeat" || n == "Driver_Window_PleatedCurtain" ||
                    n == "Decal_Interior_Sunstrip_ENA_Coach" || n == "Control_ParkBrake_Lever" ||
                    n.StartsWith("Dash_", StringComparison.Ordinal) ||
                    n.StartsWith("Steering", StringComparison.Ordinal) ||
                    n.StartsWith("Interior_", StringComparison.Ordinal))
                {
                    toDelete.Add(t.gameObject);
                }
            }
            for (int i = 0; i < toDelete.Count; i++)
                if (toDelete[i] != null) Object.DestroyImmediate(toDelete[i]);

            // Front plate: crisp white single-line Kenyan plate
            float fw = hasFrontPlate ? Mathf.Clamp(frontB.size.x + 0.06f, 0.52f, 0.72f) : 0.60f;
            float fh = hasFrontPlate ? Mathf.Clamp(frontB.size.y + 0.04f, 0.13f, 0.20f) : 0.16f;
            Vector3 fCenter = hasFrontPlate ? new Vector3(frontB.center.x, frontB.center.y, frontB.max.z + 0.018f) : new Vector3(0f, 0.56f, 6.97f);
            var fPlate = new GameObject("PlateOverlay_Front").transform;
            fPlate.SetParent(inst.transform, false);
            fPlate.localPosition = fCenter;
            PlateBox("PlateOverlay_FrameF", fPlate, new Vector3(0f, 0f, -0.008f), new Vector3(fw + 0.025f, fh + 0.022f, 0.012f), cachedPlateBorder);
            PlateBox("PlateOverlay_BoardF", fPlate, Vector3.zero, new Vector3(fw, fh, 0.014f), cachedPlateWhite);
            var fTmp = CreatePlateText("PlateOverlay_TxtF", fPlate, plateNumber, new Vector3(0f, 0f, 0.012f), new Vector2(fw - 0.02f, fh - 0.01f), 1.15f, Quaternion.Euler(0f, 180f, 0f), noWrap: true);
            fTmp.fontSizeMin = 0.50f;
            fTmp.fontSizeMax = 1.80f;

            // Rear plate: crisp Kenyan yellow stacked 2-line plate
            string rearStacked = plateNumber.Replace(" ", "\n");
            float rw = hasRearPlate ? Mathf.Clamp(rearB.size.x + 0.05f, 0.30f, 0.50f) : 0.38f;
            float rh = hasRearPlate ? Mathf.Clamp(rearB.size.y + 0.05f, 0.20f, 0.32f) : 0.24f;
            Vector3 rCenter = hasRearPlate ? new Vector3(rearB.center.x, rearB.center.y, rearB.min.z - 0.018f) : new Vector3(0f, 0.62f, -6.97f);
            var rPlate = new GameObject("PlateOverlay_Rear").transform;
            rPlate.SetParent(inst.transform, false);
            rPlate.localPosition = rCenter;
            PlateBox("PlateOverlay_FrameR", rPlate, new Vector3(0f, 0f, 0.008f), new Vector3(rw + 0.025f, rh + 0.022f, 0.012f), cachedPlateBorder);
            PlateBox("PlateOverlay_BoardR", rPlate, Vector3.zero, new Vector3(rw, rh, 0.014f), cachedPlateYellow);
            var rTmp = CreatePlateText("PlateOverlay_TxtR", rPlate, rearStacked, new Vector3(0f, 0f, -0.012f), new Vector2(rw - 0.02f, rh - 0.02f), 0.95f, Quaternion.identity, noWrap: false);
            rTmp.lineSpacing = -18f;
            rTmp.fontSizeMin = 0.45f;
            rTmp.fontSizeMax = 1.60f;

            var wiperNormal = new Vector3(0f, 0.378f, 0.926f).normalized;
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                if (t.name == "Wiper_L") t.localRotation *= Quaternion.AngleAxis( 66f, wiperNormal);
                else if (t.name == "Wiper_R") t.localRotation *= Quaternion.AngleAxis(-66f, wiperNormal);
            }
            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }

            if (addCollider)
            {
                var box = inst.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 1.92f, 0f);
                box.size = new Vector3(2.60f, 3.80f, 13.95f);
            }

            if (parent != null)
            {
                inst.transform.SetParent(parent, false);
                inst.transform.localPosition = localPos;
                inst.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);
                inst.transform.localScale = Vector3.one;
            }

            wheelPivots = wheels.ToArray();
            return inst;
        }

        private static void PlateBox(string name, Transform parent, Vector3 lp, Vector3 sc, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localScale = sc;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
        }

        private static TextMeshPro CreatePlateText(string name, Transform parent, string txt, Vector3 lp, Vector2 sz, float fs, Quaternion rot, bool noWrap)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = rot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = txt;
            tmp.fontSize = fs;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.black;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = noWrap ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
            tmp.enableAutoSizing = true;
            tmp.rectTransform.sizeDelta = sz;
            return tmp;
        }

        public static void BuildTerminalIntoStage(
            GameObject stageGo, BusStageZone zone, Transform depAnchor,
            KenyaNetworkData.TownHub hub, int hubIdx,
            Material matTarmac, Material matConcrete, Material matCabro, Material matPlaster,
            Material matGlass, Material matWhite, Material matSteel,
            Func<Transform, string, Vector3, float, int, KenyaPedestrianAI> spawnPedestrian,
            Action<Transform> tintLoaderVest)
        {
            EnsureAssets();
            var info = GetOfficeInfo(hubIdx, hub.name);
            bool flagship = info.isFlagship;
            zone.stageName = $"{info.title} ({hub.name})";

            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            var matEnaOrange = MakeMat("ENA_Term_Orange", urpLit, new Color(0.92f, 0.36f, 0.04f, 1f), 0.42f, 0.06f);
            var matEnaNavy   = MakeMat("ENA_Term_Navy",   urpLit, new Color(0.08f, 0.14f, 0.28f, 1f), 0.34f, 0.10f);
            var matWallCream = MakeMat("ENA_Term_Cream",  urpLit, new Color(0.82f, 0.80f, 0.76f, 1f), 0.10f, 0.00f);
            var matBenchWood = MakeMat("ENA_Term_Wood",   urpLit, new Color(0.42f, 0.26f, 0.14f, 1f), 0.26f, 0.02f);
            var matParcel    = MakeMat("ENA_Term_Parcel", urpLit, new Color(0.72f, 0.52f, 0.30f, 1f), 0.14f, 0.00f);
            var matDarkTrim  = MakeMat("ENA_Term_Dark",   urpLit, new Color(0.11f, 0.12f, 0.14f, 1f), 0.28f, 0.12f);
            var matNeonGreen = MakeMat("ENA_Term_NeonGreen", urpLit, new Color(0.10f, 0.84f, 0.38f, 1f), 0.45f, 0.05f, new Color(0.08f, 0.72f, 0.32f) * 1.3f);
            var matBayPad    = MakeMat("ENA_Term_BayPad", urpLit, new Color(0.12f, 0.18f, 0.15f, 1f), 0.18f, 0.02f);
            var matFenceWall = MakeMat("ENA_Term_Fence",  urpLit, new Color(0.64f, 0.63f, 0.60f, 1f), 0.08f, 0.00f);
            var matSafetyYel = MakeMat("ENA_Term_SafetyYel", urpLit, new Color(0.95f, 0.76f, 0.08f, 1f), 0.28f, 0.02f);
            var matPlanterGr = MakeMat("ENA_Term_Planter", urpLit, new Color(0.18f, 0.42f, 0.16f, 1f), 0.12f, 0.00f);
            var matLampWarm  = MakeMat("ENA_Term_FloodGlow", urpLit, new Color(1.00f, 0.95f, 0.80f, 1f), 0.80f, 0.00f, new Color(1.00f, 0.92f, 0.72f) * 1.6f);

            var root = stageGo.transform;

            if (flagship)
            {
                BuildFlagshipMegaTerminal(root, zone, depAnchor, hub, hubIdx, info,
                    matTarmac, matConcrete, matCabro, matPlaster, matGlass, matWhite, matSteel,
                    matEnaOrange, matEnaNavy, matWallCream, matBenchWood, matParcel, matDarkTrim,
                    matNeonGreen, matBayPad, matFenceWall, matSafetyYel, matPlanterGr, matLampWarm,
                    spawnPedestrian, tintLoaderVest);
            }
            else
            {
                BuildStandardBookingOffice(root, zone, depAnchor, hub, hubIdx, info,
                    matTarmac, matConcrete, matCabro, matPlaster, matGlass, matWhite, matSteel,
                    matEnaOrange, matEnaNavy, matWallCream, matBenchWood, matParcel, matDarkTrim,
                    matNeonGreen, matBayPad, matFenceWall, matSafetyYel, matLampWarm,
                    spawnPedestrian, tintLoaderVest);
            }
        }

        // =========================================================================
        // 1. FLAGSHIP ETS2-STYLE DRIVE-THROUGH MEGA-TERMINAL (6 hubs: Nairobi, Mombasa, Kisii, Migori, Kisumu, Busia)
        //    44m deep (X = -22..+22) x 96m long (Z = -48..+48), +X faces highway!
        //    - NO solid WallFrontMid blocking entry/exit or sightlines!
        //    - HUGE 24m-wide GateIN (z=-33) & GateOUT (z=+33) + 41m flared highway slip-lanes!
        //    - MASSIVE 14.6m obstacle-free central drive-through boulevard (X = +1.2..+15.8)!
        //    - Row A platform bays (X = -1.2): BAY 1 (Player, z=+18.5), BAY 2..4 (3 parked twin G7s)
        //    - Row C outer holding bays (X = +17.8): BAY 5..6 (2 parked twin G7s, clear of both gates!)
        //    - 1 live animated one-way shuttle (X = +12.2, z = -40 -> +38, twin G7 with spinning wheels!)
        // =========================================================================
        private static void BuildFlagshipMegaTerminal(
            Transform root, BusStageZone zone, Transform depAnchor,
            KenyaNetworkData.TownHub hub, int hubIdx, OfficeInfo info,
            Material matTarmac, Material matConcrete, Material matCabro, Material matPlaster,
            Material matGlass, Material matWhite, Material matSteel,
            Material matOrange, Material matNavy, Material matCream, Material matWood, Material matParcel,
            Material matDark, Material matNeonGreen, Material matBayPad, Material matFence,
            Material matSafetyYel, Material matPlanter, Material matLampWarm,
            Func<Transform, string, Vector3, float, int, KenyaPedestrianAI> spawnPedestrian,
            Action<Transform> tintLoaderVest)
        {
            // Deep concrete foundation plinth anchoring the 44x96m compound into sloped Kenyan hills (zero floating!)
            Box("FoundationPlinth", root, new Vector3(0f, -2.55f, 0f), new Vector3(45f, 5.1f, 98f), matFence, collider: false);
            // Solid drivable concrete apron (top at localY = +0.10f)
            Box("YardDriveFloor", root, new Vector3(0f, -0.08f, 0f), new Vector3(44f, 0.36f, 96f), matConcrete, collider: true);
            // Wide dark-asphalt drive-through boulevard (X = +1.2..+15.8 = 14.6m obstacle-free!)
            Box("DriveLaneAsphalt", root, new Vector3(8.5f, 0.11f, 0f), new Vector3(14.6f, 0.02f, 94f), matTarmac, collider: false);

            // Raised cabro boarding concourse platform along the terminal building (edge at X = -3.40)
            Box("BoardingPlatform", root, new Vector3(-7.6f, 0.28f, 0f), new Vector3(8.4f, 0.38f, 78f), matCabro, collider: false);
            // Alternating yellow-black safety curb striping along platform edge
            BuildSafetyCurbStrip(root, "PlatCurb", -3.46f, 0.48f, -38f, 38f, 2.5f, 0.28f, matSafetyYel, matDark);

            // Presentable 2-Story ENA Coach Terminal Building (X = -16.6, W = 9.6m, L = 74m, H = 8.4m)
            Box("TerminalBody", root, new Vector3(-16.6f, 4.3f, 0f), new Vector3(9.6f, 8.4f, 74f), matPlaster ?? matCream, collider: true);
            Box("TerminalGlassGround", root, new Vector3(-11.72f, 2.2f, 0f), new Vector3(0.18f, 3.2f, 68f), matGlass, collider: false);
            Box("TerminalGlassUpper", root, new Vector3(-11.72f, 6.2f, 0f), new Vector3(0.18f, 2.6f, 68f), matGlass, collider: false);
            Box("TerminalBalconySlab", root, new Vector3(-11.3f, 4.25f, 0f), new Vector3(1.2f, 0.28f, 74.8f), matConcrete, collider: false);
            Box("TerminalFasciaOrange", root, new Vector3(-16.3f, 8.2f, 0f), new Vector3(10.6f, 1.45f, 75.2f), matOrange, collider: false);
            Box("TerminalFasciaNavy", root, new Vector3(-16.3f, 9.05f, 0f), new Vector3(10.8f, 0.45f, 75.4f), matNavy, collider: false);

            // High cantilevered passenger canopy (columns tucked back at X = -4.3, 0.9m behind curb -> zero mirror clips!)
            Box("CanopyRoof", root, new Vector3(-7.2f, 5.45f, 0f), new Vector3(10.8f, 0.34f, 76f), matCream, collider: false);
            Box("CanopyTrimOrange", root, new Vector3(-1.82f, 5.45f, 0f), new Vector3(0.28f, 0.56f, 76.2f), matOrange, collider: false);
            for (int p = -3; p <= 3; p++)
                Cyl($"CanopyCol_{p}", root, new Vector3(-4.3f, 2.75f, p * 11.4f), new Vector3(0.30f, 2.70f, 0.30f), matSteel);

            // Rooftop black Kentank water tanks
            for (int t = 0; t < 3; t++)
                Cyl($"Kentank_{t}", root, new Vector3(-18.2f, 9.65f, -18f + t * 2.4f), new Vector3(1.8f, 1.15f, 1.8f), matDark);

            // Hero signage + 3 distinct dedicated wings + digital LED departures board
            Sign("HeroSign", root, $"{info.title}\n<size=60%>{info.address}</size>", new Vector3(-10.9f, 8.2f, 0f), new Vector2(62f, 1.35f), 5.2f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            Sign("CanopySign", root, $"{info.title}  •  BOOKING  •  PARCELS  •  VIP LOUNGE", new Vector3(-1.60f, 5.45f, 0f), new Vector2(58f, 0.50f), 2.8f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            Box("TicketBoard", root, new Vector3(-11.58f, 4.0f, 21f), new Vector3(0.18f, 0.95f, 17f), matNavy, collider: false);
            Sign("TicketTxt", root, "TICKETING & BOOKING HALL\n<size=68%>M-PESA • SEAT RESERVATIONS</size>", new Vector3(-11.44f, 4.0f, 21f), new Vector2(16.5f, 0.88f), 2.3f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            Box("LoungeBoard", root, new Vector3(-11.58f, 4.0f, 0f), new Vector3(0.18f, 0.95f, 17f), matOrange, collider: false);
            Sign("LoungeTxt", root, "PASSENGER WAITING LOUNGE\n<size=68%>SEATING • DEPARTURES BOARD</size>", new Vector3(-11.44f, 4.0f, 0f), new Vector2(16.5f, 0.88f), 2.3f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            Box("ParcelBoard", root, new Vector3(-11.58f, 4.0f, -21f), new Vector3(0.18f, 0.95f, 17f), matNavy, collider: false);
            Sign("ParcelTxt", root, "PARCELS & COURIER OFFICE\n<size=68%>SEND & COLLECT • LOADING BAY</size>", new Vector3(-11.44f, 4.0f, -21f), new Vector2(16.5f, 0.88f), 2.3f, new Color(1f, 0.88f, 0.28f), Quaternion.Euler(0f, -90f, 0f));

            // Realistic LED Departures Board in waiting lounge
            Box("DepBoardFrame", root, new Vector3(-11.56f, 2.35f, 6.5f), new Vector3(0.18f, 1.85f, 4.6f), matDark, collider: false);
            string depList = "DEPARTURES\n<size=68%><color=#42FF7A>BAY 1  YOUR ROUTE   BOARDING</color>\nBAY 2  KISII EXP    ON TIME\nBAY 3  MOMBASA VIP  15 MIN\nBAY 4  KISUMU / BUS 30 MIN</size>";
            Sign("DepBoardTxt", root, depList, new Vector3(-11.42f, 2.35f, 6.5f), new Vector2(4.3f, 1.65f), 1.9f, new Color(1f, 0.84f, 0.22f), Quaternion.Euler(0f, -90f, 0f));

            // Parcel loading dock stacked brown courier cartons
            for (int px = 0; px < 4; px++)
                for (int py = 0; py < 2; py++)
                    Box($"CourierBox_{px}_{py}", root, new Vector3(-9.6f + (px % 2) * 0.72f, 0.72f + py * 0.48f, -18.5f - (px / 2) * 0.85f),
                        new Vector3(0.62f, 0.44f, 0.56f), matParcel, collider: false);

            // Rows of passenger waiting benches + seated Kenyan passengers under the covered lounge
            for (int b = 0; b < 8; b++)
            {
                float bz = -11.5f + b * 4.0f;
                Box($"BenchSeat_{b}", root, new Vector3(-8.4f, 0.90f, bz), new Vector3(0.62f, 0.12f, 2.75f), matWood, collider: false);
                Box($"BenchBack_{b}", root, new Vector3(-8.7f, 1.24f, bz), new Vector3(0.10f, 0.58f, 2.75f), matWood, collider: false);
                Box($"BenchLegL_{b}", root, new Vector3(-8.4f, 0.68f, bz - 1.05f), new Vector3(0.55f, 0.42f, 0.10f), matDark, collider: false);
                Box($"BenchLegR_{b}", root, new Vector3(-8.4f, 0.68f, bz + 1.05f), new Vector3(0.55f, 0.42f, 0.10f), matDark, collider: false);
                if (b < 7)
                    SpawnSeatedPassenger(root, new Vector3(-8.25f, 0.96f, bz + ((b % 2 == 0) ? -0.55f : 0.55f)), 90f, hubIdx * 17 + b);
                if (b % 2 == 0)
                    SpawnSeatedPassenger(root, new Vector3(-8.25f, 0.96f, bz + 0.65f), 86f, hubIdx * 31 + b + 5);
            }

            // Open-corner rear/side perimeter walls (stop at X = +8.0 so the front corners X = +8..+22 are 100% open & flared!)
            Box("WallNorth", root, new Vector3(-7.0f, 1.25f,  48.0f), new Vector3(30f, 2.3f, 0.55f), matFence, collider: true);
            Box("WallNorthBanner", root, new Vector3(0.5f, 1.55f, 47.62f), new Vector3(13.5f, 1.15f, 0.14f), matNavy, collider: false);
            Sign("WallNorthBannerTxt", root, "ENA COACH  •  EXIT RIGHT  >>", new Vector3(0.5f, 1.55f, 47.46f), new Vector2(12.8f, 0.95f), 3.4f, new Color(1f, 0.88f, 0.28f), Quaternion.identity);
            Box("WallSouth", root, new Vector3(-7.0f, 1.25f, -48.0f), new Vector3(30f, 2.3f, 0.55f), matFence, collider: true);
            // Low landscaped center frontage planter island between GateIN & GateOUT (NO high solid wall blocking sightlines!)
            Box("FrontPlanterCurb", root, new Vector3(21.1f, 0.36f, 0f), new Vector3(1.1f, 0.52f, 34f), matFence, collider: true);
            Box("FrontPlanterHedge", root, new Vector3(21.1f, 0.72f, 0f), new Vector3(0.75f, 0.38f, 32.8f), matPlanter, collider: false);

            // HUGE 24m-wide overhead branded ENA Coach Gate Arches (6.8m clearance, ZERO colliders on posts!)
            BuildGateArch(root, "GateIN",  21.0f, -33.0f, 24.0f, ">>  IN  •  ENA TERMINAL  >>", matOrange, matSteel);
            BuildGateArch(root, "GateOUT", 21.0f,  33.0f, 24.0f, ">>  OUT  •  EXIT  >>",        matNavy,   matSteel);

            // Crisp roadside advance pylon sign at south entrance corner (zero collider!)
            BuildAdvancePylon(root, new Vector3(20.6f, 0.10f, -46.2f), matOrange, matNavy, matSteel);

            // 4 tall perimeter stadium floodlight masts (zero colliders, emissive heads — zero extra realtime PointLights!)
            BuildFloodlightMast(root, "Flood_NW", new Vector3(-20.4f, 0.10f,  45.5f), matSteel, matDark, matLampWarm);
            BuildFloodlightMast(root, "Flood_SW", new Vector3(-20.4f, 0.10f, -45.5f), matSteel, matDark, matLampWarm);
            BuildFloodlightMast(root, "Flood_NE", new Vector3( 20.6f, 0.10f,  17.5f), matSteel, matDark, matLampWarm);
            BuildFloodlightMast(root, "Flood_SE", new Vector3( 20.6f, 0.10f, -17.5f), matSteel, matDark, matLampWarm);

            // Painted bay dividers & platform bay labels for Row A (Bays 1..4) and Row C (Bays 5..6)
            float[] bayZs = { 18.5f, 0.5f, -17.5f, -35.5f };
            for (int b = 0; b < bayZs.Length; b++)
            {
                Box($"BayLine_{b}", root, new Vector3(-1.2f, 0.12f, bayZs[b] - 9.0f), new Vector3(4.8f, 0.018f, 0.20f), matWhite, collider: false);
                Sign($"BayLbl_{b}", root, b == 0 ? "BAY 1\nYOUR SLOT" : $"BAY {b + 1}\nENA COACH",
                    new Vector3(-2.65f, 0.50f, bayZs[b]), new Vector2(3.8f, 1.2f), 2.1f,
                    b == 0 ? new Color(0.10f, 1f, 0.42f) : Color.white, Quaternion.Euler(90f, -90f, 0f));
            }
            // Outer holding bays (BAY 5 & 6) neat crisp border lines
            Box("BayLine_HoldS", root, new Vector3(17.8f, 0.12f, -17.2f), new Vector3(4.2f, 0.018f, 0.20f), matWhite, collider: false);
            Box("BayLine_HoldM", root, new Vector3(17.8f, 0.12f,   0.0f), new Vector3(4.2f, 0.018f, 0.20f), matWhite, collider: false);
            Box("BayLine_HoldN", root, new Vector3(17.8f, 0.12f,  17.2f), new Vector3(4.2f, 0.018f, 0.20f), matWhite, collider: false);
            Box("BayLine_HoldL", root, new Vector3(15.7f, 0.12f,   0.0f), new Vector3(0.20f, 0.018f, 34.4f), matSafetyYel, collider: false);

            // Painted directional ground guide arrows guiding smoothly from GateIN -> Boulevard -> BAY 1 -> GateOUT!
            PaintGroundGuideArrow(root, "Arr_In0",  new Vector3(19.5f, 0.128f, -33.0f), -90f, matWhite);
            PaintGroundGuideArrow(root, "Arr_In1",  new Vector3(13.0f, 0.128f, -31.5f), -45f, matWhite);
            PaintGroundGuideArrow(root, "Arr_Lane0",new Vector3( 6.8f, 0.128f, -20.0f),   0f, matWhite);
            PaintGroundGuideArrow(root, "Arr_Lane1",new Vector3( 6.8f, 0.128f,  -4.0f),   0f, matWhite);
            PaintGroundGuideArrow(root, "Arr_Bay1", new Vector3( 4.6f, 0.128f,  10.0f), -32f, matNeonGreen);
            PaintGroundGuideArrow(root, "Arr_Out0", new Vector3( 4.8f, 0.128f,  30.5f),  48f, matWhite);
            PaintGroundGuideArrow(root, "Arr_Out1", new Vector3(13.5f, 0.128f,  33.0f),  82f, matWhite);
            PaintGroundGuideArrow(root, "Arr_Out2", new Vector3(19.5f, 0.128f,  33.0f),  90f, matWhite);

            // Dashed center lane line down the 14.6m drive-through boulevard
            for (float dz = -38f; dz <= 38f; dz += 7.0f)
                Box($"LaneDash_{dz:0}", root, new Vector3(9.4f, 0.124f, dz), new Vector3(0.18f, 0.014f, 3.2f), matWhite, collider: false);

            // PLAYER'S DEDICATED ETS2 GLOWING NEON-GREEN BAY 1 (X = -1.2, Z = +18.5 — 22.5m open tarmac ahead & wide open right sweep to GateOUT!)
            Vector3 bay1 = new(-1.2f, 0.12f, 18.5f);
            BuildNeonGreenPlayerBay(root, zone, depAnchor, bay1, halfW: 2.15f, halfL: 7.45f, matBayPad, matNeonGreen);

            // 4 Neatly Parked Twin ENA Coach Marcopolo G7 Buses (exact copies of player's bus, DIFFERENT Kenyan number plates!)
            // Row A (platform departure line) — 4m gap between each coach, flush beside boarding curb!
            SpawnSisterEnaCoach(root, "SisterENA_Bay2", new Vector3(-1.2f, 0.10f,   0.5f), 0f, addCollider: true, out _);
            SpawnSisterEnaCoach(root, "SisterENA_Bay3", new Vector3(-1.2f, 0.10f, -17.5f), 0f, addCollider: true, out _);
            SpawnSisterEnaCoach(root, "SisterENA_Bay4", new Vector3(-1.2f, 0.10f, -35.5f), 0f, addCollider: true, out _);
            // Row C (outer VIP holding bay tucked neatly along the central planter, 100% clear of GateIN & GateOUT!)
            SpawnSisterEnaCoach(root, "SisterENA_Bay5", new Vector3(17.8f, 0.10f,  -9.0f), 0f, addCollider: true, out _);

            // 2 Staggered Live Animated Twin G7 Shuttles (one arriving in GateIN while the other departs out GateOUT — 6 twins total per flagship!)
            Vector3[] shuttleLoop =
            {
                new(34.0f, 0.10f, -82.0f), // 0: Highway south approach
                new(32.0f, 0.10f, -40.0f), // 1: SlipLane_IN turn-in
                new(21.0f, 0.10f, -33.0f), // 2: GateIN arch
                new(11.8f, 0.10f, -24.0f), // 3: Boulevard south entry
                new(11.8f, 0.10f,  -4.0f), // 4: Staging bay pause
                new(11.8f, 0.10f,  22.0f), // 5: Rolling past BAY 1 toward GateOUT
                new(21.0f, 0.10f,  33.0f), // 6: GateOUT arch
                new(32.0f, 0.10f,  44.0f), // 7: SlipLane_OUT merge
                new(34.0f, 0.10f,  86.0f), // 8: Highway north exit (loops cleanly to 0)
            };
            void AttachShuttle(string nm, int startWp, float phaseSec)
            {
                var go = SpawnSisterEnaCoach(root, nm, shuttleLoop[startWp], 0f, addCollider: false, out Transform[] wheels);
                if (go == null) return;
                var sh = go.AddComponent<EnaTerminalBusShuttle>();
                sh.localWaypoints = shuttleLoop;
                sh.startWaypointIndex = startWp;
                sh.bayPauseWaypointIndex = 4;
                sh.cruiseSpeedMs = 4.6f;
                sh.bayPauseSeconds = 12.0f;
                sh.phaseOffsetSeconds = phaseSec;
                sh.oneWayLoop = true;
                sh.wheelVisuals = wheels;
                sh.wheelRadius = 0.52f;
            }
            AttachShuttle("SisterENA_LiveShuttle_Depart", startWp: 4, phaseSec: 1.5f);
            AttachShuttle("SisterENA_LiveShuttle_Arrive", startWp: 1, phaseSec: 1.0f);

            // Standing waiting commuters, Station Manager + regional parcels, Bus Washer, talking pairs & strollers!
            WireCommutersAndLoader(root, zone, hubIdx, hub.tier, flagship: true, platformX: -4.2f, bayZ: 18.5f, count: 6, spawnPedestrian);

            // GIGANTIC 41m-wide flared, subdivided, elevation-conforming IN & OUT slip-lanes flush to highway edge!
            BuildCustomTerminalSlipLane(root, "SlipLane_IN",  20.6f, 48.0f, -47.5f, -18.5f, -55.0f, -14.0f, matTarmac);
            BuildCustomTerminalSlipLane(root, "SlipLane_OUT", 20.6f, 48.0f,  18.5f,  47.5f,  14.0f,  55.0f, matTarmac);
        }

        // =========================================================================
        // 2. STANDARD OPEN-FRONT DRIVE-THROUGH BOOKING & PARCEL OFFICE (ALL OTHER 41 TOWNS!)
        //    30m deep (X = -15..+15) x 64m long (Z = -32..+32), +X faces highway!
        //    NO front wall! Continuous 76m flared highway apron + GateIN/GateOUT on every single town!
        // =========================================================================
        private static void BuildStandardBookingOffice(
            Transform root, BusStageZone zone, Transform depAnchor,
            KenyaNetworkData.TownHub hub, int hubIdx, OfficeInfo info,
            Material matTarmac, Material matConcrete, Material matCabro, Material matPlaster,
            Material matGlass, Material matWhite, Material matSteel,
            Material matOrange, Material matNavy, Material matCream, Material matWood, Material matParcel,
            Material matDark, Material matNeonGreen, Material matBayPad, Material matFence,
            Material matSafetyYel, Material matLampWarm,
            Func<Transform, string, Vector3, float, int, KenyaPedestrianAI> spawnPedestrian,
            Action<Transform> tintLoaderVest)
        {
            Box("FoundationPlinth", root, new Vector3(0f, -2.45f, 0f), new Vector3(31f, 4.9f, 66f), matFence, collider: false);
            Box("YardDriveFloor", root, new Vector3(0f, -0.08f, 0f), new Vector3(30f, 0.36f, 64f), matConcrete, collider: true);
            Box("DriveLaneAsphalt", root, new Vector3(8.0f, 0.11f, 0f), new Vector3(13.0f, 0.02f, 62f), matTarmac, collider: false);

            Box("BoardingPlatform", root, new Vector3(-5.8f, 0.28f, 0f), new Vector3(4.4f, 0.36f, 48f), matCabro, collider: false);
            BuildSafetyCurbStrip(root, "PlatCurb", -3.66f, 0.47f, -23f, 23f, 2.4f, 0.24f, matSafetyYel, matDark);

            // Real presentable Booking & Parcel Office Building (X = -11.2, W = 6.4m, L = 44m, H = 5.4m)
            Box("OfficeBody", root, new Vector3(-11.2f, 2.8f, 0f), new Vector3(6.4f, 5.4f, 44f), matPlaster ?? matCream, collider: true);
            Box("OfficeGlass", root, new Vector3(-7.92f, 2.0f, 0f), new Vector3(0.16f, 2.6f, 38f), matGlass, collider: false);
            Box("OfficeFasciaOrange", root, new Vector3(-11.0f, 5.35f, 0f), new Vector3(7.0f, 1.15f, 44.8f), matOrange, collider: false);
            Box("OfficeFasciaNavy", root, new Vector3(-11.0f, 6.02f, 0f), new Vector3(7.2f, 0.34f, 45.0f), matNavy, collider: false);
            // High cantilevered canopy (columns tucked back at X = -4.3, roof at Y = 5.05m -> generous coach clearance!)
            Box("CanopyRoof", root, new Vector3(-6.0f, 5.05f, 0f), new Vector3(7.4f, 0.28f, 45f), matCream, collider: false);
            Box("CanopyTrim", root, new Vector3(-2.32f, 5.05f, 0f), new Vector3(0.22f, 0.44f, 45.2f), matOrange, collider: false);
            for (int p = -2; p <= 2; p++)
                Cyl($"CanopyCol_{p}", root, new Vector3(-4.3f, 2.55f, p * 9.8f), new Vector3(0.26f, 2.50f, 0.26f), matSteel);
            Cyl("Kentank_0", root, new Vector3(-12.2f, 6.6f, -12f), new Vector3(1.5f, 1.0f, 1.5f), matDark);

            // Real street/stage signage + Booking & Parcel sections
            Sign("OfficeSign", root, $"{info.title}\n<size=60%>{info.address}</size>", new Vector3(-7.4f, 5.35f, 0f), new Vector2(39f, 1.05f), 3.6f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            Sign("BookTxt", root, "TICKETS & BOOKING  •  WAITING LOUNGE", new Vector3(-7.78f, 3.65f, 9.5f), new Vector2(15f, 0.65f), 1.9f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            Sign("ParcelTxt", root, "PARCELS & COURIER OFFICE", new Vector3(-7.78f, 3.65f, -12.5f), new Vector2(13f, 0.65f), 1.9f, new Color(1f, 0.88f, 0.28f), Quaternion.Euler(0f, -90f, 0f));
            for (int px = 0; px < 3; px++)
                Box($"ParcelBox_{px}", root, new Vector3(-6.9f + (px % 2) * 0.6f, 0.70f + (px == 2 ? 0.45f : 0f), -12.5f), new Vector3(0.56f, 0.42f, 0.52f), matParcel, collider: false);

            // Real waiting benches & seated passengers
            for (int b = 0; b < 4; b++)
            {
                float bz = -5.0f + b * 4.4f;
                Box($"BenchSeat_{b}", root, new Vector3(-6.4f, 0.88f, bz), new Vector3(0.58f, 0.11f, 2.5f), matWood, collider: false);
                Box($"BenchBack_{b}", root, new Vector3(-6.68f, 1.20f, bz), new Vector3(0.10f, 0.52f, 2.5f), matWood, collider: false);
                if (b < 3)
                    SpawnSeatedPassenger(root, new Vector3(-6.25f, 0.94f, bz + ((b % 2 == 0) ? -0.45f : 0.45f)), 90f, hubIdx * 23 + b);
            }

            // Open-corner low end walls (stop at X = +2.0 so entire front X = +2..+15 is 100% open & corner-free! NO WallFrontMid!)
            Box("WallNorth", root, new Vector3(-6.5f, 0.95f,  32.0f), new Vector3(17f, 1.7f, 0.45f), matFence, collider: true);
            Box("WallNorthBanner", root, new Vector3(-1.8f, 1.20f, 31.68f), new Vector3(7.2f, 0.80f, 0.12f), matNavy, collider: false);
            Sign("WallNorthBannerTxt", root, "EXIT RIGHT >>", new Vector3(-1.8f, 1.20f, 31.54f), new Vector2(6.8f, 0.65f), 2.8f, new Color(1f, 0.88f, 0.28f), Quaternion.identity);
            Box("WallSouth", root, new Vector3(-6.5f, 0.95f, -32.0f), new Vector3(17f, 1.7f, 0.45f), matFence, collider: true);

            // Named GateIN & GateOUT with slim 18m-wide overhead arches (zero post colliders!) so GPS routes into ALL 47 towns!
            BuildGateArch(root, "GateIN",  14.2f, -21.0f, 18.0f, ">> IN • ENA >>",  matOrange, matSteel);
            BuildGateArch(root, "GateOUT", 14.2f,  21.0f, 18.0f, ">> OUT • EXIT >>", matNavy,   matSteel);

            // 2 corner floodlight masts (zero colliders)
            BuildFloodlightMast(root, "Flood_NW", new Vector3(-13.8f, 0.10f,  29.8f), matSteel, matDark, matLampWarm);
            BuildFloodlightMast(root, "Flood_SW", new Vector3(-13.8f, 0.10f, -29.8f), matSteel, matDark, matLampWarm);

            // Painted directional ground guide arrows
            PaintGroundGuideArrow(root, "Arr_In0",  new Vector3(11.5f, 0.128f, -20.0f), -48f, matWhite);
            PaintGroundGuideArrow(root, "Arr_Lane", new Vector3( 6.2f, 0.128f,  -4.0f),   0f, matWhite);
            PaintGroundGuideArrow(root, "Arr_Out0", new Vector3( 6.2f, 0.128f,  19.0f),  48f, matWhite);
            PaintGroundGuideArrow(root, "Arr_Out1", new Vector3(12.2f, 0.128f,  22.0f),  82f, matWhite);

            // Player's glowing neon-green BAY 1 + parked twin ENA G7 bus in BAY 2 on Regional Hubs / Major Cities
            Vector3 bay1 = new(-1.2f, 0.12f, 10.5f);
            BuildNeonGreenPlayerBay(root, zone, depAnchor, bay1, halfW: 2.15f, halfL: 7.45f, matBayPad, matNeonGreen);
            Box("BayLine_Mid", root, new Vector3(-1.2f, 0.12f, 0.0f), new Vector3(4.6f, 0.018f, 0.18f), matWhite, collider: false);
            if (hub.tier == KenyaNetworkData.TownTier.RegionalHub || hub.tier == KenyaNetworkData.TownTier.MajorCity)
            {
                SpawnSisterEnaCoach(root, "SisterENA_Bay2", new Vector3(-1.2f, 0.10f, -11.0f), 0f, addCollider: true, out _);
                Sign("BayLbl_2", root, "BAY 2\nENA COACH", new Vector3(-2.85f, 0.49f, -11.0f), new Vector2(3.6f, 1.1f), 2.0f, Color.white, Quaternion.Euler(90f, -90f, 0f));
            }

            WireCommutersAndLoader(root, zone, hubIdx, hub.tier, flagship: false, platformX: -4.4f, bayZ: 10.5f, count: 4, spawnPedestrian);

            // Continuous gigantic 76m-wide flared drive-through apron flush to the highway edge!
            BuildCustomTerminalSlipLane(root, "SlipLane_Apron", 13.8f, 44.0f, -31.5f, 31.5f, -38.0f, 38.0f, matTarmac);
        }

        private static void BuildNeonGreenPlayerBay(
            Transform root, BusStageZone zone, Transform depAnchor, Vector3 center, float halfW, float halfL,
            Material matPad, Material matNeon)
        {
            var pad = Box("StageFloorPad", root, center, new Vector3(halfW * 2f + 0.5f, 0.025f, halfL * 2f + 0.8f), matPad, collider: false);
            zone.floorPadRenderer = pad.GetComponent<Renderer>();
            zone.assignedBayLocalCenter = new Vector3(center.x, 0f, center.z);

            var guides = new List<Renderer>(12);
            void AddGuide(string nm, Vector3 lp, Vector3 sc)
            {
                var g = Box(nm, root, lp, sc, matNeon, collider: false);
                guides.Add(g.GetComponent<Renderer>());
            }

            float yLine = center.y + 0.03f;
            AddGuide("BayLineL", new(center.x - halfW, yLine, center.z), new(0.24f, 0.03f, halfL * 2f));
            AddGuide("BayLineR", new(center.x + halfW, yLine, center.z), new(0.24f, 0.03f, halfL * 2f));
            AddGuide("BayLineF", new(center.x, yLine, center.z + halfL), new(halfW * 2f + 0.24f, 0.03f, 0.24f));
            AddGuide("BayLineB", new(center.x, yLine, center.z - halfL), new(halfW * 2f + 0.24f, 0.03f, 0.24f));
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    AddGuide($"BayPost_{sx}_{sz}", new(center.x + sx * (halfW + 0.12f), center.y + 0.52f, center.z + sz * (halfL + 0.12f)), new(0.09f, 1.05f, 0.09f));
            zone.bayGuideRenderers = guides.ToArray();

            var beacon = Box("StageBeaconDiamond", root, new(center.x, center.y + 5.8f, center.z), new(0.58f, 0.58f, 0.58f), matNeon, collider: false);
            beacon.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
            zone.beaconVisual = beacon.transform;

            Sign("BayParkTxt", root, "BAY 1\nPARK HERE", new(center.x, yLine + 0.02f, center.z), new(halfW * 1.8f, 4.0f), 4.2f, new Color(0.14f, 1f, 0.46f), Quaternion.Euler(90f, 0f, 0f));

            depAnchor.localPosition = new Vector3(center.x, 0.30f, center.z);
            depAnchor.localRotation = Quaternion.identity;
        }

        private static GameObject SpawnSisterEnaCoach(
            Transform root, string baseName, Vector3 localPos, float localYaw,
            bool addCollider, out Transform[] wheelPivots)
        {
            wheelPivots = Array.Empty<Transform>();
            if (cachedTwinG7Prefab == null) return null;

            string plate = NextUniqueTerminalPlate();
            string cleanName = $"{baseName}_{plate.Replace(" ", "")}";
            return BuildTwinEnaCoach(root, cleanName, cachedTwinG7Prefab, plate, addCollider, out wheelPivots, localPos, localYaw);
        }

        private static void SpawnSeatedPassenger(Transform root, Vector3 localPos, float localYaw, int seed)
        {
            if (cachedSeatedPax == null) return;
            var prefab = cachedSeatedPax[Mathf.Abs(seed) % cachedSeatedPax.Length];
            if (prefab == null) return;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = $"WaitingSeatedPax_{seed}";
            inst.transform.SetParent(root, false);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);
            inst.transform.localScale = Vector3.one * 0.90f;
            inst.isStatic = true;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private static void WireCommutersAndLoader(
            Transform root, BusStageZone zone, int hubIdx, KenyaNetworkData.TownTier tier, bool flagship,
            float platformX, float bayZ, int count,
            Func<Transform, string, Vector3, float, int, KenyaPedestrianAI> spawnPedestrian)
        {
            if (spawnPedestrian == null) return;
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            var matMgrNavy   = MakeMat("ENA_Mgr_Navy",    urpLit, new Color(0.08f, 0.14f, 0.30f, 1f), 0.22f, 0.04f);
            var matMgrPants  = MakeMat("ENA_Mgr_Pants",   urpLit, new Color(0.10f, 0.11f, 0.14f, 1f), 0.18f, 0.02f);
            var matClipBoard = MakeMat("ENA_Mgr_Board",   urpLit, new Color(0.32f, 0.20f, 0.10f, 1f), 0.26f, 0.02f);
            var matPaper     = MakeMat("ENA_Mgr_Paper",   urpLit, new Color(0.95f, 0.96f, 0.94f, 1f), 0.14f, 0.00f);
            var matWashCyan  = MakeMat("ENA_Washer_Cyan", urpLit, new Color(0.06f, 0.56f, 0.80f, 1f), 0.24f, 0.02f);
            var matFoamWhite = MakeMat("ENA_Wash_Foam",   urpLit, new Color(0.96f, 0.98f, 1.00f, 1f), 0.32f, 0.00f);

            var list = new KenyaPedestrianAI[count];
            for (int c = 0; c < count; c++)
            {
                float zOff = Mathf.Lerp(-6.0f, 6.2f, count > 1 ? c / (float)(count - 1) : 0.5f);
                // Leave a clean pocket around Station Manager (zOff ~ 1.4)
                if (Mathf.Abs(zOff - 1.2f) < 1.1f) zOff += (zOff >= 1.2f ? 1.3f : -1.3f);
                var ped = spawnPedestrian(root, $"StationPax_{hubIdx}_{c}", new Vector3(platformX, 0.47f, bayZ + zOff), 90f, hubIdx * 13 + c);
                ped.mode = KenyaPedestrianAI.BehaviorMode.BusStageWaiter;
                ped.stageIndex = hubIdx;
                list[c] = ped;
            }
            zone.waitingCommuters = list;

            // 1. Station Manager (navy uniform, clipboard, opaque double-sided badge, stepped cleanly back from curb & lifted bay door!)
            var manager = spawnPedestrian(root, $"StationManager_{hubIdx}", new Vector3(platformX - 0.10f, 0.47f, bayZ + 1.4f), 90f, hubIdx * 19 + 3);
            manager.mode = KenyaPedestrianAI.BehaviorMode.BusStageWaiter;
            TintCharacterUniform(manager.transform, matMgrNavy, matMgrPants);
            var mgrTag = manager.gameObject.AddComponent<EnaStationManagerTag>();
            mgrTag.stage = zone;
            zone.stationManager = mgrTag;
            zone.luggageHelper = manager.transform;

            var clip = new GameObject("ManagerClipboard").transform;
            clip.SetParent(manager.transform, false);
            clip.localPosition = new Vector3(0.24f, 1.12f, 0.30f);
            clip.localRotation = Quaternion.Euler(42f, -14f, 0f);
            var cb = Box("Board", clip, Vector3.zero, new Vector3(0.22f, 0.30f, 0.02f), matClipBoard, collider: false);
            cb.isStatic = false;
            var cp = Box("Paper", clip, new Vector3(0f, 0f, -0.014f), new Vector3(0.18f, 0.25f, 0.008f), matPaper, collider: false);
            cp.isStatic = false;

            var badgeBg = Box("StationMgrLbl_Bg", manager.transform, new Vector3(0f, 2.08f, 0f), new Vector3(1.68f, 0.26f, 0.028f), matMgrNavy, collider: false);
            badgeBg.isStatic = false;
            Sign("StationMgrLbl_F", manager.transform, "STATION MANAGER", new Vector3(0f, 2.08f,  0.020f), new Vector2(1.62f, 0.24f), 1.25f, new Color(1f, 0.88f, 0.24f), Quaternion.Euler(0f, 180f, 0f));
            Sign("StationMgrLbl_B", manager.transform, "STATION MANAGER", new Vector3(0f, 2.08f, -0.020f), new Vector2(1.62f, 0.24f), 1.25f, new Color(1f, 0.88f, 0.24f), Quaternion.identity);

            // 2. Authentic Regional Kenyan Parcel Pile + carryable suitcase & signature regional parcel!
            var catalog = KenyaRegionalParcelCatalog.GetHubCatalog(hubIdx);
            var pile = new GameObject($"RegionalParcelPile_{hubIdx}").transform;
            pile.SetParent(root, false);
            pile.localPosition = new Vector3(platformX - 0.35f, 0.47f, bayZ - 0.55f);
            Vector2[] pileOffsets = { new(0f, 0f), new(-0.55f, 0.52f), new(0.08f, -0.68f), new(-0.62f, -0.28f), new(-0.22f, 0.96f) };
            for (int i = 0; i < catalog.Length && i < pileOffsets.Length; i++)
            {
                var prop = KenyaRegionalParcelCatalog.BuildCargoProp(catalog[i].kind, pile, $"RegCargo_{i}_{catalog[i].kind}", scale: 0.96f);
                prop.transform.localPosition = new Vector3(pileOffsets[i].x, 0f, pileOffsets[i].y);
                prop.transform.localRotation = Quaternion.Euler(0f, (hubIdx * 29 + i * 47) % 360, 0f);
            }
            zone.regionalParcelPile = pile;

            var suit = KenyaRegionalParcelCatalog.BuildCargoProp(KenyaRegionalParcelCatalog.CargoKind.Suitcase, root, $"BaySuitcase_{hubIdx}", scale: 0.90f);
            suit.transform.localPosition = new Vector3(platformX + 0.14f, 0.47f, bayZ + 2.45f);
            suit.transform.localRotation = Quaternion.Euler(0f, 18f, 0f);
            zone.luggageProp = suit.transform;

            var heroKind = catalog.Length > 0 ? catalog[0].kind : KenyaRegionalParcelCatalog.CargoKind.CourierCarton;
            var pHero = KenyaRegionalParcelCatalog.BuildCargoProp(heroKind, root, $"BayParcel_{hubIdx}", scale: 0.92f);
            pHero.transform.localPosition = new Vector3(platformX + 0.14f, 0.47f, bayZ + 0.70f);
            zone.parcelProp = pHero.transform;

            // 3. Major/Flagship/Regional Station Bus Washer (cyan coveralls + soapy bucket right ahead of BAY 1 curb!)
            bool isMajor = flagship || tier == KenyaNetworkData.TownTier.MajorCity || tier == KenyaNetworkData.TownTier.RegionalHub;
            if (isMajor)
            {
                var washer = spawnPedestrian(root, $"BusWasher_{hubIdx}", new Vector3(-2.15f, 0.10f, bayZ + 10.1f), 125f, hubIdx * 23 + 7);
                washer.mode = KenyaPedestrianAI.BehaviorMode.BusStageWaiter;
                TintCharacterUniform(washer.transform, matWashCyan, matWashCyan);
                var wAi = washer.gameObject.AddComponent<EnaStationWasherAI>();
                wAi.pedAi = washer;
                wAi.homeLocalPos = washer.transform.localPosition;
                wAi.homeLocalRot = washer.transform.localRotation;
                zone.busWasher = wAi;

                var bucket = new GameObject($"WashBucket_{hubIdx}").transform;
                bucket.SetParent(root, false);
                bucket.localPosition = new Vector3(-2.68f, 0.10f, bayZ + 10.55f);
                var bk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bk.name = "BucketBody";
                Object.DestroyImmediate(bk.GetComponent<Collider>());
                bk.transform.SetParent(bucket, false);
                bk.transform.localPosition = new Vector3(0f, 0.18f, 0f);
                bk.transform.localScale = new Vector3(0.36f, 0.18f, 0.36f);
                var bkr = bk.GetComponent<Renderer>(); bkr.sharedMaterial = matWashCyan; bkr.shadowCastingMode = ShadowCastingMode.Off;
                var fm = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                fm.name = "BucketFoam";
                Object.DestroyImmediate(fm.GetComponent<Collider>());
                fm.transform.SetParent(bucket, false);
                fm.transform.localPosition = new Vector3(0f, 0.36f, 0f);
                fm.transform.localScale = new Vector3(0.32f, 0.03f, 0.32f);
                var fmr = fm.GetComponent<Renderer>(); fmr.sharedMaterial = matFoamWhite; fmr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // 4. Living Station Crowd: Talking pairs + arriving/departing strollers strictly on raised platform (clear of bus lane!)
            float talkX = flagship ? -6.1f : -5.15f;
            float[] talkZs = flagship ? new[] { -2.5f, 10.5f } : (isMajor ? new[] { -1.8f } : Array.Empty<float>());
            for (int p = 0; p < talkZs.Length; p++)
            {
                var tA = spawnPedestrian(root, $"StationTalker_{hubIdx}_{p}A", new Vector3(talkX, 0.47f, talkZs[p] - 0.52f), 0f, hubIdx * 41 + p * 2);
                var tB = spawnPedestrian(root, $"StationTalker_{hubIdx}_{p}B", new Vector3(talkX, 0.47f, talkZs[p] + 0.52f), 180f, hubIdx * 41 + p * 2 + 1);
                tA.mode = KenyaPedestrianAI.BehaviorMode.StationTalking;
                tB.mode = KenyaPedestrianAI.BehaviorMode.StationTalking;
            }

            float strollX = flagship ? -5.35f : -4.90f;
            (float z0, float z1)[] strollSegs = flagship
                ? new[] { (-30.0f, -8.0f), (-4.0f, 15.0f), (12.0f, 33.0f) }
                : (isMajor ? new[] { (-18.0f, -1.0f), (2.0f, 19.0f) } : new[] { (-14.0f, 14.0f) });
            for (int s = 0; s < strollSegs.Length; s++)
            {
                float zMid = Mathf.Lerp(strollSegs[s].z0, strollSegs[s].z1, 0.25f + (s % 2) * 0.4f);
                var st = spawnPedestrian(root, $"StationStroller_{hubIdx}_{s}", new Vector3(strollX, 0.47f, zMid), 0f, hubIdx * 53 + s);
                st.mode = KenyaPedestrianAI.BehaviorMode.StationStroller;
                st.walkSpeed = 1.25f + (s % 3) * 0.14f;
                st.pointA = root.TransformPoint(new Vector3(strollX, 0.47f, strollSegs[s].z0));
                st.pointB = root.TransformPoint(new Vector3(strollX, 0.47f, strollSegs[s].z1));
            }
        }

        private static void TintCharacterUniform(Transform charRoot, Material matTop, Material matBottom)
        {
            foreach (var r in charRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string rn = r.name.ToLowerInvariant();
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null) continue;
                    string mn = mats[m].name.ToLowerInvariant();
                    if (mn.Contains("skin") || mn.Contains("hair") || mn.Contains("eye") || mn.Contains("teeth")) continue;
                    if (mn.Contains("cloth") || mn.Contains("shirt") || mn.Contains("jacket") || mn.Contains("pant") ||
                        mn.Contains("trouser") || mn.Contains("suit") || mn.Contains("vest") || mn.Contains("bot") || mn.Contains("top"))
                    {
                        bool isLeg = rn.Contains("leg") || rn.Contains("pant") || mn.Contains("bot") || mn.Contains("pant") || mn.Contains("trouser");
                        mats[m] = isLeg ? matBottom : matTop;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static void BuildGateArch(Transform root, string name, float x, float z, float clearWidth, string label, Material matBeam, Material matSteel)
        {
            var g = new GameObject(name).transform;
            g.SetParent(root, false);
            g.localPosition = new Vector3(x, 0f, z);
            float halfW = clearWidth * 0.5f;
            Box("PostL", g, new(0f, 3.4f, -halfW), new(0.50f, 6.8f, 0.50f), matSteel, collider: false);
            Box("PostR", g, new(0f, 3.4f,  halfW), new(0.50f, 6.8f, 0.50f), matSteel, collider: false);
            Box("Beam",  g, new(0f, 6.45f, 0f),    new(0.65f, 1.15f, clearWidth + 0.8f), matBeam, collider: false);
            Sign("TxtOut", g, label, new( 0.42f, 6.45f, 0f), new(clearWidth - 1.5f, 0.98f), 4.0f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            Sign("TxtIn",  g, label, new(-0.42f, 6.45f, 0f), new(clearWidth - 1.5f, 0.98f), 4.0f, Color.white, Quaternion.Euler(0f,  90f, 0f));
        }

        private static void BuildAdvancePylon(Transform root, Vector3 localPos, Material matOrange, Material matNavy, Material matSteel)
        {
            var p = new GameObject("AdvancePylon_IN").transform;
            p.SetParent(root, false);
            p.localPosition = localPos;
            Box("PylonBase", p, new(0f, 0.35f, 0f), new(1.1f, 0.7f, 1.1f), matSteel, collider: false);
            Box("PylonBody", p, new(0f, 3.6f,  0f), new(0.55f, 6.0f, 1.85f), matNavy, collider: false);
            Box("PylonTop",  p, new(0f, 5.8f,  0f), new(0.60f, 1.65f, 1.92f), matOrange, collider: false);
            Sign("PylonTxtS", p, "ENA\nCOACH\n<size=68%>STATION\nIN >></size>", new(0f, 4.1f, -0.98f), new(1.7f, 4.8f), 2.8f, Color.white, Quaternion.identity);
            Sign("PylonTxtE", p, "ENA\nCOACH\n<size=68%>IN >></size>", new(0.36f, 4.2f, 0f), new(1.6f, 4.4f), 2.6f, Color.white, Quaternion.Euler(0f, -90f, 0f));
        }

        private static void BuildFloodlightMast(Transform root, string name, Vector3 localPos, Material matSteel, Material matDark, Material matGlow)
        {
            var m = new GameObject(name).transform;
            m.SetParent(root, false);
            m.localPosition = localPos;
            Cyl("Pole", m, new(0f, 6.2f, 0f), new(0.28f, 6.2f, 0.28f), matSteel);
            Box("CrossArm", m, new(0f, 12.3f, 0f), new(0.24f, 0.24f, 2.2f), matDark, collider: false);
            Box("LampL", m, new(0f, 12.55f, -0.65f), new(0.45f, 0.28f, 0.55f), matGlow, collider: false);
            Box("LampR", m, new(0f, 12.55f,  0.65f), new(0.45f, 0.28f, 0.55f), matGlow, collider: false);
        }

        private static void BuildSafetyCurbStrip(Transform root, string prefix, float x, float y, float z0, float z1, float segLen, float width, Material matYel, Material matBlk)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / segLen));
            float step = (z1 - z0) / count;
            for (int i = 0; i < count; i++)
            {
                float cz = z0 + (i + 0.5f) * step;
                Box($"{prefix}_{i}", root, new Vector3(x, y, cz), new Vector3(width, 0.024f, step - 0.02f), (i % 2 == 0) ? matYel : matBlk, collider: false);
            }
        }

        private static void PaintGroundGuideArrow(Transform root, string name, Vector3 localPos, float yawDeg, Material mat)
        {
            var a = new GameObject(name).transform;
            a.SetParent(root, false);
            a.localPosition = localPos;
            a.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            // Shaft + joined angled chevron wings (zero colliders, batched into world chunks!)
            Box("Shaft", a, new(0f, 0f, -0.55f), new(0.38f, 0.014f, 2.2f), mat, collider: false);
            var wL = Box("WingL", a, new(-0.42f, 0f, 0.34f), new(0.36f, 0.014f, 1.45f), mat, collider: false);
            wL.transform.localRotation = Quaternion.Euler(0f, 40f, 0f);
            var wR = Box("WingR", a, new( 0.42f, 0f, 0.34f), new(0.36f, 0.014f, 1.45f), mat, collider: false);
            wR.transform.localRotation = Quaternion.Euler(0f, -40f, 0f);
        }

        /// <summary>
        /// Builds an ETS2-style working ENA Coach Service &amp; Repair Garage compound (24x34m, +X faces highway):
        /// concrete bay pad, deep foundation plinth, industrial blue/orange workshop with twin roller shutters,
        /// glowing neon-cyan drive-in service pad, mechanic, flush slip-lanes, and <see cref="KenyaServiceGarageZone"/>.
        /// </summary>
        public static GameObject BuildServiceGarage(
            Transform parent, Vector3 pos, Quaternion rot, string townName,
            Material matTarmac, Material matConcrete, Material matWhite, Material matSteel)
        {
            var go = new GameObject($"EnaServiceGarage_{townName}");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            var root = go.transform;

            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            var matBlue    = MakeMat("ENA_Gar_Blue",    urpLit, new Color(0.08f, 0.28f, 0.56f, 1f), 0.36f, 0.14f);
            var matOrange  = MakeMat("ENA_Term_Orange", urpLit, new Color(0.92f, 0.36f, 0.04f, 1f), 0.42f, 0.06f);
            var matDark    = MakeMat("ENA_Term_Dark",   urpLit, new Color(0.14f, 0.16f, 0.19f, 1f), 0.30f, 0.20f);
            var matShutter = MakeMat("ENA_Gar_Shutter", urpLit, new Color(0.56f, 0.60f, 0.66f, 1f), 0.35f, 0.58f);
            var matCyan    = MakeMat("ENA_Gar_Cyan",    urpLit, new Color(0.12f, 0.72f, 1.00f, 1f), 0.65f, 0.05f, new Color(0.12f, 0.72f, 1.00f) * 2.2f);
            var matFence   = MakeMat("ENA_Term_Fence",  urpLit, new Color(0.76f, 0.74f, 0.70f, 1f), 0.18f, 0.02f);

            Box("FoundationPlinth", root, new(0f, -2.45f, 0f), new(25f, 4.9f, 36f), matFence, collider: false);
            Box("YardDriveFloor",   root, new(0f, -0.08f, 0f), new(24f, 0.36f, 34f), matConcrete, collider: true);
            Box("WorkshopBody",     root, new(-7.2f, 3.2f, 0f), new(9.2f, 6.2f, 26f), matWhite ?? matFence, collider: true);
            Box("WorkshopRoof",     root, new(-7.0f, 6.55f, 0f), new(10.0f, 0.55f, 27f), matBlue, collider: false);
            Box("WorkshopStripe",   root, new(-2.48f, 5.65f, 0f), new(0.28f, 0.95f, 26.4f), matOrange, collider: false);
            Box("WorkshopBayCanopy",root, new(0.4f, 5.10f, 0f), new(5.8f, 0.30f, 24f), matBlue, collider: false);
            Box("ShutterBay1", root, new(-2.52f, 2.4f, -6.2f), new(0.18f, 4.6f, 5.2f), matShutter, collider: false);
            Box("ShutterBay2", root, new(-2.52f, 2.4f,  6.2f), new(0.18f, 4.6f, 5.2f), matShutter, collider: false);
            Box("ToolBench",   root, new(-1.8f, 0.60f,  0.0f), new(1.1f, 1.0f, 3.6f), matDark, collider: false);

            Sign("GarageSign", root, $"ENA SERVICE & REPAIR GARAGE\n<size=62%>{townName.ToUpperInvariant()}  •  24H MECHANIC  •  TIRES  •  DIAGNOSTICS</size>",
                new(-2.22f, 5.65f, 0f), new(25f, 0.92f), 3.1f, Color.white, Quaternion.Euler(0f, -90f, 0f));

            var guides = new List<Renderer>(8);
            void G(string nm, Vector3 lp, Vector3 sc) { guides.Add(Box(nm, root, lp, sc, matCyan, collider: false).GetComponent<Renderer>()); }
            const float bx = 4.6f, hw = 2.35f, hl = 7.4f;
            G("SvcLineL", new(bx - hw, 0.14f, 0f), new(0.24f, 0.03f, hl * 2f));
            G("SvcLineR", new(bx + hw, 0.14f, 0f), new(0.24f, 0.03f, hl * 2f));
            G("SvcLineF", new(bx, 0.14f,  hl), new(hw * 2f + 0.24f, 0.03f, 0.24f));
            G("SvcLineB", new(bx, 0.14f, -hl), new(hw * 2f + 0.24f, 0.03f, 0.24f));
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    G($"SvcPost_{sx}_{sz}", new(bx + sx * (hw + 0.12f), 0.78f, sz * (hl + 0.12f)), new(0.18f, 1.45f, 0.18f));
            Sign("SvcPadTxt", root, "SERVICE BAY\nSTOP & [ENTER]", new(bx, 0.16f, 0f), new(4.4f, 4.0f), 3.6f, new Color(0.22f, 0.86f, 1f), Quaternion.Euler(90f, 0f, 0f));

            var mechPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Conductor_Makanga.glb");
            if (mechPrefab != null)
            {
                var m = (GameObject)PrefabUtility.InstantiatePrefab(mechPrefab);
                m.name = "GarageMechanic";
                m.transform.SetParent(root, false);
                m.transform.localPosition = new(-0.5f, 0.10f, 0.0f);
                m.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                m.transform.localScale = Vector3.one * 0.96f;
                foreach (var c in m.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var r in m.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            }

            // Open-front perimeter end walls + wide continuous flared apron
            Box("WallN", root, new(-3.5f, 0.9f,  17f), new(17f, 1.6f, 0.45f), matFence, collider: true);
            Box("WallS", root, new(-3.5f, 0.9f, -17f), new(17f, 1.6f, 0.45f), matFence, collider: true);
            BuildCustomTerminalSlipLane(root, "SlipLane_Apron", 11.4f, 38.0f, -16.5f, 16.5f, -22.5f, 22.5f, matTarmac);

            var zone = go.AddComponent<KenyaServiceGarageZone>();
            zone.garageName = $"ENA GARAGE — {townName.ToUpperInvariant()}";
            zone.townName = townName.ToUpperInvariant();
            zone.bayLocalCenter = new Vector3(bx, 0f, 0f);
            zone.padRenderers = guides.ToArray();
            return go;
        }

        private static void BuildCustomTerminalSlipLane(
            Transform root, string name, float xIn, float xOut,
            float inZ0, float inZ1, float outZ0, float outZ1, Material matTarmac)
        {
            const int segX = 4;
            int segZ = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(outZ1 - outZ0) / 8.0f), 4, 10);

            static Vector3 ClampOutside(Vector3 a, Vector3 b, float minE)
            {
                Vector2 a2 = new(a.x, a.z), b2 = new(b.x, b.z);
                if (KenyaNetworkData.DistanceToAnyTarmacEdge(a2) <= minE) return a;
                float totalD = Vector2.Distance(a2, b2);
                int coarse = Mathf.Clamp(Mathf.CeilToInt(totalD / 2.0f), 4, 32);
                float lo = 0f, hi = 1f;
                bool hitEdge = false;
                for (int s = 1; s <= coarse; s++)
                {
                    float t = s / (float)coarse;
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(Vector2.Lerp(a2, b2, t)) < minE)
                    {
                        lo = (s - 1) / (float)coarse;
                        hi = t;
                        hitEdge = true;
                        break;
                    }
                }
                if (!hitEdge) return b;
                for (int it = 0; it < 12; it++)
                {
                    float m = (lo + hi) * 0.5f;
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(Vector2.Lerp(a2, b2, m)) >= minE) lo = m; else hi = m;
                }
                return Vector3.Lerp(a, b, lo);
            }

            int cols = segX + 1;
            int rows = segZ + 1;
            var verts = new Vector3[cols * rows];
            var uvs = new Vector2[cols * rows];
            float spanZ = Mathf.Max(1f, Mathf.Abs(outZ1 - outZ0));
            float maxSpanX = 0f;

            for (int r = 0; r < rows; r++)
            {
                float v = r / (float)segZ;
                Vector3 inW = root.TransformPoint(new Vector3(xIn, 0.095f, Mathf.Lerp(inZ0, inZ1, v)));
                Vector3 rawOutW = root.TransformPoint(new Vector3(xOut, 0.02f, Mathf.Lerp(outZ0, outZ1, v)));
                Vector3 outW = ClampOutside(inW, rawOutW, 0.12f);
                outW.y = KenyaNetworkData.GetElevationAt(outW.x, outW.z) + 0.02f;
                float d = Vector2.Distance(new(inW.x, inW.z), new(outW.x, outW.z));
                if (d > maxSpanX) maxSpanX = d;

                for (int c = 0; c < cols; c++)
                {
                    float u = c / (float)segX;
                    Vector3 pw = Vector3.Lerp(inW, outW, u);
                    // Smooth S-curve vertical ramp from compound slab to sloped highway edge (zero wheel-collider lip!)
                    pw.y = Mathf.Lerp(inW.y, outW.y, Mathf.SmoothStep(0f, 1f, u));
                    verts[r * cols + c] = root.InverseTransformPoint(pw);
                    uvs[r * cols + c] = new Vector2(u * Mathf.Max(1f, d * 0.18f), v * spanZ * 0.12f);
                }
            }
            if (maxSpanX < 0.8f) return;

            var tris = new int[segX * segZ * 6];
            int ti = 0;
            for (int r = 0; r < segZ; r++)
            {
                for (int c = 0; c < segX; c++)
                {
                    int i00 = r * cols + c;
                    int i10 = i00 + 1;
                    int i01 = i00 + cols;
                    int i11 = i01 + 1;
                    Vector3 cr = Vector3.Cross(verts[i01] - verts[i00], verts[i11] - verts[i00]);
                    if (cr.y >= 0f)
                    {
                        tris[ti++] = i00; tris[ti++] = i01; tris[ti++] = i11;
                        tris[ti++] = i00; tris[ti++] = i11; tris[ti++] = i10;
                    }
                    else
                    {
                        tris[ti++] = i00; tris[ti++] = i11; tris[ti++] = i01;
                        tris[ti++] = i00; tris[ti++] = i10; tris[ti++] = i11;
                    }
                }
            }

            var mesh = new Mesh { name = $"{root.name}_{name}_Mesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = matTarmac;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>
        /// Exact oriented-box footprint test against all 47 ENA Coach terminals (including their open-front
        /// flared slip-lane zone on +X) so landmarks, city side-avenues, trees and urban blocks never intrude.
        /// </summary>
        public static bool IsPointInsideAnyTerminal(Vector2 worldXZ, float margin = 6f, float frontExtra = 14f, BusStageZone[] cachedStages = null)
        {
            var stages = cachedStages ?? Object.FindObjectsByType<BusStageZone>(FindObjectsInactive.Include);
            for (int i = 0; i < stages.Length; i++)
            {
                var st = stages[i];
                if (st == null) continue;
                bool flag = IsFlagshipHub(st.stageIndex);
                float halfD = flag ? 22.0f : 15.0f;
                float halfL = flag ? 48.0f : 32.0f;
                Vector3 wp = new(worldXZ.x, st.transform.position.y, worldXZ.y);
                Vector3 loc = st.transform.InverseTransformPoint(wp);
                if (loc.x >= -(halfD + margin) && loc.x <= (halfD + frontExtra) && Mathf.Abs(loc.z) <= (halfL + margin))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Depresses FullKenyaTerrainHills vertices strictly underneath all 47 terminal slabs (so hillside grass
        /// never pokes through any concrete yard!) and clears any stray roadside market/sign/tree-trunk collider
        /// sitting inside a terminal apron or flared slip-lane mouth.
        /// </summary>
        public static string PadTerrainAndClearIntruders(Transform worldRoot)
        {
            var stages = Object.FindObjectsByType<BusStageZone>(FindObjectsInactive.Include);
            int vertsPadded = 0;
            var terrGo = worldRoot != null ? worldRoot.Find("FullKenyaTerrainHills")?.gameObject : GameObject.Find("FullKenyaTerrainHills");
            if (terrGo != null)
            {
                var mf = terrGo.GetComponent<MeshFilter>();
                var mc = terrGo.GetComponent<MeshCollider>();
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable)
                {
                    var mesh = mf.sharedMesh;
                    var verts = mesh.vertices;
                    const float innerFlat = 18f;
                    const float skirt = 34f; // Wide enough to catch coarse hillside triangles bridging across a terminal edge
                    for (int vi = 0; vi < verts.Length; vi++)
                    {
                        Vector3 vw = terrGo.transform.TransformPoint(verts[vi]);
                        Vector2 v2 = new(vw.x, vw.z);
                        if (KenyaNetworkData.DistanceToAnyTarmacEdge(v2) < 1.2f) continue;

                        float bestBlend = 0f;
                        float targetY = vw.y;
                        for (int si = 0; si < stages.Length; si++)
                        {
                            var st = stages[si];
                            if (st == null) continue;
                            bool flag = IsFlagshipHub(st.stageIndex);
                            float halfD = (flag ? 23.0f : 16.0f) + innerFlat;
                            float halfL = (flag ? 49.0f : 33.0f) + innerFlat;
                            Vector3 loc = st.transform.InverseTransformPoint(new Vector3(vw.x, st.transform.position.y, vw.z));
                            float dx = Mathf.Max(0f, Mathf.Abs(loc.x) - halfD);
                            float dz = Mathf.Max(0f, Mathf.Abs(loc.z) - halfL);
                            float dist = Mathf.Sqrt(dx * dx + dz * dz);
                            if (dist >= skirt) continue;
                            float blend = 1f - Mathf.SmoothStep(0f, 1f, dist / skirt);
                            // Match exact local slab top plane (localY = +0.10) minus 0.55m safety recess
                            Vector3 slabW = st.transform.TransformPoint(new Vector3(Mathf.Clamp(loc.x, -halfD, halfD), -0.45f, Mathf.Clamp(loc.z, -halfL, halfL)));
                            if (blend > bestBlend)
                            {
                                bestBlend = blend;
                                targetY = slabW.y;
                            }
                        }
                        if (bestBlend > 0.001f && vw.y > targetY)
                        {
                            vw.y = Mathf.Lerp(vw.y, targetY, bestBlend);
                            verts[vi] = terrGo.transform.InverseTransformPoint(vw);
                            vertsPadded++;
                        }
                    }
                    if (vertsPadded > 0)
                    {
                        mesh.vertices = verts;
                        mesh.RecalculateNormals();
                        mesh.RecalculateBounds();
                        EditorUtility.SetDirty(mesh);
                        if (mc != null) { mc.sharedMesh = null; mc.sharedMesh = mesh; }
                    }
                }
            }

            int removed = 0;
            if (worldRoot != null)
            {
                string[] cleanGroups =
                {
                    "Kenya_Authentic_World_Features/Kenya_10_Roadside_Markets",
                    "Kenya_Real_Rivers_Landmarks_And_Signage/Kenya_46_Town_Welcome_Signs",
                    "Kenya_Real_Rivers_Landmarks_And_Signage/Kenya_CurveChevrons_And_GradeWarnings",
                };
                for (int g = 0; g < cleanGroups.Length; g++)
                {
                    var grp = worldRoot.Find(cleanGroups[g]);
                    if (grp == null) continue;
                    var doomed = new List<GameObject>();
                    for (int i = 0; i < grp.childCount; i++)
                    {
                        var ch = grp.GetChild(i);
                        Vector3 p = ch.position;
                        var mr = ch.GetComponentInChildren<Renderer>(true);
                        if (mr != null) p = mr.bounds.center;
                        if (IsPointInsideAnyTerminal(new Vector2(p.x, p.z), margin: 5f, frontExtra: 16f, cachedStages: stages))
                            doomed.Add(ch.gameObject);
                    }
                    foreach (var d in doomed) { Object.DestroyImmediate(d); removed++; }
                }

                // Clear any stray roadside tree-trunk collider inside a terminal apron or slip-lane
                foreach (var tr in worldRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (tr == null || tr.name != "SolidTreeTrunkColliders") continue;
                    var doomed = new List<GameObject>();
                    for (int i = 0; i < tr.childCount; i++)
                    {
                        var ch = tr.GetChild(i);
                        if (IsPointInsideAnyTerminal(new Vector2(ch.position.x, ch.position.z), margin: 4f, frontExtra: 16f, cachedStages: stages))
                            doomed.Add(ch.gameObject);
                    }
                    foreach (var d in doomed) { Object.DestroyImmediate(d); removed++; }
                }
            }
            return $"TerminalPad: terrainVertsDepressed={vertsPadded}, intrudersRemoved={removed}";
        }

        private static GameObject Box(string name, Transform parent, Vector3 lp, Vector3 sc, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localScale = sc;
            go.isStatic = true;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static void Cyl(string name, Transform parent, Vector3 lp, Vector3 sc, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localScale = sc;
            go.isStatic = true;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void Sign(string name, Transform parent, string txt, Vector3 lp, Vector2 sz, float fs, Color col, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = rot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = txt;
            tmp.fontSize = fs;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = col;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = sz;
        }

        private static Material MakeMat(string name, Shader sh, Color col, float smooth, float metal, Color? emission = null)
        {
            string path = $"Assets/KenyaStreetSim/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); }
            else { m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
