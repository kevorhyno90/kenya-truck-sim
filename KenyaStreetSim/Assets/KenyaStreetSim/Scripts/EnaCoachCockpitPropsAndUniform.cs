#pragma warning disable IDE0130, IDE0090, IDE0017, IDE0031, IDE0029
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KenyaStreetSim
{
    /// <summary>
    /// Builds clean cockpit finish seals (removing clipping binnacle arch shards &amp; sealing dashboard slits),
    /// the glowing 3D hazard button overlay on Dash_Right_ControlWing, the driver cup holder with a Monster Energy
    /// 500 ml can, the spring-loaded Kenyan Simba lion dashboard bobblehead, and the executive ENA Coach driver uniform.
    /// </summary>
    public static class EnaCoachCockpitPropsAndUniform
    {
        private static Texture2D cachedMonsterTex;
        private static Texture2D cachedHazardTex;
        private static Texture2D cachedEnaChestTex;
        private static Texture2D cachedEnaBackTex;
        private static Texture2D cachedCaptainTagTex;

        public static void BuildDashboardFinishAndAccessories(
            Transform busRoot,
            Shader urpLit,
            Shader unlitShader,
            out Renderer hazardGlowRend,
            out Material hazardGlowMat,
            out Transform bobbleHeadPivot)
        {
            hazardGlowRend = null;
            hazardGlowMat = null;
            bobbleHeadPivot = null;
            if (busRoot == null) return;

            if (urpLit == null) urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (unlitShader == null) unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");

            var old = busRoot.Find("Coach_CockpitFinish_V14");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Coach_CockpitFinish_V14").transform;
            root.SetParent(busRoot, false);

            // 1. Trim dangling curved binnacle arch shards that sliced across the radio screen (left) & right control wing (right)!
            Transform cockpitTr = FindDeep(busRoot, "Coach_FullWidth_LuxuryCockpit");
            if (cockpitTr != null) TrimClippingArchTips(busRoot, cockpitTr);

            // 2. Molded matte-charcoal & soft-touch leather dashboard close-out panels (zero white slits, zero floating triangles!)
            var matSeal = MakeLit(urpLit, "M_Dash_MoldedCharcoal", new Color(0.052f, 0.055f, 0.062f, 1f), 0.14f, 0f);
            var matLeather = MakeLit(urpLit, "M_Dash_SoftLeather", new Color(0.088f, 0.090f, 0.098f, 1f), 0.22f, 0f);
            var matTrim = MakeLit(urpLit, "M_Dash_ConsoleSatin", new Color(0.115f, 0.120f, 0.130f, 1f), 0.30f, 0.08f);

            // Left stairwell vertical white slit close-out (stays strictly inside outer bumper skin X > -1.39!)
            MakeBox("DashSeal_LeftStairCorner", root, new(-1.265f, 1.01f, 5.71f), new(0.21f, 1.08f, 0.42f), matSeal);
            // Left horizontal dash-to-handrail deck slot (sits neatly under the yellow grab rail)
            MakeBox("DashSeal_LeftDeckSlot", root, new(-0.81f, 1.472f, 5.65f), new(0.96f, 0.048f, 0.38f), matLeather);
            // Full-width upper-dash front cowl seal tucked flush against lower windshield base
            MakeBox("DashSeal_WindshieldCowl", root, new(-0.10f, 1.472f, 6.22f), new(2.16f, 0.048f, 0.24f), matLeather);
            // Left & right vertical binnacle side cheeks joining radio pod, digital cluster & right wing cleanly
            MakeBox("DashSeal_BinnacleCheek_L", root, new(0.090f, 1.47f, 5.745f), new(0.072f, 0.40f, 0.17f), matSeal);
            MakeBox("DashSeal_BinnacleCheek_R", root, new(0.730f, 1.47f, 5.735f), new(0.078f, 0.40f, 0.17f), matSeal);
            // Lower cluster backing skirt & side pillar trim behind steering column
            MakeBox("DashSeal_ClusterLowerSkirt", root, new(0.410f, 1.494f, 5.775f), new(0.640f, 0.058f, 0.12f), matSeal);
            // Continuous minimal driver-door trim sill (NO bulky black console box!) + realistic recessed door/window switches
            MakeBox("DashSeal_RightDoorSill", root, new(1.205f, 1.448f, 5.48f), new(0.055f, 0.08f, 0.88f), matSeal);
            BuildDriverDoorControls(root, urpLit, unlitShader);
            // Tucked under-right-wing filler shadow-box (strictly behind Z=5.69 so zero corner pokes across HVAC screen!)
            MakeBox("DashSeal_RightWingBase", root, new(0.895f, 1.335f, 5.715f), new(0.22f, 0.06f, 0.14f), matSeal, new(0f, 16f, 0f));

            // 3. Pixel-exact glowing 3D hazard button overlay right over Dash_Right_ControlWing's red triangle switch!
            Transform rightWing = FindDeep(busRoot, "Dash_Right_ControlWing");
            BuildHazardButtonOverlay(busRoot, root, rightWing, unlitShader, out hazardGlowRend, out hazardGlowMat);

            // 4. Driver recessed cup holder + iconic Monster Energy 500 ml can moved cleanly to the LEFT dash shelf!
            Vector3 cupPos = new(-0.42f, 1.496f, 5.56f);
            BuildCupHolderAndMonsterCan(root, cupPos, urpLit);

            // 5. Realistic behind-driver safety partition barrier separating Captain from VIP passenger cabin!
            BuildBehindDriverPartition(root, urpLit);

            // 6. Upgraded VIP red-carpeted passenger entry staircase with brushed-gold nosings & warm amber step LEDs!
            BuildUpgradedRedCarpetStaircase(root, urpLit);

            // 7. Spring-loaded Kenyan Simba (Lion) bobblehead doll on top of the flat black radio pod!
            float radioTopY = ProbeRadioHousingTopY(busRoot, cockpitTr);
            Vector3 bobblePos = new(-0.155f, radioTopY, 5.56f);
            bobbleHeadPivot = BuildSimbaBobblehead(root, bobblePos, urpLit);
        }

        private static void BuildDriverDoorControls(Transform parent, Shader urpLit, Shader unlitShader)
        {
            var grp = new GameObject("DriverDoor_WindowAndLockControls").transform;
            grp.SetParent(parent, false);
            var matBezel = MakeLit(urpLit, "M_DrvCtrl_Bezel", new Color(0.06f, 0.065f, 0.075f, 1f), 0.35f, 0.08f);
            var matBtn   = MakeLit(urpLit, "M_DrvCtrl_Button", new Color(0.14f, 0.15f, 0.17f, 1f), 0.42f, 0.12f);
            var matAmber = MakeLit(urpLit, "M_DrvCtrl_AmberLed", new Color(0.96f, 0.62f, 0.08f, 1f), 0.55f, 0.0f);
            var matGreen = MakeLit(urpLit, "M_DrvCtrl_GreenLed", new Color(0.16f, 0.88f, 0.44f, 1f), 0.55f, 0.0f);
            // Slim real-bus molded door armrest switch cluster flush along right driver door panel
            MakeBox("DrvSwitchHousing", grp, new(1.192f, 1.495f, 5.52f), new(0.048f, 0.036f, 0.28f), matBezel);
            MakeBox("DrvBtn_Window",    grp, new(1.186f, 1.515f, 5.60f), new(0.028f, 0.010f, 0.046f), matBtn);
            MakeBox("DrvBtn_DoorLock",  grp, new(1.186f, 1.515f, 5.53f), new(0.028f, 0.010f, 0.046f), matBtn);
            MakeBox("DrvBtn_MirrorAdj", grp, new(1.186f, 1.515f, 5.45f), new(0.026f, 0.014f, 0.042f), matBtn);
            MakeBox("DrvLed_Window",    grp, new(1.186f, 1.522f, 5.60f), new(0.016f, 0.004f, 0.010f), matGreen);
            MakeBox("DrvLed_Lock",      grp, new(1.186f, 1.522f, 5.53f), new(0.016f, 0.004f, 0.010f), matAmber);
        }

        private static void BuildBehindDriverPartition(Transform parent, Shader urpLit)
        {
            var grp = new GameObject("DriverPartition_Barrier").transform;
            grp.SetParent(parent, false);
            var matCharcoal = MakeLit(urpLit, "M_Partition_Leather", new Color(0.075f, 0.080f, 0.092f, 1f), 0.24f, 0.02f);
            var matChrome   = MakeLit(urpLit, "M_Partition_Stainless", new Color(0.84f, 0.86f, 0.90f, 1f), 0.90f, 0.92f);
            var matOrange   = MakeLit(urpLit, "M_Partition_EnaOrange", new Color(0.95f, 0.34f, 0.04f, 1f), 0.52f, 0.06f);
            var matGlass    = MakeLit(urpLit, "M_Partition_SafetyGlass", new Color(0.18f, 0.32f, 0.44f, 0.24f), 0.94f, 0.06f);
            matGlass.SetFloat("_Surface", 1f);
            matGlass.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            matGlass.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            matGlass.SetInt("_ZWrite", 0);
            matGlass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            matGlass.SetOverrideTag("RenderType", "Transparent");
            matGlass.renderQueue = 3004;

            // Positioned strictly behind Coach_Luxury_DriverSeat backrest (Z = 4.30) spanning right half behind Captain!
            MakeBox("Part_LowerModestyWall", grp, new(0.62f, 1.58f, 4.30f), new(0.98f, 0.86f, 0.045f), matCharcoal);
            MakeBox("Part_EnaAccentTrim",    grp, new(0.62f, 1.98f, 4.325f), new(0.98f, 0.036f, 0.014f), matOrange);
            MakeBox("Part_UpperSafetyGlass", grp, new(0.62f, 2.30f, 4.30f), new(0.92f, 0.56f, 0.016f), matGlass);
            // Brushed stainless tubular stanchion posts & horizontal top passenger grab bar
            MakeCyl("Part_PostLeft",  grp, new(0.135f, 1.90f, 4.30f), new(0.038f, 0.72f, 0.038f), matChrome);
            MakeCyl("Part_PostRight", grp, new(1.105f, 1.90f, 4.30f), new(0.038f, 0.72f, 0.038f), matChrome);
            MakeCyl("Part_TopRail",   grp, new(0.62f,  2.60f, 4.30f), new(0.034f, 0.49f, 0.034f), matChrome, new(0f, 0f, 90f));
            MakeCyl("Part_MidRail",   grp, new(0.62f,  2.01f, 4.30f), new(0.034f, 0.49f, 0.034f), matChrome, new(0f, 0f, 90f));
        }

        private static void BuildUpgradedRedCarpetStaircase(Transform parent, Shader urpLit)
        {
            var grp = new GameObject("Staircase_VIP_RedCarpet").transform;
            grp.SetParent(parent, false);
            var matCarpet = MakeLit(urpLit, "M_Stair_RedCarpet", new Color(0.56f, 0.07f, 0.09f, 1f), 0.08f, 0.0f);
            var matNosing = MakeLit(urpLit, "M_Stair_GoldNosing", new Color(0.84f, 0.68f, 0.22f, 1f), 0.74f, 0.80f);
            var matSteel  = MakeLit(urpLit, "M_Stair_Handrail", new Color(0.86f, 0.88f, 0.92f, 1f), 0.88f, 0.90f);
            var matLed    = MakeLit(urpLit, "M_Stair_WarmLED", new Color(1.0f, 0.72f, 0.24f, 1f), 0.6f, 0.0f);
            matLed.EnableKeyword("_EMISSION");
            matLed.SetColor("_EmissionColor", new Color(1.0f, 0.66f, 0.16f) * 1.4f);

            // 4 plush red-carpeted coach steps with solid closed dark risers climbing cleanly from left entry door to main aisle carpet (Y=1.63)!
            var matRiser = MakeLit(urpLit, "M_Stair_RiserDark", new Color(0.065f, 0.068f, 0.075f, 1f), 0.18f, 0.05f);
            int steps = 4;
            for (int i = 0; i < steps; i++)
            {
                float t = i / (float)(steps - 1);
                float sy = Mathf.Lerp(0.62f, 1.48f, t);
                float sz = Mathf.Lerp(5.78f, 4.96f, t);
                float prevY = i == 0 ? 0.34f : Mathf.Lerp(0.62f, 1.48f, (i - 1) / (float)(steps - 1));
                float riserH = Mathf.Max(0.20f, sy - prevY);
                MakeBox($"StairRiser_{i}",  grp, new(-0.92f, sy - riserH * 0.5f, sz + 0.130f), new(0.66f, riserH, 0.028f), matRiser);
                MakeBox($"StairCarpet_{i}", grp, new(-0.92f, sy + 0.015f, sz), new(0.66f, 0.025f, 0.28f), matCarpet);
                MakeBox($"StairNosing_{i}", grp, new(-0.92f, sy + 0.022f, sz + 0.135f), new(0.66f, 0.018f, 0.024f), matNosing);
                MakeBox($"StairLed_{i}",    grp, new(-0.92f, sy - 0.02f,  sz + 0.145f), new(0.56f, 0.012f, 0.010f), matLed);
            }
            // Twin angled stainless entry grab handrails framing the carpeted stairwell
            MakeCyl("StairRail_Inner", grp, new(-0.56f, 1.42f, 5.38f), new(0.032f, 0.62f, 0.032f), matSteel, new(-44f, 0f, 0f));
            MakeCyl("StairRail_Outer", grp, new(-1.26f, 1.42f, 5.42f), new(0.032f, 0.58f, 0.032f), matSteel, new(-44f, 0f, 0f));
        }

        private static void TrimClippingArchTips(Transform busRoot, Transform cockpitTr)
        {
            var mf = cockpitTr.GetComponent<MeshFilter>();
            var mr = cockpitTr.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) return;
            var src = mf.sharedMesh;
            if (!src.name.EndsWith("_ArchTrimV14", StringComparison.Ordinal))
            {
                var copy = UnityEngine.Object.Instantiate(src);
                copy.name = src.name + "_ArchTrimV14";
                var vs = copy.vertices;
                bool anyChanged = false;
                for (int sm = 0; sm < copy.subMeshCount; sm++)
                {
                    string mn = sm < mr.sharedMaterials.Length && mr.sharedMaterials[sm] != null
                        ? mr.sharedMaterials[sm].name : "";
                    bool isArchOrLeather = mn.IndexOf("SatinTitanium_Arch", StringComparison.OrdinalIgnoreCase) >= 0
                                        || mn.IndexOf("SoftTouch_Leather", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!isArchOrLeather) continue;

                    var tris = copy.GetTriangles(sm);
                    var kept = new List<int>(tris.Length);
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        Vector3 p0 = busRoot.InverseTransformPoint(cockpitTr.TransformPoint(vs[tris[i]]));
                        Vector3 p1 = busRoot.InverseTransformPoint(cockpitTr.TransformPoint(vs[tris[i + 1]]));
                        Vector3 p2 = busRoot.InverseTransformPoint(cockpitTr.TransformPoint(vs[tris[i + 2]]));
                        Vector3 c = (p0 + p1 + p2) * (1f / 3f);
                        bool inBand = c.y > 1.38f && c.y < 1.625f && c.z > 5.58f && c.z < 5.755f;
                        bool leftShard = inBand && c.x > -0.06f && c.x < 0.095f;
                        bool rightShard = inBand && c.x > 0.725f && c.x < 0.90f;
                        if (leftShard || rightShard) { anyChanged = true; continue; }
                        kept.Add(tris[i]); kept.Add(tris[i + 1]); kept.Add(tris[i + 2]);
                    }
                    if (kept.Count != tris.Length) copy.SetTriangles(kept, sm);
                }
                if (anyChanged)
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

        private static void BuildHazardButtonOverlay(
            Transform busRoot, Transform parent, Transform rightWing, Shader unlitShader,
            out Renderer rend, out Material mat)
        {
            rend = null;
            mat = null;
            if (rightWing == null) return;
            var mf = rightWing.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount < 4) return;
            var vs = mf.sharedMesh.vertices;
            Vector3 v0 = busRoot.InverseTransformPoint(rightWing.TransformPoint(vs[0]));
            Vector3 v1 = busRoot.InverseTransformPoint(rightWing.TransformPoint(vs[1]));
            Vector3 v2 = busRoot.InverseTransformPoint(rightWing.TransformPoint(vs[2]));
            Vector3 v3 = busRoot.InverseTransformPoint(rightWing.TransformPoint(vs[3]));
            Vector3 n = Vector3.Cross(v1 - v0, v2 - v0).normalized;
            if (n.z > 0f) n = -n; // Face -Z toward the driver

            Vector3 Bilerp(float u, float v)
            {
                Vector3 bot = Vector3.Lerp(v0, v1, u);
                Vector3 top = Vector3.Lerp(v2, v3, u);
                return Vector3.Lerp(bot, top, v) + n * 0.0028f;
            }

            // Measured UV box of the red hazard triangle switch on lux_right_panel_2k: u=[0.580..0.925], v=[0.820..0.941]
            const float u0 = 0.578f, u1 = 0.928f, vb = 0.816f, vt = 0.945f;
            var mesh = new Mesh { name = "Dash_HazardButton_GlowMesh" };
            Vector3 p00 = Bilerp(u0, vb), p10 = Bilerp(u1, vb), p01 = Bilerp(u0, vt), p11 = Bilerp(u1, vt);
            mesh.SetVertices(new[] { p00, p10, p01, p11 });
            mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) });
            mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            mesh.SetNormals(new[] { n, n, n, n });
            mesh.RecalculateBounds();

            var go = new GameObject("Dash_HazardButton_Glow");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            if (cachedHazardTex == null) cachedHazardTex = BuildHazardButtonTexture();
            mat = new Material(unlitShader) { name = "M_Dash_HazardButton_Glow" };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", cachedHazardTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", cachedHazardTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.color = Color.white;
            mr.sharedMaterial = mat;
            mr.enabled = false;
            rend = mr;
        }

        private static void BuildCupHolderAndMonsterCan(Transform parent, Vector3 baseLocalPos, Shader urpLit)
        {
            var holder = new GameObject("Cockpit_DrinkHolder_Monster").transform;
            holder.SetParent(parent, false);
            holder.localPosition = baseLocalPos;

            var matBody = MakeLit(urpLit, "M_CupHolder_MatteBlack", new Color(0.055f, 0.058f, 0.065f, 1f), 0.20f, 0.05f);
            var matWell = MakeLit(urpLit, "M_CupHolder_WellDark", new Color(0.020f, 0.022f, 0.026f, 1f), 0.08f, 0f);
            var matChrome = MakeLit(urpLit, "M_CupHolder_Chrome", new Color(0.84f, 0.86f, 0.90f, 1f), 0.88f, 0.90f);
            var matRubber = MakeLit(urpLit, "M_CupHolder_Rubber", new Color(0.032f, 0.034f, 0.038f, 1f), 0.06f, 0f);

            // Base flange, outer sleeve, dark inner well, smooth brushed-chrome rim & 3 grip tabs
            MakeCyl("CupBaseFlange", holder, new(0f, 0.004f, 0f), new(0.100f, 0.004f, 0.100f), matBody);
            MakeCyl("CupOuterWall", holder, new(0f, 0.036f, 0f), new(0.088f, 0.036f, 0.088f), matBody);
            MakeCyl("CupInnerWell", holder, new(0f, 0.070f, 0f), new(0.076f, 0.005f, 0.076f), matWell);
            var rimGo = new GameObject("CupChromeRim");
            rimGo.transform.SetParent(holder, false);
            rimGo.transform.localPosition = new Vector3(0f, 0.073f, 0f);
            rimGo.AddComponent<MeshFilter>().sharedMesh = BuildFlatRingMesh("CupRimMesh", 24, 0.0375f, 0.0455f, 0.005f);
            var rimR = rimGo.AddComponent<MeshRenderer>();
            rimR.sharedMaterial = matChrome;
            rimR.shadowCastingMode = ShadowCastingMode.Off;
            rimR.receiveShadows = false;
            for (int i = 0; i < 3; i++)
            {
                float a = (i * 120f + 30f) * Mathf.Deg2Rad;
                MakeBox($"CupGrip_{i}", holder, new(Mathf.Cos(a) * 0.036f, 0.056f, Mathf.Sin(a) * 0.036f),
                    new(0.007f, 0.022f, 0.011f), matRubber, new(0f, -a * Mathf.Rad2Deg, 0f));
            }

            // Monster Energy 500 ml aluminum can (r=0.0335m, h=0.168m) rotated so neon-green claw + MONSTER + ENERGY face driver's eyes!
            var can = new GameObject("MonsterEnergy_Can_500ml").transform;
            can.SetParent(holder, false);
            can.localPosition = new Vector3(0f, 0.036f, 0f);
            Vector3 toEye = new Vector3(0.409f, 1.995f, 4.757f) - baseLocalPos;
            toEye.y = 0f;
            float yawToDriver = Mathf.Atan2(toEye.x, toEye.z) * Mathf.Rad2Deg;
            can.localRotation = Quaternion.Euler(0f, yawToDriver, 0f);

            if (cachedMonsterTex == null) cachedMonsterTex = BuildMonsterCanTexture();
            var matCanLabel = MakeLit(urpLit, "M_MonsterCan_Label", Color.white, 0.52f, 0.18f);
            if (matCanLabel.HasProperty("_BaseMap")) matCanLabel.SetTexture("_BaseMap", cachedMonsterTex);
            if (matCanLabel.HasProperty("_MainTex")) matCanLabel.SetTexture("_MainTex", cachedMonsterTex);
            // Subtle self-illumination on the label keeps the iconic green claw & MONSTER crisp inside the shaded cab!
            matCanLabel.EnableKeyword("_EMISSION");
            if (matCanLabel.HasProperty("_EmissionMap")) matCanLabel.SetTexture("_EmissionMap", cachedMonsterTex);
            if (matCanLabel.HasProperty("_EmissionColor")) matCanLabel.SetColor("_EmissionColor", new Color(0.18f, 0.22f, 0.18f, 1f));

            var matCanTop = MakeLit(urpLit, "M_MonsterCan_TopSilver", new Color(0.86f, 0.88f, 0.91f, 1f), 0.90f, 0.94f);
            var matCanGreen = MakeLit(urpLit, "M_MonsterCan_GreenRing", new Color(0.42f, 0.96f, 0.10f, 1f), 0.55f, 0.25f);

            // Cylindrical printed body (u=0.5 faces +Z directly toward the driver!)
            var bodyGo = new GameObject("CanBody");
            bodyGo.transform.SetParent(can, false);
            bodyGo.AddComponent<MeshFilter>().sharedMesh = BuildFrustumMesh("MonsterCanBodyMesh", 24, 0.0335f, 0.0335f, 0.146f);
            var bodyR = bodyGo.AddComponent<MeshRenderer>();
            bodyR.sharedMaterial = matCanLabel;
            bodyR.shadowCastingMode = ShadowCastingMode.Off;
            bodyR.receiveShadows = false;

            // Tapered brushed-silver aluminum shoulder, top lip, neon-green inner lid ring & silver pull-tab
            var neckGo = new GameObject("CanShoulder");
            neckGo.transform.SetParent(can, false);
            neckGo.transform.localPosition = new Vector3(0f, 0.146f, 0f);
            neckGo.AddComponent<MeshFilter>().sharedMesh = BuildFrustumMesh("MonsterCanNeckMesh", 24, 0.0335f, 0.0278f, 0.017f);
            var neckR = neckGo.AddComponent<MeshRenderer>();
            neckR.sharedMaterial = matCanTop;
            neckR.shadowCastingMode = ShadowCastingMode.Off;
            neckR.receiveShadows = false;

            MakeCyl("CanTopLid", can, new(0f, 0.163f, 0f), new(0.056f, 0.002f, 0.056f), matCanGreen);
            var lipGo = new GameObject("CanTopRim");
            lipGo.transform.SetParent(can, false);
            lipGo.transform.localPosition = new Vector3(0f, 0.165f, 0f);
            lipGo.AddComponent<MeshFilter>().sharedMesh = BuildFlatRingMesh("CanTopRimMesh", 24, 0.0255f, 0.0292f, 0.004f);
            var lipR = lipGo.AddComponent<MeshRenderer>();
            lipR.sharedMaterial = matCanTop;
            lipR.shadowCastingMode = ShadowCastingMode.Off;
            lipR.receiveShadows = false;

            MakeBox("CanPullTab", can, new(0f, 0.1665f, -0.004f), new(0.012f, 0.002f, 0.020f), matCanTop);
        }

        private static Transform BuildSimbaBobblehead(Transform parent, Vector3 baseLocalPos, Shader urpLit)
        {
            var doll = new GameObject("Cockpit_Bobblehead_Simba").transform;
            doll.SetParent(parent, false);
            doll.localPosition = baseLocalPos;
            Vector3 toEye = new Vector3(0.409f, 1.995f, 4.757f) - baseLocalPos;
            toEye.y = 0f;
            doll.localRotation = Quaternion.Euler(0f, Mathf.Atan2(toEye.x, toEye.z) * Mathf.Rad2Deg, 0f);

            var matBase = MakeLit(urpLit, "M_Bobble_Base", new Color(0.045f, 0.048f, 0.055f, 1f), 0.55f, 0.15f);
            var matGoldRim = MakeLit(urpLit, "M_Bobble_Gold", new Color(0.92f, 0.68f, 0.14f, 1f), 0.78f, 0.72f);
            var matFur = MakeLit(urpLit, "M_Bobble_LionGold", new Color(0.90f, 0.64f, 0.22f, 1f), 0.18f, 0f);
            var matCream = MakeLit(urpLit, "M_Bobble_Cream", new Color(0.97f, 0.88f, 0.68f, 1f), 0.16f, 0f);
            var matMane = MakeLit(urpLit, "M_Bobble_Mane", new Color(0.42f, 0.19f, 0.06f, 1f), 0.14f, 0f);
            var matSpring = MakeLit(urpLit, "M_Bobble_Spring", new Color(0.84f, 0.86f, 0.90f, 1f), 0.88f, 0.92f);
            var matEye = MakeLit(urpLit, "M_Bobble_Eye", new Color(0.02f, 0.02f, 0.025f, 1f), 0.95f, 0.05f);
            var matWhite = MakeLit(urpLit, "M_Bobble_White", Color.white, 0.90f, 0f);
            var matNose = MakeLit(urpLit, "M_Bobble_Nose", new Color(0.18f, 0.08f, 0.04f, 1f), 0.45f, 0f);
            var matCollar = MakeLit(urpLit, "M_Bobble_EnaCollar", new Color(0.95f, 0.36f, 0.03f, 1f), 0.25f, 0f);

            // Round weighted adhesive dashboard pedestal
            MakeCyl("BasePad", doll, new(0f, 0.005f, 0f), new(0.072f, 0.005f, 0.072f), matBase);
            MakeCyl("BaseTrim", doll, new(0f, 0.010f, 0f), new(0.062f, 0.0018f, 0.062f), matGoldRim);

            // Cute plump seated golden Simba lion body (+Z faces driver!)
            MakeSphere("Body", doll, new(0f, 0.036f, -0.004f), new(0.048f, 0.052f, 0.044f), matFur);
            MakeSphere("Tummy", doll, new(0f, 0.034f, 0.013f), new(0.032f, 0.036f, 0.020f), matCream);
            MakeCyl("EnaCollar", doll, new(0f, 0.058f, -0.002f), new(0.034f, 0.004f, 0.034f), matCollar);
            // Tiny front & seated back paws + curled tail with dark-brown tuft
            MakeSphere("PawFL", doll, new(-0.013f, 0.018f, 0.019f), new(0.015f, 0.013f, 0.020f), matFur);
            MakeSphere("PawFR", doll, new( 0.013f, 0.018f, 0.019f), new(0.015f, 0.013f, 0.020f), matFur);
            MakeSphere("PawBL", doll, new(-0.023f, 0.019f, 0.001f), new(0.016f, 0.016f, 0.022f), matFur);
            MakeSphere("PawBR", doll, new( 0.023f, 0.019f, 0.001f), new(0.016f, 0.016f, 0.022f), matFur);
            MakeSphere("TailBase", doll, new(0.024f, 0.022f, -0.018f), new(0.010f, 0.010f, 0.018f), matFur);
            MakeSphere("TailTuft", doll, new(0.029f, 0.028f, -0.024f), new(0.014f, 0.014f, 0.014f), matMane);

            // Visible coiled metallic spring connecting neck to oversized bobbling head
            for (int c = 0; c < 3; c++)
            {
                var coil = MakeCyl($"SpringCoil_{c}", doll, new(0f, 0.064f + c * 0.0045f, 0f), new(0.014f, 0.0014f, 0.014f), matSpring);
                coil.transform.localRotation = Quaternion.Euler(7f, c * 55f, 0f);
            }

            // Spring-loaded oversized head pivot
            var headPivot = new GameObject("Simba_BobbleHeadPivot").transform;
            headPivot.SetParent(doll, false);
            headPivot.localPosition = new Vector3(0f, 0.073f, 0f);

            // Fluffy 10-petal radial mane wreath (reads unmistakably as a lion!)
            for (int m = 0; m < 10; m++)
            {
                float a = (m / 10f) * Mathf.PI * 2f;
                MakeSphere($"Mane_{m}", headPivot, new(Mathf.Cos(a) * 0.028f, 0.024f + Mathf.Sin(a) * 0.027f, -0.006f),
                    new(0.027f, 0.027f, 0.032f), matMane);
            }
            MakeSphere("ManeBack", headPivot, new(0f, 0.024f, -0.015f), new(0.064f, 0.062f, 0.044f), matMane);

            // Golden head, cute round ears with cream inner dots
            MakeSphere("Head", headPivot, new(0f, 0.024f, 0.004f), new(0.056f, 0.052f, 0.050f), matFur);
            MakeSphere("EarL", headPivot, new(-0.022f, 0.048f, 0.004f), new(0.019f, 0.019f, 0.012f), matFur);
            MakeSphere("EarR", headPivot, new( 0.022f, 0.048f, 0.004f), new(0.019f, 0.019f, 0.012f), matFur);
            MakeSphere("EarInL", headPivot, new(-0.022f, 0.048f, 0.009f), new(0.010f, 0.010f, 0.005f), matCream);
            MakeSphere("EarInR", headPivot, new( 0.022f, 0.048f, 0.009f), new(0.010f, 0.010f, 0.005f), matCream);

            // Plump cream muzzle cheeks, chin & dark-brown button nose
            MakeSphere("MuzzleL", headPivot, new(-0.007f, 0.016f, 0.026f), new(0.018f, 0.015f, 0.016f), matCream);
            MakeSphere("MuzzleR", headPivot, new( 0.007f, 0.016f, 0.026f), new(0.018f, 0.015f, 0.016f), matCream);
            MakeSphere("Chin", headPivot, new(0f, 0.010f, 0.024f), new(0.014f, 0.010f, 0.012f), matCream);
            MakeSphere("Nose", headPivot, new(0f, 0.021f, 0.032f), new(0.011f, 0.008f, 0.008f), matNose);

            // Expressive glossy black eyes with crisp white catchlight dots
            MakeSphere("EyeL", headPivot, new(-0.012f, 0.030f, 0.024f), new(0.0095f, 0.0105f, 0.007f), matEye);
            MakeSphere("EyeR", headPivot, new( 0.012f, 0.030f, 0.024f), new(0.0095f, 0.0105f, 0.007f), matEye);
            MakeSphere("EyeDotL", headPivot, new(-0.0105f, 0.032f, 0.027f), new(0.0032f, 0.0032f, 0.0025f), matWhite);
            MakeSphere("EyeDotR", headPivot, new( 0.0135f, 0.032f, 0.027f), new(0.0032f, 0.0032f, 0.0025f), matWhite);

            return headPivot;
        }

        private static float ProbeRadioHousingTopY(Transform busRoot, Transform cockpitTr)
        {
            if (cockpitTr == null) return 1.652f;
            var mf = cockpitTr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return 1.652f;
            float bestY = 0f;
            var vs = mf.sharedMesh.vertices;
            for (int i = 0; i < vs.Length; i++)
            {
                Vector3 lp = busRoot.InverseTransformPoint(cockpitTr.TransformPoint(vs[i]));
                if (lp.x > -0.25f && lp.x < -0.08f && lp.z > 5.48f && lp.z < 5.66f && lp.y > 1.58f && lp.y < 1.72f)
                    if (lp.y > bestY) bestY = lp.y;
            }
            return bestY > 1.58f ? bestY : 1.652f;
        }

        /// <summary>
        /// Dresses either the seated captain (Kenya_Driver_Seated) or the rigged walking captain
        /// (Kenya_Player_Driver_Rigged) in the official executive ENA Coach Kenya VIP driver uniform:
        /// deep royal navy jacket &amp; tailored trousers, crisp white shirt, vibrant ENA orange tie,
        /// gold-striped shoulder epaulettes, ENA COACH left-chest logo badge, CAPTAIN gold nameplate,
        /// rear ENA COACH print, and peaked navy-and-gold captain cap.
        /// </summary>
        public static void ApplyEnaCoachUniform(GameObject driverRoot, bool isSeated)
        {
            if (driverRoot == null) return;
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");

            Color enaNavyJacket = new(0.058f, 0.112f, 0.240f, 1f);
            Color enaNavyPants = new(0.044f, 0.076f, 0.162f, 1f);
            Color crispWhite = new(0.95f, 0.96f, 0.98f, 1f);
            Color enaOrangeTie = new(0.96f, 0.36f, 0.02f, 1f);
            Color enaGold = new(1.00f, 0.72f, 0.08f, 1f);
            Color darkSkin = new(0.36f, 0.21f, 0.125f, 1f);
            Color shoeBlack = new(0.035f, 0.038f, 0.045f, 1f);

            bool hasCap = false;
            foreach (var r in driverRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r.name.IndexOf("CaptainCap", StringComparison.OrdinalIgnoreCase) >= 0) hasCap = true;
                var mats = r.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string mn = m.name.ToLowerInvariant();
                    if (mn.Contains("skin"))
                    {
                        SetColorBoth(m, darkSkin, 0.16f);
                    }
                    else if (mn.Contains("hair") || mn.Contains("eyebrow"))
                    {
                        SetColorBoth(m, new Color(0.06f, 0.05f, 0.045f, 1f), 0.12f);
                    }
                    else if (mn.Contains("tie"))
                    {
                        SetColorBoth(m, enaOrangeTie, 0.26f);
                    }
                    else if (mn.Contains("white"))
                    {
                        SetColorBoth(m, crispWhite, 0.12f);
                    }
                    else if (mn.Contains("suit.001") || r.name.IndexOf("Legs", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        SetColorBoth(m, enaNavyPants, 0.10f);
                    }
                    else if (mn.Contains("suit"))
                    {
                        SetColorBoth(m, enaNavyJacket, 0.14f);
                    }
                    else if (mn.Contains("captaincap_navy"))
                    {
                        SetColorBoth(m, enaNavyJacket, 0.18f);
                    }
                    else if (mn.Contains("captaincap_gold") || mn.Contains("emblem"))
                    {
                        SetColorBoth(m, enaGold, 0.78f);
                    }
                    else if (mn.Contains("visor") || mn.Contains("black"))
                    {
                        SetColorBoth(m, shoeBlack, 0.58f);
                    }
                }
                r.materials = mats;
            }

            // Attach 3D ENA Coach uniform insignia (parented to Chest bone on rigged walk avatar so it moves smoothly!)
            Transform chestParent = driverRoot.transform;
            if (!isSeated)
            {
                var foundChest = FindDeep(driverRoot.transform, "Chest") ?? FindDeep(driverRoot.transform, "Torso");
                if (foundChest != null) chestParent = foundChest;
            }
            var oldIns = chestParent.Find("ENA_UniformInsignia");
            if (oldIns != null) UnityEngine.Object.DestroyImmediate(oldIns.gameObject);
            var ins = new GameObject("ENA_UniformInsignia").transform;
            ins.SetParent(chestParent, false);

            var matNavy = MakeLit(urpLit, "M_EnaUni_Navy", enaNavyJacket, 0.16f, 0f);
            var matGold = MakeLit(urpLit, "M_EnaUni_Gold", enaGold, 0.80f, 0.78f);
            var matOrange = MakeLit(urpLit, "M_EnaUni_Orange", enaOrangeTie, 0.28f, 0f);
            var matVisor = MakeLit(urpLit, "M_EnaUni_Visor", shoeBlack, 0.85f, 0.15f);

            if (cachedEnaChestTex == null) cachedEnaChestTex = BuildEnaBadgeTexture(128, 64, compact: true);
            if (cachedEnaBackTex == null) cachedEnaBackTex = BuildEnaBadgeTexture(256, 96, compact: false);
            if (cachedCaptainTagTex == null) cachedCaptainTagTex = BuildCaptainTagTexture();

            float rScale = driverRoot.transform.lossyScale.x > 0.01f ? driverRoot.transform.lossyScale.x : 1f;
            void PlaceInsigniaInRootSpace(string nm, Vector3 rootPos, Vector3 size, Vector3 rootEuler, Material mat)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = nm;
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.position = driverRoot.transform.TransformPoint(rootPos);
                go.transform.rotation = driverRoot.transform.rotation * Quaternion.Euler(rootEuler);
                go.transform.localScale = size * rScale;
                go.transform.SetParent(ins, true);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            void PlaceBoxInRootSpace(string nm, Vector3 rootPos, Vector3 size, Vector3 rootEuler, Material mat)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = nm;
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.position = driverRoot.transform.TransformPoint(rootPos);
                go.transform.rotation = driverRoot.transform.rotation * Quaternion.Euler(rootEuler);
                go.transform.localScale = size * rScale;
                go.transform.SetParent(ins, true);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            float chestY = isSeated ? 0.648f : 1.385f;
            float chestZ = isSeated ? 0.114f : 0.174f;
            float backZ = isSeated ? -0.146f : -0.072f;
            float shY = isSeated ? 0.774f : 1.516f;
            float shZ = isSeated ? -0.022f : 0.062f;
            float shX = isSeated ? 0.132f : 0.138f;

            // Left & right captain shoulder epaulettes (navy strap + 3 gold stripes + orange edge bar)
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                float tiltZ = side < 0 ? 11f : -11f;
                PlaceBoxInRootSpace($"Epaulette_{tag}", new(side * shX, shY, shZ), new(0.088f, 0.011f, 0.042f), new(3f, 0f, tiltZ), matNavy);
                for (int b = 0; b < 3; b++)
                {
                    float bx = side * (shX + 0.008f + (b - 1) * 0.013f);
                    float by = shY + 0.006f - (b - 1) * 0.0022f;
                    PlaceBoxInRootSpace($"EpStripe_{tag}_{b}", new(bx, by, shZ), new(0.006f, 0.004f, 0.044f), new(3f, 0f, tiltZ), matGold);
                }
                PlaceBoxInRootSpace($"EpPiping_{tag}", new(side * (shX + 0.036f), shY + 0.001f, shZ), new(0.008f, 0.005f, 0.044f), new(3f, 0f, tiltZ), matOrange);
            }

            // Left-chest (-X when facing +Z) ENA COACH logo badge & right-chest (+X) gold CAPTAIN nameplate (rotate Y=180 so Quad -Z faces +Z forward!)
            var matChestBadge = MakeUnlitTex(unlit, "M_EnaUni_ChestBadge", cachedEnaChestTex);
            var matBackBadge = MakeUnlitTex(unlit, "M_EnaUni_BackBadge", cachedEnaBackTex);
            var matCapTag = MakeUnlitTex(unlit, "M_EnaUni_CaptainTag", cachedCaptainTagTex);
            PlaceInsigniaInRootSpace("EnaChestBadge", new(-0.072f, chestY, chestZ), new(0.074f, 0.038f, 1f), new(-4f, 172f, 0f), matChestBadge);
            PlaceInsigniaInRootSpace("CaptainNameplate", new(0.072f, chestY + 0.002f, chestZ), new(0.058f, 0.020f, 1f), new(-4f, 188f, 0f), matCapTag);
            PlaceInsigniaInRootSpace("EnaBackBadge", new(0f, chestY + 0.022f, backZ), new(0.200f, 0.074f, 1f), new(0f, 0f, 0f), matBackBadge);

            // Matching ENA Coach peaked captain cap on rigged walking driver if prefab doesn't already carry one!
            if (!hasCap && !isSeated)
            {
                var headBone = FindDeep(driverRoot.transform, "Head");
                if (headBone != null && headBone.Find("ENA_CaptainCap") == null)
                {
                    var cap = new GameObject("ENA_CaptainCap").transform;
                    cap.position = driverRoot.transform.TransformPoint(new(0f, 1.808f, 0.048f));
                    cap.rotation = driverRoot.transform.rotation;
                    cap.localScale = Vector3.one * rScale;
                    cap.SetParent(headBone, true);
                    MakeCyl("CapBand", cap, new(0f, 0.00f, 0f), new(0.218f, 0.028f, 0.240f), matNavy);
                    MakeCyl("CapCrown", cap, new(0f, 0.044f, -0.008f), new(0.268f, 0.032f, 0.282f), matNavy, new(-6f, 0f, 0f));
                    MakeCyl("CapGoldBraid", cap, new(0f, -0.014f, 0.006f), new(0.224f, 0.006f, 0.244f), matGold);
                    MakeCyl("CapVisor", cap, new(0f, -0.026f, 0.104f), new(0.196f, 0.006f, 0.125f), matVisor, new(16f, 0f, 0f));
                    MakeBox("CapEmblem", cap, new(0f, 0.028f, 0.122f), new(0.040f, 0.028f, 0.008f), matGold, new(-8f, 0f, 0f));
                }
            }
        }

        private static void SetColorBoth(Material m, Color col, float smoothness)
        {
            if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", col);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", Mathf.Clamp01(1f - smoothness));
        }

        private static Material MakeLit(Shader sh, string name, Color col, float smooth, float metal)
        {
            var m = new Material(sh) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            return m;
        }

        private static Material MakeUnlitTex(Shader sh, string name, Texture2D tex)
        {
            var m = new Material(sh) { name = name };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.color = Color.white;
            return m;
        }

        private static GameObject MakeBox(string nm, Transform p, Vector3 lp, Vector3 sc, Material mat, Vector3 eul = default)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            return FinishPrim(g, nm, p, lp, sc, eul, mat);
        }

        private static GameObject MakeCyl(string nm, Transform p, Vector3 lp, Vector3 sc, Material mat, Vector3 eul = default)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            return FinishPrim(g, nm, p, lp, sc, eul, mat);
        }

        private static GameObject MakeSphere(string nm, Transform p, Vector3 lp, Vector3 sc, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            return FinishPrim(g, nm, p, lp, sc, Vector3.zero, mat);
        }

        private static GameObject FinishPrim(GameObject g, string nm, Transform p, Vector3 lp, Vector3 sc, Vector3 eul, Material mat)
        {
            g.name = nm;
            var c = g.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
            g.transform.SetParent(p, false);
            g.transform.localPosition = lp;
            g.transform.localRotation = Quaternion.Euler(eul);
            g.transform.localScale = sc;
            var r = g.GetComponent<Renderer>();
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

        private static Mesh BuildFrustumMesh(string name, int segs, float rBot, float rTop, float height)
        {
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                // Offset by PI so u=0.5 faces +Z directly toward the driver!
                float a = u * Mathf.PI * 2f + Mathf.PI;
                float sx = -Mathf.Sin(a);
                float cz = Mathf.Cos(a);
                verts[i * 2] = new Vector3(sx * rBot, 0f, cz * rBot);
                verts[i * 2 + 1] = new Vector3(sx * rTop, height, cz * rTop);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                if (i < segs)
                {
                    int t = i * 6, v = i * 2;
                    tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                    tris[t + 3] = v + 2; tris[t + 4] = v + 1; tris[t + 5] = v + 3;
                }
            }
            var m = new Mesh { name = name, vertices = verts, uv = uvs, triangles = tris };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildFlatRingMesh(string name, int segs, float rIn, float rOut, float thick)
        {
            var verts = new Vector3[(segs + 1) * 4];
            var tris = new int[segs * 18];
            float hy = thick * 0.5f;
            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                int b = i * 4;
                verts[b] = new Vector3(c * rIn, hy, s * rIn);
                verts[b + 1] = new Vector3(c * rOut, hy, s * rOut);
                verts[b + 2] = new Vector3(c * rOut, -hy, s * rOut);
                verts[b + 3] = new Vector3(c * rIn, -hy, s * rIn);
                if (i < segs)
                {
                    int t = i * 18, n = b + 4;
                    tris[t] = b; tris[t + 1] = n; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = n; tris[t + 5] = n + 1;
                    tris[t + 6] = b + 1; tris[t + 7] = n + 1; tris[t + 8] = b + 2;
                    tris[t + 9] = b + 2; tris[t + 10] = n + 1; tris[t + 11] = n + 2;
                    tris[t + 12] = b + 3; tris[t + 13] = b; tris[t + 14] = n + 3;
                    tris[t + 15] = b; tris[t + 16] = n; tris[t + 17] = n + 3;
                }
            }
            var m = new Mesh { name = name, vertices = verts, triangles = tris };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ==================== PROCEDURAL CRISP 2D TEXTURES ====================

        private static Texture2D BuildMonsterCanTexture()
        {
            const int w = 256, h = 256;
            var buf = new Color32[w * h];
            var bg = new Color32(12, 14, 13, 255);
            var stripe = new Color32(18, 22, 19, 255);
            var neon = new Color32(118, 255, 22, 255);
            var bright = new Color32(210, 255, 118, 255);
            var darkGreen = new Color32(36, 98, 12, 255);
            var white = new Color32(246, 250, 248, 255);

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    buf[y * w + x] = ((x + y) & 3) == 0 ? stripe : bg;

            // Subtle neon-green accent trim bands near top & bottom of the can
            Rect(buf, w, h, 0, h - 10, w, 4, neon);
            Rect(buf, w, h, 0, h - 14, w, 2, darkGreen);
            Rect(buf, w, h, 0, 8, w, 4, neon);

            // Iconic jagged neon-green triple-claw "M" centered at x=128 (u=0.5, framed tightly inside front ~115 deg!)
            void ClawStroke(float xTop, float yTop, float xMid, float yMid, float xBot, float yBot, float rTop, float rBot)
            {
                const int steps = 46;
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    float omt = 1f - t;
                    float px = omt * omt * xTop + 2f * omt * t * xMid + t * t * xBot;
                    float py = omt * omt * yTop + 2f * omt * t * yMid + t * t * yBot;
                    float jag = Mathf.Sin(t * 24f) * 1.15f;
                    int rad = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(rTop, rBot, t)));
                    Disc(buf, w, h, Mathf.RoundToInt(px + jag), Mathf.RoundToInt(py), rad + 2, darkGreen);
                    Disc(buf, w, h, Mathf.RoundToInt(px + jag), Mathf.RoundToInt(py), rad, neon);
                    if (rad >= 2 && t < 0.72f)
                        Disc(buf, w, h, Mathf.RoundToInt(px + jag), Mathf.RoundToInt(py), Mathf.Max(1, rad - 1), bright);
                }
            }
            // Left hook + 3 signature descending vertical claw slashes (width ~52 px = 73 deg — fully visible from driver seat!)
            ClawStroke(98, 224, 108, 222, 113, 215, 3.6f, 2.4f);
            ClawStroke(110, 220, 114, 178, 112, 134, 4.4f, 1.5f);
            ClawStroke(128, 226, 130, 180, 129, 130, 4.8f, 1.5f);
            ClawStroke(146, 220, 149, 176, 147, 134, 4.4f, 1.5f);

            // Bold MONSTER + ENERGY branding centered directly beneath the triple-claw M (82 px = 115 deg -> all letters readable!)
            DrawWordCentered(buf, w, h, "MONSTER", 128, 102, 2, white, bold: true);
            Rect(buf, w, h, 88, 95, 80, 2, neon);
            DrawWordCentered(buf, w, h, "ENERGY", 128, 76, 2, neon, bold: true);
            Rect(buf, w, h, 98, 66, 60, 1, darkGreen);

            return MakeTex2D("TEX_MonsterCan_500ml", w, h, buf, FilterMode.Bilinear, TextureWrapMode.Repeat);
        }

        private static Texture2D BuildHazardButtonTexture()
        {
            const int w = 128, h = 48;
            var buf = new Color32[w * h];
            var rim = new Color32(150, 18, 10, 255);
            var red = new Color32(255, 42, 18, 255);
            var core = new Color32(255, 118, 58, 255);
            var white = new Color32(255, 255, 255, 255);

            Rect(buf, w, h, 0, 0, w, h, rim);
            Rect(buf, w, h, 3, 3, w - 6, h - 6, red);
            Rect(buf, w, h, 7, 7, w - 14, h - 14, core);
            // Crisp double-outline warning triangle centered on the red button
            Tri(buf, w, h, 64, 39, 44, 10, 84, 10, white);
            Tri(buf, w, h, 64, 32, 51, 14, 77, 14, red);
            Tri(buf, w, h, 64, 26, 56, 17, 72, 17, white);
            Tri(buf, w, h, 64, 22, 60, 19, 68, 19, red);

            return MakeTex2D("TEX_Dash_HazardGlow", w, h, buf, FilterMode.Bilinear, TextureWrapMode.Clamp);
        }

        private static Texture2D BuildEnaBadgeTexture(int w, int h, bool compact)
        {
            var buf = new Color32[w * h];
            var navy = new Color32(14, 26, 58, 255);
            var orange = new Color32(244, 92, 8, 255);
            var yellow = new Color32(255, 214, 28, 255);
            var white = new Color32(250, 252, 255, 255);

            Rect(buf, w, h, 0, 0, w, h, navy);
            Rect(buf, w, h, 3, 3, w - 6, h - 6, orange);
            Rect(buf, w, h, 6, 6, w - 12, h - 12, navy);
            int padTop = compact ? 28 : 42;
            Rect(buf, w, h, 10, padTop, w - 20, h - padTop - 9, orange);
            DrawWordCentered(buf, w, h, "ENA", w / 2, padTop + (compact ? 6 : 11), compact ? 3 : 4, yellow, bold: true);
            DrawWordCentered(buf, w, h, "COACH", w / 2, compact ? 10 : 14, compact ? 2 : 3, white, bold: true);
            return MakeTex2D(compact ? "TEX_EnaBadge_Chest" : "TEX_EnaBadge_Back", w, h, buf, FilterMode.Bilinear, TextureWrapMode.Clamp);
        }

        private static Texture2D BuildCaptainTagTexture()
        {
            const int w = 96, h = 32;
            var buf = new Color32[w * h];
            var border = new Color32(120, 82, 12, 255);
            var gold = new Color32(248, 198, 52, 255);
            var ink = new Color32(16, 20, 32, 255);
            Rect(buf, w, h, 0, 0, w, h, border);
            Rect(buf, w, h, 2, 2, w - 4, h - 4, gold);
            DrawWordCentered(buf, w, h, "CAPTAIN", w / 2, 9, 2, ink, bold: false);
            return MakeTex2D("TEX_EnaCaptainTag", w, h, buf, FilterMode.Bilinear, TextureWrapMode.Clamp);
        }

        private static Texture2D MakeTex2D(string name, int w, int h, Color32[] buf, FilterMode fm, TextureWrapMode wm)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, filterMode = fm, wrapMode = wm };
            t.SetPixels32(buf);
            t.Apply(false, false);
            return t;
        }

        private static void Rect(Color32[] b, int w, int h, int x, int y, int rw, int rh, Color32 c)
        {
            int x0 = Mathf.Max(0, x), y0 = Mathf.Max(0, y), x1 = Mathf.Min(w, x + rw), y1 = Mathf.Min(h, y + rh);
            for (int py = y0; py < y1; py++)
                for (int px = x0; px < x1; px++)
                    b[py * w + px] = c;
        }

        private static void Disc(Color32[] b, int w, int h, int cx, int cy, int r, Color32 c)
        {
            int r2 = r * r;
            int x0 = Mathf.Max(0, cx - r), x1 = Mathf.Min(w - 1, cx + r);
            int y0 = Mathf.Max(0, cy - r), y1 = Mathf.Min(h - 1, cy + r);
            for (int py = y0; py <= y1; py++)
                for (int px = x0; px <= x1; px++)
                {
                    int dx = px - cx, dy = py - cy;
                    if (dx * dx + dy * dy <= r2) b[py * w + px] = c;
                }
        }

        private static void Tri(Color32[] b, int w, int h, int x0, int y0, int x1, int y1, int x2, int y2, Color32 c)
        {
            int minX = Mathf.Max(0, Mathf.Min(x0, Mathf.Min(x1, x2)));
            int maxX = Mathf.Min(w - 1, Mathf.Max(x0, Mathf.Max(x1, x2)));
            int minY = Mathf.Max(0, Mathf.Min(y0, Mathf.Min(y1, y2)));
            int maxY = Mathf.Min(h - 1, Mathf.Max(y0, Mathf.Max(y1, y2)));
            float area = (x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0);
            if (Mathf.Abs(area) < 0.01f) return;
            for (int py = minY; py <= maxY; py++)
                for (int px = minX; px <= maxX; px++)
                {
                    float e0 = ((x1 - x0) * (py - y0) - (y1 - y0) * (px - x0)) * area;
                    float e1 = ((x2 - x1) * (py - y1) - (y2 - y1) * (px - x1)) * area;
                    float e2 = ((x0 - x2) * (py - y2) - (y0 - y2) * (px - x2)) * area;
                    if (e0 >= 0f && e1 >= 0f && e2 >= 0f) b[py * w + px] = c;
                }
        }

        private static void DrawWordCentered(Color32[] b, int w, int h, string txt, int cx, int y, int sc, Color32 c, bool bold)
        {
            int tw = txt.Length * 6 * sc - sc;
            int sx = cx - tw / 2;
            for (int i = 0; i < txt.Length; i++)
            {
                byte[] g = GetGlyph(txt[i]);
                if (g == null) continue;
                for (int row = 0; row < 7; row++)
                {
                    byte bits = g[row];
                    for (int col = 0; col < 5; col++)
                    {
                        if ((bits & (1 << (4 - col))) == 0) continue;
                        int px = sx + i * 6 * sc + col * sc;
                        int py = y + (6 - row) * sc;
                        Rect(b, w, h, px, py, bold ? sc + 1 : sc, sc, c);
                    }
                }
            }
        }

        private static byte[] GetGlyph(char ch) => char.ToUpperInvariant(ch) switch
        {
            'A' => new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            'C' => new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E },
            'E' => new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F },
            'G' => new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F },
            'H' => new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            'I' => new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E },
            'M' => new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 },
            'N' => new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 },
            'O' => new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
            'P' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 },
            'R' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 },
            'S' => new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E },
            'T' => new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 },
            'Y' => new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 },
            _ => null
        };
    }
}
