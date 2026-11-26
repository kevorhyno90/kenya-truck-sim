using TMPro;
using UnityEditor;
using UnityEngine;

namespace KenyaStreetSim.Editor
{
    /// <summary>
    /// Builds 5 Authentic Kenyan Police Highway Roadblocks across major corridors:
    /// - Movable Red/White Striped Boom Barrier (NO blocking collider so AI never jams!)
    /// - High-Visibility Orange/White Cones + Blue/White "STOP - KENYA POLICE CHECK" Signboard
    /// - Pulsing Blue/Red Tripod Beacon + Real Sculpted Blender Patrol Pickup cleanly off on the left shoulder
    /// - 2 REAL 49-bone Rigged 3D Uniformed Kenyan Police Officers (Royal Navy + Neon Lime Reflective Vest + Peaked Cap!)
    ///   wired to KenyaPoliceRoadblock so Officer #1 walks ALL THE WAY AROUND your bus & waves you through!
    /// </summary>
    public static class KenyaPoliceRoadblockBuilder
    {
        private const string PoliceOfficerAssetPath = "Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Police_Officer_Rigged.glb";
        private const string PatrolHiluxAssetPath   = "Assets/KenyaStreetSim/ImportedModels/RealTraffic/Kenya_Hilux_DoubleCab_Pickup.glb";

        public static int BuildAllRoadblocks(Transform worldParent)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            var root = new GameObject("Kenya_Police_Highway_Roadblocks").transform;
            root.SetParent(worldParent, false);

            Material matRed     = MakeMat("RB_Red", urpLit, new Color(0.88f, 0.14f, 0.12f), 0.55f, 0.1f);
            Material matWhite   = MakeMat("RB_White", urpLit, new Color(0.95f, 0.96f, 0.98f), 0.62f, 0.05f);
            Material matYellow  = MakeMat("RB_Yellow", urpLit, new Color(0.96f, 0.78f, 0.10f), 0.45f, 0.1f);
            Material matOrange  = MakeMat("RB_Orange", urpLit, new Color(0.98f, 0.42f, 0.06f), 0.45f, 0.05f);
            Material matSteel   = MakeMat("RB_Steel", urpLit, new Color(0.22f, 0.25f, 0.30f), 0.65f, 0.72f);
            Material matSignBlu = MakeMat("RB_PoliceBlue", urpLit, new Color(0.08f, 0.24f, 0.62f), 0.45f, 0.1f);
            Material matBoot    = MakeMat("RB_OfficerBoot", urpLit, new Color(0.09f, 0.09f, 0.10f), 0.30f, 0.1f);
            Material matBeacon  = MakeMat("RB_BeaconGlow", urpLit, new Color(0.25f, 0.62f, 1.0f), 0.85f, 0.0f, new Color(0.15f, 0.55f, 1f) * 3.5f);
            Material matLightR  = MakeMat("RB_BarRed", urpLit, new Color(0.95f, 0.12f, 0.12f), 0.85f, 0.0f, new Color(1f, 0.12f, 0.10f) * 2.8f);
            Material matLightB  = MakeMat("RB_BarBlue", urpLit, new Color(0.12f, 0.45f, 1.0f), 0.85f, 0.0f, new Color(0.12f, 0.48f, 1f) * 2.8f);

            var realOfficerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PoliceOfficerAssetPath);
            var patrolPickupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PatrolHiluxAssetPath);

            (int highwayIdx, float progress, string title)[] placements =
            {
                ( 7, 0.28f, "MAI MAHIU – NAROK B3 MAJOR POLICE ROADBLOCK"),
                (12, 0.84f, "SALGAA – TOTAL A104 MAJOR POLICE ROADBLOCK"),
                ( 4, 0.56f, "KATITO – AHERO A1 MAJOR POLICE ROADBLOCK"),
                (14, 0.17f, "EMALI – MTITO ANDEI A109 MAJOR POLICE ROADBLOCK"),
                (13, 0.55f, "ELDORET – TURBO A104 MAJOR POLICE ROADBLOCK")
            };

            int built = 0;
            for (int i = 0; i < placements.Length; i++)
            {
                var p = placements[i];
                if (p.highwayIdx < 0 || p.highwayIdx >= KenyaNetworkData.Highways.Length) continue;
                var hDef = KenyaNetworkData.Highways[p.highwayIdx];
                var samples = KenyaNetworkData.SampleHighway(hDef, 6f);
                if (samples == null || samples.Count < 8) continue;

                int baseIdx = Mathf.Clamp(Mathf.RoundToInt(p.progress * (samples.Count - 1)), 3, samples.Count - 4);
                int idx = -1;
                for (int delta = 0; delta < samples.Count; delta++)
                {
                    int[] tries = delta == 0 ? new[] { baseIdx } : new[] { baseIdx + delta, baseIdx - delta };
                    for (int t = 0; t < tries.Length; t++)
                    {
                        int candIdx = tries[t];
                        if (candIdx < 4 || candIdx >= samples.Count - 4) continue;
                        Vector2 candXZ = new Vector2(samples[candIdx].x, samples[candIdx].z);
                        if (!KenyaNetworkData.IsClearOfAllRoundabouts(candXZ, 95f)) continue;
                        bool nearTown = false;
                        for (int h = 0; h < KenyaNetworkData.Hubs.Length; h++)
                        {
                            if (Vector2.Distance(candXZ, KenyaNetworkData.Hubs[h].xz) < 55f) { nearTown = true; break; }
                        }
                        if (!nearTown) { idx = candIdx; break; }
                    }
                    if (idx >= 0) break;
                }
                if (idx < 0) continue;

                Vector3 centerPt = samples[idx];
                centerPt.y = KenyaNetworkData.GetElevationAt(centerPt.x, centerPt.z);
                Vector3 fwd = (samples[idx + 1] - samples[idx - 1]);
                if (fwd.sqrMagnitude < 0.01f) continue;
                fwd.Normalize();

                float hw = KenyaNetworkData.GetRoadHalfWidthAt(hDef, new Vector2(centerPt.x, centerPt.z));
                float extraShift = Mathf.Max(0f, hw - 7.0f);

                Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
                var cpGo = new GameObject($"PoliceRoadblock_{i}_{p.highwayIdx}");
                cpGo.transform.SetParent(root, false);
                cpGo.transform.SetPositionAndRotation(centerPt, rot);

                var ctrl = cpGo.AddComponent<KenyaPoliceRoadblock>();
                ctrl.checkpointName = p.title;

                float pedX = -6.45f - extraShift;
                Box("BarrierPedestal", cpGo.transform, new Vector3(pedX, 0.58f, 0f), new Vector3(0.56f, 1.16f, 0.56f), matYellow);
                Box("PedestalCap",     cpGo.transform, new Vector3(pedX, 1.20f, 0f), new Vector3(0.62f, 0.10f, 0.62f), matSteel);

                var beaconObj = Cyl("CheckpointBeacon", cpGo.transform, new Vector3(pedX, 1.38f, 0f), new Vector3(0.24f, 0.14f, 0.24f), matBeacon, Quaternion.identity);
                ctrl.beaconLightRenderer = beaconObj.GetComponent<Renderer>();

                var boomPivot = new GameObject("BoomBarrierPivot").transform;
                boomPivot.SetParent(cpGo.transform, false);
                boomPivot.localPosition = new Vector3(pedX + 0.25f, 1.02f, 0f);
                int boomSegs = Mathf.Clamp(Mathf.RoundToInt((hw - 0.6f) / 0.85f), 6, 10);
                for (int seg = 0; seg < boomSegs; seg++)
                {
                    float xSeg = 0.42f + seg * 0.85f;
                    Box($"BoomStripe_{seg}", boomPivot, new Vector3(xSeg, 0f, 0f), new Vector3(0.84f, 0.12f, 0.10f), (seg % 2 == 0) ? matRed : matWhite);
                }
                ctrl.boomBarrierPivot = boomPivot;

                float signX = pedX - 2.4f;
                Box("SignPost", cpGo.transform, new Vector3(signX, 1.25f, -10.5f), new Vector3(0.10f, 2.50f, 0.10f), matSteel);
                Box("SignBoard", cpGo.transform, new Vector3(signX, 2.15f, -10.5f), new Vector3(2.25f, 0.92f, 0.08f), matSignBlu);
                WorldSign("SignFrontTxt", cpGo.transform, "STOP — KENYA POLICE\nMAJOR ROADBLOCK", new Vector3(signX, 2.15f, -10.56f), new Vector2(2.15f, 0.84f), 2.1f, Color.white, Quaternion.identity);
                WorldSign("SignRearTxt",  cpGo.transform, "KENYA POLICE CHECK\nSAFARI NJEMA", new Vector3(signX, 2.15f, -10.44f), new Vector2(2.15f, 0.84f), 2.0f, Color.white, Quaternion.Euler(0f, 180f, 0f));

                Vector3[] conePos =
                {
                    new Vector3(pedX - 0.45f, 0f, -6.5f),
                    new Vector3(pedX - 0.45f, 0f, -3.2f),
                    new Vector3(-0.35f, 0f, -3.5f),
                    new Vector3(-0.35f, 0f,  2.8f)
                };
                for (int c = 0; c < conePos.Length; c++)
                    BuildTrafficCone(cpGo.transform, $"PoliceCone_{c}", conePos[c], matOrange, matWhite, matBoot);

                // REAL 49-BONE RIGGED KENYA POLICE INSPECTOR #1 (Walks all the way around your bus!)
                var off1 = SpawnRealPoliceOfficer(cpGo.transform, "InspectorOfficer_Real", realOfficerPrefab,
                    new Vector3(pedX + 0.45f, 0f, -2.4f), Quaternion.Euler(0f, 118f, 0f),
                    out bool rigged1, out Transform aL1, out Transform aR1, out Transform fR1,
                    out Transform lL1, out Transform sL1, out Transform lR1, out Transform sR1);
                ctrl.inspectorOfficer = off1;
                ctrl.officerUsesSkeletalRig = rigged1;
                ctrl.officerLeftArm = aL1;
                ctrl.officerRightArm = aR1;
                ctrl.officerRightForeArm = fR1;
                ctrl.officerLeftLeg = lL1;
                ctrl.officerLeftShin = sL1;
                ctrl.officerRightLeg = lR1;
                ctrl.officerRightShin = sR1;

                // REAL 49-BONE RIGGED GUARD OFFICER #2 beside parked patrol truck!
                var off2 = SpawnRealPoliceOfficer(cpGo.transform, "GuardOfficer_Real", realOfficerPrefab,
                    new Vector3(pedX - 2.0f, 0f, 2.2f), Quaternion.Euler(0f, 145f, 0f),
                    out _, out Transform aL2, out Transform aR2, out _, out _, out _, out _, out _);
                ctrl.guardRoot = off2;
                ctrl.guardLeftArm = aL2;
                ctrl.guardRightArm = aR2;

                // REAL SCULPTED BLENDER PATROL PICKUP parked cleanly off on the grass shoulder!
                BuildParkedRealPolicePickup(cpGo.transform, patrolPickupPrefab,
                    new Vector3(pedX - 3.8f, 0f, 4.2f), Quaternion.Euler(0f, 14f, 0f),
                    matWhite, matLightR, matLightB, matSteel);

                built++;
            }

            return built;
        }

        private static Transform SpawnRealPoliceOfficer(
            Transform parent, string name, GameObject officerPrefab, Vector3 localPos, Quaternion localRot,
            out bool isRigged, out Transform armL, out Transform armR, out Transform foreR,
            out Transform legL, out Transform shinL, out Transform legR, out Transform shinR)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = localRot;

            armL = armR = foreR = legL = shinL = legR = shinR = null;
            isRigged = false;

            if (officerPrefab != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(officerPrefab);
                inst.name = "KenyaPoliceOfficerModel";
                inst.transform.SetParent(root, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one * 0.98f;

                isRigged = true;
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                {
                    switch (t.name)
                    {
                        case "UpperArm.L": armL = t; break;
                        case "UpperArm.R": armR = t; break;
                        case "LowerArm.R": foreR = t; break;
                        case "UpperLeg.L": legL = t; break;
                        case "LowerLeg.L": shinL = t; break;
                        case "UpperLeg.R": legR = t; break;
                        case "LowerLeg.R": shinR = t; break;
                    }
                }
            }
            return root;
        }

        private static void BuildParkedRealPolicePickup(
            Transform parent, GameObject pickupPrefab, Vector3 localPos, Quaternion localRot,
            Material matWhite, Material matBarRed, Material matBarBlue, Material matSteel)
        {
            var g = new GameObject("ParkedKenyaPolicePatrol").transform;
            g.SetParent(parent, false);
            g.localPosition = localPos;
            g.localRotation = localRot;

            if (pickupPrefab != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pickupPrefab);
                inst.name = "SculptedPoliceHilux";
                inst.transform.SetParent(g, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                // Repaint main pickup body crisp Kenya Police White!
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.sharedMaterial != null && r.sharedMaterial.name.ToLowerInvariant().Contains("paint"))
                    {
                        r.sharedMaterial = matWhite;
                    }
                }
                // Mount authentic Kenya Police Red/Blue LED Roof Lightbar cleanly on the cab roof!
                Box("LightbarMount", g, new Vector3(0f, 1.88f, 0.35f), new Vector3(1.18f, 0.06f, 0.24f), matSteel);
                Box("BarRed",        g, new Vector3(-0.34f, 1.94f, 0.35f), new Vector3(0.46f, 0.10f, 0.20f), matBarRed);
                Box("BarBlue",       g, new Vector3( 0.34f, 1.94f, 0.35f), new Vector3(0.46f, 0.10f, 0.20f), matBarBlue);
            }
        }

        private static void BuildTrafficCone(Transform parent, string name, Vector3 localPos, Material matOrange, Material matWhite, Material matBase)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.localPosition = localPos;
            Box("Base", g, new Vector3(0f, 0.04f, 0f), new Vector3(0.46f, 0.08f, 0.46f), matBase);
            Cyl("Lower", g, new Vector3(0f, 0.26f, 0f), new Vector3(0.32f, 0.20f, 0.32f), matOrange, Quaternion.identity);
            Cyl("Band",  g, new Vector3(0f, 0.48f, 0f), new Vector3(0.22f, 0.08f, 0.22f), matWhite, Quaternion.identity);
            Cyl("Top",   g, new Vector3(0f, 0.64f, 0f), new Vector3(0.13f, 0.10f, 0.13f), matOrange, Quaternion.identity);
        }

        private static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scl, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scl;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject Cyl(string name, Transform parent, Vector3 pos, Vector3 scl, Material mat, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scl;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void WorldSign(string name, Transform parent, string text, Vector3 pos, Vector2 size, float fontSize, Color col, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = col;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = size;
        }

        private static Material MakeMat(string name, Shader shader, Color col, float smooth, float metal, Color? emission = null)
        {
            string path = $"Assets/KenyaStreetSim/Materials/M_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
