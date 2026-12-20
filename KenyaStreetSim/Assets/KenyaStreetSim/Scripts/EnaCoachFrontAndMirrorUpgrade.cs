#pragma warning disable IDE0130, IDE0090, IDE0017, IDE0031, IDE0029
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KenyaStreetSim
{
    /// <summary>
    /// Photo-accurate Marcopolo Paradiso G7 1200 (KDL 166V) exterior upgrade matching the real ENA Coach reference photo:
    ///   1) Rebuilds the passenger-side (-X) LEFT side mirror as a long sweeping pearl-white aerodynamic cobra arm
    ///      extending far outward (X ~ -1.96m) into a sculpted vertical teardrop housing with beveled black inner rim
    ///      and properly positioned live MirrorGlass_L angled toward the driver's cockpit eye!
    ///   2) Upgrades front fascia materials & sculpted details: bright pearl-white/mirror-chrome twin V-grille wings,
    ///      crisp enlarged Scania Griffin nose emblem, crystal-clear multi-projector headlamp glass & subtle amber turn lens,
    ///      sculpted pearl-white recessed chrome fog pockets, orange lower bumper wrap pinstripe, clean chin-lip KDL 166V
    ///      plate, dynamic lower-left windscreen destination board (e.g. MIGORI / active route destination!), and
    ///      refined executive smoked passenger window tint while keeping front windshield & driver mirror glass clear!
    /// Zero colliders, ShadowCastingMode.Off, preserves all live lamp materials & ignition-OFF dark state.
    /// </summary>
    public static class EnaCoachFrontAndMirrorUpgrade
    {
        private static Texture2D cachedDestTex;
        private static string cachedDestText = "";
        private static Material cachedDestMat;
        private static Renderer cachedDestRend;
        private static Texture2D cachedScaniaTex;
        private static Texture2D cachedSunstripTex;

        public struct MirrorAnchors
        {
            public bool rebuiltLeftMirror;
            public Vector3 leftGlassCenter;
            public Vector3 leftCamLocalPos;
            public Vector3 rightCamLocalPos;
        }

        public static MirrorAnchors Apply(Transform busRoot, Shader urpLit, Shader unlitShader, Vector3 driverEyeLocal)
        {
            var result = new MirrorAnchors
            {
                rebuiltLeftMirror = false,
                leftGlassCenter = new Vector3(-1.94f, 2.18f, 6.22f),
                leftCamLocalPos = new Vector3(-2.06f, 2.20f, 6.18f),
                rightCamLocalPos = new Vector3(1.66f, 2.18f, 5.66f)
            };
            if (busRoot == null) return result;
            if (urpLit == null) urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (unlitShader == null) unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");

            var old = busRoot.Find("Coach_FrontAndMirrorUpgrade_V17");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Coach_FrontAndMirrorUpgrade_V17").transform;
            root.SetParent(busRoot, false);

            var matPearlWhite = MakeLit(urpLit, "M_G7_CobraPearlWhite", new Color(0.955f, 0.968f, 0.985f, 1f), 0.72f, 0.04f);
            var matMatteBlack = MakeLit(urpLit, "M_G7_BezelMatteBlack", new Color(0.055f, 0.060f, 0.068f, 1f), 0.28f, 0.12f);
            var matGlossBlack = MakeLit(urpLit, "M_G7_GlossBlack", new Color(0.032f, 0.036f, 0.042f, 1f), 0.88f, 0.16f);
            var matChrome     = MakeLit(urpLit, "M_G7_MirrorChrome", new Color(0.90f, 0.92f, 0.96f, 1f), 0.94f, 0.95f);
            var matEnaOrange  = MakeLit(urpLit, "M_G7_EnaOrangeWrap", new Color(0.95f, 0.34f, 0.04f, 1f), 0.66f, 0.04f);

            // 1. Rebuild passenger-side (-X) LEFT side mirror into a real sweeping Marcopolo G7 cobra arm & teardrop head!
            RebuildLeftCobraMirror(busRoot, root, matPearlWhite, matMatteBlack, matGlossBlack, driverEyeLocal, ref result);

            // 2. Refine right mirror housing brightness (pearl white cobra finish matching real photo)
            PolishSideMirrorColors(busRoot);

            // 3. Upgrade front chrome V-grille, crisp Scania Griffin emblem & clear crystal multi-projector headlamps
            UpgradeFrontGrilleAndHeadlamps(busRoot, root, urpLit, matPearlWhite, matGlossBlack, matChrome);

            // 4. Add sculpted white recessed chrome fog-light rings & front bumper orange corner wrap pinstripe
            BuildFrontBumperDetails(root, matPearlWhite, matChrome, matGlossBlack, matEnaOrange);

            // 5. Crisp high-res ENA / Coach front windscreen header + lower-left route destination placard (e.g. MIGORI)
            UpgradeFrontSunstripAndPlacard(busRoot, root, unlitShader);

            // 6. Classy executive smoked tint on passenger side windows & rear window (front & driver mirror sightline stay crystal clear!)
            ApplyExecutiveWindowTint(busRoot);

            return result;
        }

        /// <summary>Updates the lower-left windscreen route destination card (e.g. MIGORI, KISII, MOMBASA, NAIROBI).</summary>
        public static void UpdateDestinationPlacard(string destinationName)
        {
            if (cachedDestMat == null || cachedDestRend == null) return;
            string clean = string.IsNullOrWhiteSpace(destinationName) ? "MIGORI" : destinationName.ToUpperInvariant();
            clean = clean.Replace(" TOWN", "").Replace(" CITY", "").Replace(" CBD", "").Replace(" / SIRARE", "").Replace(" / TSAVO", "").Trim();
            if (clean.Length > 12) clean = clean.Substring(0, 12).Trim();
            if (clean == cachedDestText && cachedDestTex != null) return;
            cachedDestText = clean;
            if (cachedDestTex != null) UnityEngine.Object.Destroy(cachedDestTex);
            cachedDestTex = BuildDestinationPlacardTexture(clean);
            if (cachedDestMat.HasProperty("_BaseMap")) cachedDestMat.SetTexture("_BaseMap", cachedDestTex);
            if (cachedDestMat.HasProperty("_MainTex")) cachedDestMat.SetTexture("_MainTex", cachedDestTex);
            cachedDestMat.mainTexture = cachedDestTex;
        }

        private static void RebuildLeftCobraMirror(
            Transform busRoot, Transform root, Material matWhite, Material matBlack, Material matGloss,
            Vector3 driverEyeLocal, ref MirrorAnchors result)
        {
            Transform mirrorsTr = FindDeep(busRoot, "Side_Mirrors_MarcopoloG7_LR");
            if (mirrorsTr != null)
            {
                var mf = mirrorsTr.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && !mf.sharedMesh.name.EndsWith("_TrimLeftV17", StringComparison.Ordinal))
                {
                    var copy = UnityEngine.Object.Instantiate(mf.sharedMesh);
                    copy.name = mf.sharedMesh.name + "_TrimLeftV17";
                    var vs = copy.vertices;
                    bool modified = false;
                    for (int sm = 0; sm < copy.subMeshCount; sm++)
                    {
                        var tris = copy.GetTriangles(sm);
                        var kept = new List<int>(tris.Length);
                        for (int i = 0; i < tris.Length; i += 3)
                        {
                            Vector3 p0 = busRoot.InverseTransformPoint(mirrorsTr.TransformPoint(vs[tris[i]]));
                            Vector3 p1 = busRoot.InverseTransformPoint(mirrorsTr.TransformPoint(vs[tris[i + 1]]));
                            Vector3 p2 = busRoot.InverseTransformPoint(mirrorsTr.TransformPoint(vs[tris[i + 2]]));
                            float cx = (p0.x + p1.x + p2.x) * (1f / 3f);
                            // Strip ONLY the stubby left (-X) mirror triangles; keep right (+X) cobra mirror intact!
                            if (cx < -0.12f) { modified = true; continue; }
                            kept.Add(tris[i]); kept.Add(tris[i + 1]); kept.Add(tris[i + 2]);
                        }
                        if (kept.Count != tris.Length) copy.SetTriangles(kept, sm);
                    }
                    if (modified)
                    {
                        copy.RecalculateBounds();
                        mf.sharedMesh = copy;
                    }
                    else
                    {
                        UnityEngine.Object.DestroyImmediate(copy);
                    }
                }
            }

            // Build smooth multi-segment swept pearl-white cobra arm curving boldly outward from upper-left A-pillar!
            var leftRoot = new GameObject("Left_CobraMirror_V17").transform;
            leftRoot.SetParent(root, false);

            // Exact reference-photo mounting on left front A-pillar (-1.28, 2.74, 5.96) curving way out to (-1.94, 2.58, 6.26) then dropping down!
            var armPts = new[]
            {
                new Vector3(-1.26f, 2.73f, 5.96f),
                new Vector3(-1.42f, 2.76f, 6.08f),
                new Vector3(-1.60f, 2.75f, 6.17f),
                new Vector3(-1.77f, 2.70f, 6.23f),
                new Vector3(-1.89f, 2.61f, 6.27f),
                new Vector3(-1.95f, 2.47f, 6.29f),
                new Vector3(-1.96f, 2.34f, 6.29f),
            };
            var armRadiiX = new[] { 0.070f, 0.068f, 0.062f, 0.056f, 0.058f, 0.068f, 0.074f };
            var armRadiiY = new[] { 0.054f, 0.050f, 0.044f, 0.040f, 0.044f, 0.052f, 0.056f };
            var armMesh = BuildLoftedTubeMesh("LeftCobraArmMesh", armPts, armRadiiX, armRadiiY, ringSegs: 16);
            MakeMeshObj("LeftCobraArm", leftRoot, armMesh, matWhite);

            // Sculpted A-pillar mounting flange cap (cleanly seals arm into black pillar!)
            MakeSphere("LeftArmPillarBoot", leftRoot, new Vector3(-1.26f, 2.73f, 5.96f), new Vector3(0.11f, 0.16f, 0.22f), matGloss);

            // Sleek vertical aerodynamic pearl-white teardrop mirror head centered at (-1.96, 2.18, 6.29), facing slightly inward toward driver!
            Vector3 headCenter = new(-1.96f, 2.18f, 6.29f);
            Vector3 toDriver = (driverEyeLocal - headCenter);
            toDriver.y = 0f;
            float yawToDriver = Mathf.Atan2(-toDriver.x, -toDriver.z) * Mathf.Rad2Deg; // Rear face normal (-Z) looks right at driver!
            var headTr = new GameObject("LeftCobraHead").transform;
            headTr.SetParent(leftRoot, false);
            headTr.localPosition = headCenter;
            headTr.localRotation = Quaternion.Euler(0f, yawToDriver * 0.72f, 0f);

            // Main pearl-white teardrop outer shell (tall sleek G7 profile, 0.22m W x 0.50m H x 0.16m D)
            var shellPts = new[]
            {
                new Vector3(0f, -0.255f,  0.015f),
                new Vector3(0f, -0.215f,  0.012f),
                new Vector3(0f, -0.100f,  0.010f),
                new Vector3(0f,  0.060f,  0.010f),
                new Vector3(0f,  0.195f,  0.012f),
                new Vector3(0f,  0.248f,  0.018f),
            };
            var shellRX = new[] { 0.055f, 0.098f, 0.116f, 0.118f, 0.102f, 0.062f };
            var shellRZ = new[] { 0.048f, 0.080f, 0.096f, 0.096f, 0.084f, 0.056f };
            var shellMesh = BuildLoftedCapMesh("LeftCobraShellMesh", shellPts, shellRX, shellRZ, ringSegs: 18);
            MakeMeshObj("LeftCobraShell", headTr, shellMesh, matWhite);

            // Matte-black recessed glass housing bezel & thin horizontal split bar separating main + wide-angle mirror glass!
            MakeBox("LeftMirrorBezel", headTr, new Vector3(0f, 0.0f, -0.056f), new Vector3(0.212f, 0.460f, 0.032f), matBlack);
            MakeBox("LeftMirrorDivider", headTr, new Vector3(0f, -0.095f, -0.072f), new Vector3(0.200f, 0.014f, 0.016f), matBlack);

            // Reposition & re-mesh the LIVE MirrorGlass_L quad straight inside the new cobra head bezel (zero distortion!)
            Transform mirGlassL = FindDeep(busRoot, "MirrorGlass_L");
            if (mirGlassL != null)
            {
                var qMesh = BuildFlatMirrorQuad("LiveMirrorGlassL_Quad", 0.190f, 0.432f);
                var mfL = mirGlassL.GetComponent<MeshFilter>();
                if (mfL != null) mfL.sharedMesh = qMesh;
                mirGlassL.SetParent(headTr, false);
                mirGlassL.localPosition = new Vector3(0f, 0.002f, -0.075f);
                mirGlassL.localRotation = Quaternion.identity;
                mirGlassL.localScale = Vector3.one;
                result.rebuiltLeftMirror = true;
            }

            result.leftGlassCenter = headCenter;
            // Camera sits just OUTSIDE the cobra shell looking straight back along the coach's left curb & traffic lane!
            result.leftCamLocalPos = new Vector3(-2.06f, 2.20f, 6.18f);
        }

        private static void PolishSideMirrorColors(Transform busRoot)
        {
            Transform mirrorsTr = FindDeep(busRoot, "Side_Mirrors_MarcopoloG7_LR");
            if (mirrorsTr == null) return;
            var mr = mirrorsTr.GetComponent<MeshRenderer>();
            if (mr == null) return;
            var mats = mr.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null) continue;
                string mn = m.name.ToLowerInvariant();
                if (mn.Contains("pearlwhite"))
                {
                    var inst = new Material(m) { name = m.name + "_CrispV17" };
                    SetGltfOrUrpColor(inst, new Color(0.96f, 0.97f, 0.99f, 1f), smooth: 0.72f, metal: 0.04f);
                    mats[i] = inst;
                    changed = true;
                }
            }
            if (changed) mr.sharedMaterials = mats;
        }

        private static void UpgradeFrontGrilleAndHeadlamps(
            Transform busRoot, Transform root, Shader urpLit, Material matWhite, Material matGlossBlack, Material matChrome)
        {
            // 1. Brighten pearl-white V-bars, gleaming mirror-chrome trim, and deep gloss-black honeycomb grille backing
            Transform grilleTr = FindDeep(busRoot, "Front_ChromeGrille_And_ScaniaBadge");
            if (grilleTr != null)
            {
                var mr = grilleTr.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    var mats = mr.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        if (m == null) continue;
                        string mn = m.name.ToLowerInvariant();
                        bool subMod = false;
                        Material inst = null;
                        if (mn.Contains("chrome") || mn.Contains("satinsilver"))
                        {
                            inst = new Material(m) { name = m.name + "_V17" };
                            SetGltfOrUrpColor(inst, new Color(0.92f, 0.94f, 0.98f, 1f), smooth: 0.94f, metal: 0.94f);
                            subMod = true;
                        }
                        else if (mn.Contains("pearlwhite"))
                        {
                            inst = new Material(m) { name = m.name + "_V17" };
                            SetGltfOrUrpColor(inst, new Color(0.97f, 0.98f, 1.0f, 1f), smooth: 0.74f, metal: 0.04f);
                            subMod = true;
                        }
                        else if (mn.Contains("deepmatte") || mn.Contains("blackbezel"))
                        {
                            inst = new Material(m) { name = m.name + "_V17" };
                            SetGltfOrUrpColor(inst, new Color(0.035f, 0.038f, 0.044f, 1f), smooth: 0.52f, metal: 0.14f);
                            subMod = true;
                        }
                        else if (mn.Contains("scania_griffin"))
                        {
                            if (cachedScaniaTex == null) cachedScaniaTex = BuildScaniaBadgeTexture();
                            inst = new Material(m) { name = m.name + "_V17" };
                            if (inst.HasProperty("_BaseMap")) inst.SetTexture("_BaseMap", cachedScaniaTex);
                            if (inst.HasProperty("baseColorTexture")) inst.SetTexture("baseColorTexture", cachedScaniaTex);
                            if (inst.HasProperty("_MainTex")) inst.SetTexture("_MainTex", cachedScaniaTex);
                            SetGltfOrUrpColor(inst, Color.white, smooth: 0.85f, metal: 0.25f);
                            subMod = true;
                        }
                        if (subMod && inst != null)
                        {
                            mats[i] = inst;
                            changed = true;
                        }
                    }
                    if (changed) mr.sharedMaterials = mats;
                }
            }

            // 2. Sculpted crisp white/chrome center grille crossbars & prominent bright Scania medallion matching real photo!
            if (cachedScaniaTex == null) cachedScaniaTex = BuildScaniaBadgeTexture();
            var badgeDisc = MakeCyl("Front_ScaniaMedallion_V17", root, new Vector3(-0.116f, 0.892f, 6.779f), new Vector3(0.155f, 0.012f, 0.155f), matChrome, new Vector3(90f, 0f, 0f));
            var badgeFaceMat = MakeLit(urpLit, "M_ScaniaEmblemFace_V17", Color.white, 0.85f, 0.18f);
            if (badgeFaceMat.HasProperty("_BaseMap")) badgeFaceMat.SetTexture("_BaseMap", cachedScaniaTex);
            badgeFaceMat.mainTexture = cachedScaniaTex;
            MakeCyl("Front_ScaniaMedallionFace_V17", root, new Vector3(-0.116f, 0.892f, 6.787f), new Vector3(0.136f, 0.006f, 0.136f), badgeFaceMat, new Vector3(90f, 0f, 0f));

            // 3. Make headlamp outer polycarbonate cover sparkling CLEAR crystal glass (replacing muddy opaque grey!)
            Transform hlTr = FindDeep(busRoot, "Lights_Headlights");
            if (hlTr != null)
            {
                var mr = hlTr.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    var mats = mr.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        if (m == null) continue;
                        string mn = m.name.ToLowerInvariant();
                        if (mn.Contains("clearpoly") || mn.Contains("poly_glass"))
                        {
                            var clearLens = new Material(urpLit) { name = "Headlight_CrystalCover_V17" };
                            clearLens.SetColor("_BaseColor", new Color(0.86f, 0.93f, 1.0f, 0.16f));
                            clearLens.SetFloat("_Smoothness", 0.96f);
                            clearLens.SetFloat("_Metallic", 0.08f);
                            clearLens.SetFloat("_Surface", 1f);
                            clearLens.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                            clearLens.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                            clearLens.SetInt("_ZWrite", 0);
                            clearLens.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                            clearLens.SetOverrideTag("RenderType", "Transparent");
                            clearLens.renderQueue = 3010;
                            mats[i] = clearLens;
                            changed = true;
                        }
                        else if (mn.Contains("chrome"))
                        {
                            var inst = new Material(m) { name = m.name + "_ReflectorV17" };
                            SetGltfOrUrpColor(inst, new Color(0.96f, 0.98f, 1.0f, 1f), smooth: 0.98f, metal: 0.98f);
                            mats[i] = inst;
                            changed = true;
                        }
                        else if (mn.Contains("blackbezel"))
                        {
                            var inst = new Material(m) { name = m.name + "_CleanBezelV17" };
                            SetGltfOrUrpColor(inst, new Color(0.06f, 0.07f, 0.09f, 1f), smooth: 0.85f, metal: 0.25f);
                            mats[i] = inst;
                            changed = true;
                        }
                    }
                    if (changed) mr.sharedMaterials = mats;
                }
            }

            // 4. Clean white Pearl bumper face sheen matching real photo (soft clearcoat white, never flat dull grey!)
            Transform bumperTr = FindDeep(busRoot, "Front_CAD_FullBumper_Shell");
            if (bumperTr != null)
            {
                var mr = bumperTr.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    var mats = mr.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] != null && mats[i].name.IndexOf("PearlWhite", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            var inst = new Material(mats[i]) { name = mats[i].name + "_BrightV17" };
                            SetGltfOrUrpColor(inst, new Color(0.965f, 0.975f, 0.990f, 1f), smooth: 0.72f, metal: 0.03f);
                            mats[i] = inst;
                            changed = true;
                        }
                    }
                    if (changed) mr.sharedMaterials = mats;
                }
            }
        }

        private static void BuildFrontBumperDetails(
            Transform root, Material matWhite, Material matChrome, Material matGlossBlack, Material matEnaOrange)
        {
            // Sculpted white recessed fog-light bezel collars & clean lower corner bright-chrome surrounds
            for (int side = -1; side <= 1; side += 2)
            {
                float fx = -0.116f + side * 0.92f;
                float yaw = side * 24f;
                MakeBox($"FogChromeTrim_{side}", root, new Vector3(fx, 0.625f, 6.578f), new Vector3(0.24f, 0.105f, 0.022f), matChrome, new Vector3(0f, yaw, side * -8f));
                MakeBox($"FogInnerPocket_{side}", root, new Vector3(fx, 0.625f, 6.586f), new Vector3(0.20f, 0.072f, 0.018f), matGlossBlack, new Vector3(0f, yaw, side * -8f));
                MakeCyl($"FogLensChrome_{side}", root, new Vector3(fx + side * 0.03f, 0.625f, 6.594f), new Vector3(0.056f, 0.008f, 0.056f), matChrome, new Vector3(90f, yaw, 0f));

                // Clean sleek ENA orange corner wrap-around lower bumper stripe + crisp white pinstripe matching photo!
                float ox = -0.116f + side * 1.24f;
                MakeBox($"BumperOrangeWrap_{side}", root, new Vector3(ox, 0.62f, 6.23f), new Vector3(0.08f, 0.36f, 0.24f), matEnaOrange, new Vector3(0f, side * 18f, 0f));
                MakeBox($"BumperWhitePin_{side}", root, new Vector3(ox, 0.72f, 6.24f), new Vector3(0.085f, 0.024f, 0.25f), matWhite, new Vector3(0f, side * 18f, 0f));
            }
            // Wide sculpted upper gloss-black accent grille lip under the Marcopolo cowl badge (matching photo's sleek smile!)
            MakeBox("UpperCowlGlossAccent", root, new Vector3(-0.116f, 1.335f, 6.620f), new Vector3(1.16f, 0.022f, 0.032f), matGlossBlack);
        }

        private static void UpgradeFrontSunstripAndPlacard(Transform busRoot, Transform root, Shader unlitShader)
        {
            // Keep existing exterior crisp ENA/Coach decal sharp and ensure zero flickering
            Transform sunDecal = FindDeep(busRoot, "Decal_Front_Sunstrip_ENA_Coach");
            if (sunDecal != null)
            {
                var mr = sunDecal.GetComponent<MeshRenderer>();
                if (mr != null && mr.sharedMaterial != null)
                {
                    if (cachedSunstripTex == null) cachedSunstripTex = BuildSunstripHeaderTexture();
                    // Only swap if existing texture is null/low-res
                    var existingTex = mr.sharedMaterial.HasProperty("_BaseMap") ? mr.sharedMaterial.GetTexture("_BaseMap") : mr.sharedMaterial.mainTexture;
                    if (existingTex == null)
                    {
                        var sm = new Material(unlitShader) { name = "M_Sunstrip_ENA_Coach_V17" };
                        if (sm.HasProperty("_BaseMap")) sm.SetTexture("_BaseMap", cachedSunstripTex);
                        sm.mainTexture = cachedSunstripTex;
                        sm.SetColor("_BaseColor", Color.white);
                        mr.sharedMaterial = sm;
                    }
                }
            }

            // Iconic real-photo tilted white/cyan destination placard tucked inside lower-LEFT windscreen (passenger corner!)
            cachedDestText = "MIGORI";
            cachedDestTex = BuildDestinationPlacardTexture(cachedDestText);
            cachedDestMat = new Material(unlitShader) { name = "M_Front_DestPlacard_V17" };
            if (cachedDestMat.HasProperty("_BaseMap")) cachedDestMat.SetTexture("_BaseMap", cachedDestTex);
            if (cachedDestMat.HasProperty("_MainTex")) cachedDestMat.SetTexture("_MainTex", cachedDestTex);
            cachedDestMat.mainTexture = cachedDestTex;
            cachedDestMat.SetColor("_BaseColor", Color.white);
            // Front-face only so inside the cockpit you NEVER see backwards glowing "ASABMOM" text through the glass!
            if (cachedDestMat.HasProperty("_Cull")) cachedDestMat.SetFloat("_Cull", 2f);

            var placard = GameObject.CreatePrimitive(PrimitiveType.Quad);
            placard.name = "Front_Destination_Placard_V17";
            UnityEngine.Object.DestroyImmediate(placard.GetComponent<Collider>());
            placard.transform.SetParent(root, false);
            // Tucked cleanly inside the lower-left (passenger) windshield corner, visible from outside just like the real photo!
            placard.transform.localPosition = new Vector3(-0.88f, 1.66f, 6.46f);
            placard.transform.localRotation = Quaternion.Euler(21f, 174f, 3f); // Flush behind raked windshield facing outward (+Z)!
            placard.transform.localScale = new Vector3(0.56f, 0.145f, 1f);
            cachedDestRend = placard.GetComponent<Renderer>();
            cachedDestRend.sharedMaterial = cachedDestMat;
            cachedDestRend.shadowCastingMode = ShadowCastingMode.Off;
            cachedDestRend.receiveShadows = false;

            // Solid matte-charcoal LED placard backing box seated cleanly behind the sign face (realistic finish from driver seat!)
            var backShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? unlitShader;
            var matBack = new Material(backShader) { name = "M_Front_DestPlacardBack_V17" };
            if (matBack.HasProperty("_BaseColor")) matBack.SetColor("_BaseColor", new Color(0.045f, 0.048f, 0.056f, 1f));
            if (matBack.HasProperty("_Smoothness")) matBack.SetFloat("_Smoothness", 0.22f);
            var backBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backBox.name = "Front_Destination_Placard_Housing_V17";
            UnityEngine.Object.DestroyImmediate(backBox.GetComponent<Collider>());
            backBox.transform.SetParent(placard.transform, false);
            backBox.transform.localPosition = new Vector3(0f, 0f, 0.032f);
            backBox.transform.localScale = new Vector3(1.03f, 1.07f, 0.045f);
            var bMr = backBox.GetComponent<MeshRenderer>();
            bMr.sharedMaterial = matBack;
            bMr.shadowCastingMode = ShadowCastingMode.Off;
            bMr.receiveShadows = false;
        }

        private static void ApplyExecutiveWindowTint(Transform busRoot)
        {
            // Classy smoked luxury-coach tint on side passenger windows & rear window ONLY!
            // Front windscreen & driver mirror sightline remain crystal clear for driving & side-mirror visibility!
            foreach (var r in busRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r == null) continue;
                string obj = r.gameObject.name;
                bool isPassengerSideOrRear = obj.Contains("Side_Window") || obj.Contains("Rear_Window") || obj.Contains("Cabin_Glass") || obj.Contains("Passenger_Glass");
                if (!isPassengerSideOrRear) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string mn = m.name.ToLowerInvariant();
                    if (!mn.Contains("glass") && !mn.Contains("tint") && !mn.Contains("window")) continue;
                    if (mn.Contains("windshield") || mn.Contains("door_tintedglass")) continue;
                    var inst = new Material(m) { name = m.name + "_ExecTintV17" };
                    Color tint = new(0.035f, 0.075f, 0.135f, 0.62f);
                    if (inst.HasProperty("_BaseColor")) inst.SetColor("_BaseColor", tint);
                    if (inst.HasProperty("baseColorFactor")) inst.SetColor("baseColorFactor", tint);
                    if (inst.HasProperty("_Smoothness")) inst.SetFloat("_Smoothness", 0.94f);
                    if (inst.HasProperty("_Metallic")) inst.SetFloat("_Metallic", 0.18f);
                    mats[i] = inst;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static void SetGltfOrUrpColor(Material m, Color col, float smooth, float metal)
        {
            if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", col);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", Mathf.Clamp01(1f - smooth));
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", metal);
        }

        private static Material MakeLit(Shader sh, string name, Color col, float smooth, float metal)
        {
            var m = new Material(sh) { name = name };
            SetGltfOrUrpColor(m, col, smooth, metal);
            return m;
        }

        private static GameObject MakeBox(string nm, Transform p, Vector3 lp, Vector3 sc, Material mat, Vector3 eul = default)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            return Finish(g, nm, p, lp, sc, eul, mat);
        }

        private static GameObject MakeCyl(string nm, Transform p, Vector3 lp, Vector3 sc, Material mat, Vector3 eul = default)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            return Finish(g, nm, p, lp, sc, eul, mat);
        }

        private static GameObject MakeSphere(string nm, Transform p, Vector3 lp, Vector3 sc, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            return Finish(g, nm, p, lp, sc, Vector3.zero, mat);
        }

        private static GameObject MakeMeshObj(string nm, Transform p, Mesh mesh, Material mat)
        {
            var g = new GameObject(nm);
            g.transform.SetParent(p, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return g;
        }

        private static GameObject Finish(GameObject g, string nm, Transform p, Vector3 lp, Vector3 sc, Vector3 eul, Material mat)
        {
            g.name = nm;
            var c = g.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
            g.transform.SetParent(p, false);
            g.transform.localPosition = lp;
            g.transform.localRotation = Quaternion.Euler(eul);
            g.transform.localScale = sc;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return g;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == name) return t;
            return null;
        }

        private static Mesh BuildLoftedTubeMesh(string name, Vector3[] pts, float[] rX, float[] rY, int ringSegs)
        {
            int rings = pts.Length;
            var verts = new Vector3[rings * ringSegs + 2];
            var tris = new List<int>((rings - 1) * ringSegs * 6 + ringSegs * 6);
            for (int i = 0; i < rings; i++)
            {
                Vector3 fwd = i == 0 ? (pts[1] - pts[0])
                            : (i == rings - 1 ? (pts[rings - 1] - pts[rings - 2])
                            : (pts[i + 1] - pts[i - 1]));
                fwd.Normalize();
                Vector3 upRef = Mathf.Abs(fwd.y) > 0.85f ? Vector3.forward : Vector3.up;
                Vector3 right = Vector3.Cross(upRef, fwd).normalized;
                Vector3 up = Vector3.Cross(fwd, right).normalized;
                for (int s = 0; s < ringSegs; s++)
                {
                    float a = (s / (float)ringSegs) * Mathf.PI * 2f;
                    verts[i * ringSegs + s] = pts[i] + right * (Mathf.Cos(a) * rX[i]) + up * (Mathf.Sin(a) * rY[i]);
                }
            }
            for (int i = 0; i < rings - 1; i++)
            {
                int r0 = i * ringSegs, r1 = (i + 1) * ringSegs;
                for (int s = 0; s < ringSegs; s++)
                {
                    int sn = (s + 1) % ringSegs;
                    // Outward-facing winding (Cross(b-a, c-a) points away from the tube axis) so the arm renders solid from outside.
                    tris.Add(r0 + s); tris.Add(r0 + sn); tris.Add(r1 + s);
                    tris.Add(r0 + sn); tris.Add(r1 + sn); tris.Add(r1 + s);
                }
            }
            int cStart = rings * ringSegs, cEnd = cStart + 1;
            verts[cStart] = pts[0];
            verts[cEnd] = pts[rings - 1];
            for (int s = 0; s < ringSegs; s++)
            {
                int sn = (s + 1) % ringSegs;
                tris.Add(cStart); tris.Add(sn); tris.Add(s);
                int rLast = (rings - 1) * ringSegs;
                tris.Add(cEnd); tris.Add(rLast + s); tris.Add(rLast + sn);
            }
            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildLoftedCapMesh(string name, Vector3[] pts, float[] rX, float[] rZ, int ringSegs)
        {
            int rings = pts.Length;
            var verts = new Vector3[rings * ringSegs + 2];
            var tris = new List<int>((rings - 1) * ringSegs * 6 + ringSegs * 6);
            for (int i = 0; i < rings; i++)
            {
                for (int s = 0; s < ringSegs; s++)
                {
                    float a = (s / (float)ringSegs) * Mathf.PI * 2f;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    // Slightly flatter rear face (-Z) so the mirror glass frame seats flush!
                    float zMul = sa < 0f ? 0.62f : 1.0f;
                    verts[i * ringSegs + s] = pts[i] + new Vector3(ca * rX[i], 0f, sa * rZ[i] * zMul);
                }
            }
            for (int i = 0; i < rings - 1; i++)
            {
                int r0 = i * ringSegs, r1 = (i + 1) * ringSegs;
                for (int s = 0; s < ringSegs; s++)
                {
                    int sn = (s + 1) % ringSegs;
                    // Outward-facing winding so the teardrop shell renders solid (was inverted -> looked like a hollow ring).
                    tris.Add(r0 + s); tris.Add(r1 + s); tris.Add(r0 + sn);
                    tris.Add(r0 + sn); tris.Add(r1 + s); tris.Add(r1 + sn);
                }
            }
            int cBot = rings * ringSegs, cTop = cBot + 1;
            verts[cBot] = pts[0] + Vector3.down * 0.012f;
            verts[cTop] = pts[rings - 1] + Vector3.up * 0.016f;
            for (int s = 0; s < ringSegs; s++)
            {
                int sn = (s + 1) % ringSegs;
                tris.Add(cBot); tris.Add(s); tris.Add(sn);
                int rLast = (rings - 1) * ringSegs;
                tris.Add(cTop); tris.Add(rLast + sn); tris.Add(rLast + s);
            }
            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildFlatMirrorQuad(string name, float w, float h)
        {
            float hw = w * 0.5f, hh = h * 0.5f;
            var m = new Mesh { name = name };
            // Front face points -Z (toward the driver!), U flipped left-to-right for authentic mirror reflection!
            m.SetVertices(new[]
            {
                new Vector3(-hw, -hh, 0f),
                new Vector3( hw, -hh, 0f),
                new Vector3(-hw,  hh, 0f),
                new Vector3( hw,  hh, 0f),
            });
            m.SetUVs(0, new[] { new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            m.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Texture2D BuildScaniaBadgeTexture()
        {
            const int sz = 128;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "TEX_ScaniaBadge_V17" };
            Color bgNavy = new(0.06f, 0.14f, 0.34f, 1f);
            Color chrome = new(0.92f, 0.94f, 0.98f, 1f);
            Color red = new(0.86f, 0.12f, 0.14f, 1f);
            Color gold = new(0.96f, 0.78f, 0.18f, 1f);
            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - c) / c, dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color col;
                    if (r > 0.95f) col = chrome;
                    else if (r > 0.80f) col = bgNavy;
                    else if (r > 0.73f) col = chrome;
                    else
                    {
                        col = bgNavy;
                        // Iconic crisp red griffin head silhouette & gold crown inside center disc
                        float gr = Mathf.Sqrt((dx + 0.04f) * (dx + 0.04f) * 1.4f + (dy - 0.04f) * (dy - 0.04f) * 1.1f);
                        if (gr < 0.36f && !(dx > 0.08f && dy < 0.0f && dy > -0.18f)) col = red;
                        if (dy > 0.25f && dy < 0.44f && Mathf.Abs(dx + 0.02f) < 0.22f && (Mathf.Sin(dx * 28f) > -0.25f || dy < 0.32f)) col = gold;
                    }
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildDestinationPlacardTexture(string text)
        {
            const int w = 256, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "TEX_DestPlacard_" + text };
            Color white = new(0.96f, 0.98f, 1.0f, 1f);
            Color cyanBorder = new(0.08f, 0.62f, 0.74f, 1f);
            Color navy = new(0.05f, 0.14f, 0.28f, 1f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool border = x < 6 || x >= w - 6 || y < 5 || y >= h - 5;
                    tex.SetPixel(x, y, border ? cyanBorder : white);
                }
            }
            // Crisp blocky 5x7 bitmap text centered inside placard!
            int scale = text.Length <= 6 ? 5 : (text.Length <= 9 ? 4 : 3);
            int charW = 6 * scale;
            int totalW = text.Length * charW - scale;
            int startX = (w - totalW) / 2;
            int startY = (h - 7 * scale) / 2;
            for (int i = 0; i < text.Length; i++)
                StampGlyph5x7(tex, text[i], startX + i * charW, startY, scale, navy);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildSunstripHeaderTexture()
        {
            const int w = 512, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "TEX_Sunstrip_ENA_Coach" };
            Color bg = new(0.04f, 0.05f, 0.07f, 1f);
            Color yellow = new(0.98f, 0.80f, 0.10f, 1f);
            Color navy = new(0.04f, 0.12f, 0.30f, 1f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, bg);
            // Yellow slanted ENA oval on right side (from front view -> driver side)
            for (int y = 26; y < 102; y++)
                for (int x = 44; x < 210; x++)
                    tex.SetPixel(x, y, yellow);
            StampGlyph5x7(tex, 'E', 66, 40, 7, navy);
            StampGlyph5x7(tex, 'N', 112, 40, 7, navy);
            StampGlyph5x7(tex, 'A', 158, 40, 7, navy);
            // Bold yellow COACH wordmark on left side (passenger side)
            string cWord = "COACH";
            for (int i = 0; i < cWord.Length; i++)
                StampGlyph5x7(tex, cWord[i], 270 + i * 42, 42, 6, yellow);
            tex.Apply();
            return tex;
        }

        private static void StampGlyph5x7(Texture2D tex, char ch, int px, int py, int s, Color c)
        {
            string[] g = ch switch
            {
                'A' => new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" },
                'B' => new[] { "11110", "10001", "10001", "11110", "10001", "10001", "11110" },
                'C' => new[] { "01111", "10000", "10000", "10000", "10000", "10000", "01111" },
                'D' => new[] { "11110", "10001", "10001", "10001", "10001", "10001", "11110" },
                'E' => new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" },
                'F' => new[] { "11111", "10000", "10000", "11110", "10000", "10000", "10000" },
                'G' => new[] { "01111", "10000", "10000", "10111", "10001", "10001", "01110" },
                'H' => new[] { "10001", "10001", "10001", "11111", "10001", "10001", "10001" },
                'I' => new[] { "01110", "00100", "00100", "00100", "00100", "00100", "01110" },
                'J' => new[] { "00111", "00010", "00010", "00010", "10010", "10010", "01100" },
                'K' => new[] { "10001", "10010", "10100", "11000", "10100", "10010", "10001" },
                'L' => new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" },
                'M' => new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" },
                'N' => new[] { "10001", "11001", "10101", "10011", "10001", "10001", "10001" },
                'O' => new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" },
                'P' => new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" },
                'R' => new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" },
                'S' => new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" },
                'T' => new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" },
                'U' => new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" },
                'V' => new[] { "10001", "10001", "10001", "10001", "01010", "01010", "00100" },
                'W' => new[] { "10001", "10001", "10001", "10101", "10101", "11011", "10001" },
                'Y' => new[] { "10001", "10001", "01010", "00100", "00100", "00100", "00100" },
                _   => new[] { "00000", "00000", "00000", "00000", "00000", "00000", "00000" }
            };
            for (int row = 0; row < 7; row++)
                for (int col = 0; col < 5; col++)
                    if (g[row][col] == '1')
                        for (int dy = 0; dy < s; dy++)
                            for (int dx = 0; dx < s; dx++)
                                tex.SetPixel(px + col * s + dx, py + (6 - row) * s + dy, c);
        }
    }
}
