using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

#pragma warning disable IDE0130
namespace KenyaStreetSim.Editor
#pragma warning restore IDE0130
{
    /// <summary>
    /// Expands ALL 47 Kenyan towns from sparse roadside strips into sprawling, realistic multi-block Kenyan urban areas
    /// (Rows 2 &amp; 3 behind the main avenue: multi-story 4K office towers, apartments, commercial plazas with arcade overhangs,
    /// projecting balcony slabs, mabati roofs, parapet walls &amp; rooftop black Kentank water tanks).
    /// Batched into ONE single multi-submesh Mesh per town (zero colliders, zero shadows -> ~7 draw calls per town,
    /// streamed lazily by <see cref="KenyaWorldPerformanceManager"/> with zero driving hangs!).
    /// </summary>
    public static class KenyaUrbanTownExpansionBuilder
    {
        private const int SlotCount = 8; // 0=Office4K, 1=PlasterCream, 2=PlasterWarm, 3=StoneWall, 4=Glass4K, 5=Mabati, 6=Concrete, 7=KentankBlack

        private sealed class TownBatch
        {
            public readonly List<Vector3> verts = new(4096);
            public readonly List<Vector3> normals = new(4096);
            public readonly List<Vector2> uvs = new(4096);
            public readonly List<int>[] tris = new List<int>[SlotCount];
            public int buildingCount;

            public TownBatch()
            {
                for (int i = 0; i < SlotCount; i++) tris[i] = new List<int>(1024);
            }

            public void AddBox(int slot, Vector3 c, Vector3 right, Vector3 fwd, Vector3 sz, float uvScale = 0.25f)
            {
                Vector3 hx = right * (sz.x * 0.5f);
                Vector3 hy = Vector3.up * (sz.y * 0.5f);
                Vector3 hz = fwd * (sz.z * 0.5f);
                var tl = tris[slot];
                float ux = Mathf.Max(1f, sz.x * uvScale);
                float uy = Mathf.Max(1f, sz.y * uvScale);
                float uz = Mathf.Max(1f, sz.z * uvScale);

                void Q(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Vector3 n, float u, float v)
                {
                    int b = verts.Count;
                    verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
                    normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);
                    uvs.Add(new(0, 0)); uvs.Add(new(u, 0)); uvs.Add(new(u, v)); uvs.Add(new(0, v));
                    tl.Add(b); tl.Add(b + 1); tl.Add(b + 2);
                    tl.Add(b); tl.Add(b + 2); tl.Add(b + 3);
                }

                Q(c - hx + hy - hz, c - hx + hy + hz, c + hx + hy + hz, c + hx + hy - hz, Vector3.up, ux, uz);
                Q(c - hx - hy + hz, c + hx - hy + hz, c + hx + hy + hz, c - hx + hy + hz, fwd,        ux, uy);
                Q(c + hx - hy - hz, c - hx - hy - hz, c - hx + hy - hz, c + hx + hy - hz, -fwd,       ux, uy);
                Q(c + hx - hy + hz, c + hx - hy - hz, c + hx + hy - hz, c + hx + hy + hz, right,      uz, uy);
                Q(c - hx - hy - hz, c - hx - hy + hz, c - hx + hy + hz, c - hx + hy - hz, -right,     uz, uy);
            }
        }

        public static int BuildAllExpandedKenyanUrbanTowns(Transform worldParent)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            var root = new GameObject("Kenya_Urban_Town_Blocks").transform;
            root.SetParent(worldParent, false);

            var tOffA = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/KenyaOfficeFacade_4K_Albedo.png");
            var tOffN = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/KenyaOfficeFacade_4K_Normal.png");
            var tWinA = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/WindowFacade_4K_Albedo.png");
            var tWinN = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/WindowFacade_4K_Normal.png");
            var tConA = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/StationConcrete_4K_Albedo.png");
            var tPlsA = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Plaster_Albedo.jpg");
            var tStnA = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_KenyaStoneWall_Albedo.jpg");
            var tMabA = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/CC0_PBR/ACG_KenyaMabatiRoof_Albedo.jpg");

            Material[] palette =
            {
                MakePbr("Urb_Office4K",     urpLit, new Color(0.95f, 0.94f, 0.92f), 0.28f, 0.08f, tOffA, tOffN),
                MakePbr("Urb_PlasterCream", urpLit, new Color(0.90f, 0.86f, 0.78f), 0.16f, 0.00f, tPlsA, null),
                MakePbr("Urb_PlasterWarm",  urpLit, new Color(0.84f, 0.74f, 0.62f), 0.16f, 0.00f, tPlsA, null),
                MakePbr("Urb_StoneWall",    urpLit, new Color(0.76f, 0.72f, 0.66f), 0.18f, 0.00f, tStnA, null),
                MakePbr("Urb_Glass4K",      urpLit, new Color(0.72f, 0.84f, 0.94f), 0.88f, 0.38f, tWinA, tWinN),
                MakePbr("Urb_MabatiRoof",   urpLit, new Color(0.62f, 0.44f, 0.38f), 0.40f, 0.46f, tMabA, null),
                MakePbr("Urb_ConcreteTrim", urpLit, new Color(0.80f, 0.79f, 0.76f), 0.20f, 0.02f, tConA, null),
                MakePbr("Urb_KentankBlack", urpLit, new Color(0.10f, 0.10f, 0.12f), 0.26f, 0.06f, null,  null),
            };

            // Collect existing stations, petrol stations, hotels, schools, airports & landmark buildings so zero overlap occurs!
            var keepClear = new List<(Vector2 xz, float r)>(192);
            foreach (var z in Object.FindObjectsByType<BusStageZone>(FindObjectsInactive.Include))
                keepClear.Add((new(z.transform.position.x, z.transform.position.z), KenyaEnaTerminalBuilder.IsFlagshipHub(z.stageIndex) ? 66f : 46f));
            foreach (var z in Object.FindObjectsByType<KenyaFuelStationZone>(FindObjectsInactive.Include))
                keepClear.Add((new(z.transform.position.x, z.transform.position.z), 36f));
            foreach (var z in Object.FindObjectsByType<KenyaServiceGarageZone>(FindObjectsInactive.Include))
                keepClear.Add((new(z.transform.position.x, z.transform.position.z), 38f));
            foreach (var z in Object.FindObjectsByType<KenyaMealStopZone>(FindObjectsInactive.Include))
                keepClear.Add((new(z.transform.position.x, z.transform.position.z), 38f));
            foreach (var z in Object.FindObjectsByType<KenyaSchoolCrossingZone>(FindObjectsInactive.Include))
                keepClear.Add((new(z.transform.position.x, z.transform.position.z), 40f));
            foreach (var lmName in new[] { "Kisii_Gusii_Stadium", "KisiiLandmark_0", "KisiiLandmark_1", "KisiiLandmark_2", "KisiiLandmark_3", "Kericho_Tea_Factory", "Naivasha_FlowerFarm_Greenhouses", "KICC_Tower_Nairobi", "Britam_Tower_Nairobi", "UAP_Tower_Nairobi", "IM_Tower_Nairobi" })
            {
                var g = GameObject.Find(lmName);
                if (g != null) keepClear.Add((new(g.transform.position.x, g.transform.position.z), lmName.Contains("Stadium") ? 52f : 30f));
            }
            keepClear.Add((KenyaNetworkData.ScaleXZ(135f, -45f), 115f));
            keepClear.Add((KenyaNetworkData.ScaleXZ(-1615f, 915f), 115f));
            keepClear.Add((KenyaNetworkData.ScaleXZ(-1075f, 1085f), 115f));
            keepClear.Add((KenyaNetworkData.ScaleXZ(840f, -455f), 115f));

            bool IsClearOfSites(Vector2 p)
            {
                for (int i = 0; i < keepClear.Count; i++)
                    if ((p - keepClear[i].xz).sqrMagnitude < keepClear[i].r * keepClear[i].r) return false;
                return true;
            }

            const string meshDir = "Assets/KenyaStreetSim/Meshes/Towns";
            const string packPath = "Assets/KenyaStreetSim/Meshes/Towns/Kenya_Urban_Blocks.asset";
            if (!Directory.Exists(meshDir)) Directory.CreateDirectory(meshDir);
            if (AssetDatabase.LoadMainAssetAtPath(packPath) != null) AssetDatabase.DeleteAsset(packPath);
            bool createdPack = false;

            var terrMc = GameObject.Find("FullKenyaTerrainHills")?.GetComponent<MeshCollider>();
            var rng = new System.Random(254777);
            int totalBuildings = 0;

            for (int h = 0; h < KenyaNetworkData.Hubs.Length; h++)
            {
                var hub = KenyaNetworkData.Hubs[h];
                bool isMajor = hub.tier == KenyaNetworkData.TownTier.MajorCity || KenyaEnaTerminalBuilder.IsFlagshipHub(h);
                bool isRegional = hub.tier == KenyaNetworkData.TownTier.RegionalHub;

                float arcMax = isMajor ? 255f : (isRegional ? 180f : 118f);
                float arcStep = isMajor ? 28f : (isRegional ? 30f : 32f);
                float[] rowDepths = isMajor
                    ? new[] { 46f, 76f, 108f, 138f }
                    : (isRegional ? new[] { 42f, 72f, 102f } : new[] { 38f, 66f });

                var batch = new TownBatch();
                var placedLocal = new List<Vector2>(96);

                for (float arc = -arcMax; arc <= arcMax; arc += arcStep)
                {
                    if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, arc, out Vector3 rPt, out Vector3 rFwd))
                        continue;
                    Vector3 flatFwd = new(rFwd.x, 0f, rFwd.z);
                    if (flatFwd.sqrMagnitude < 0.001f) continue;
                    flatFwd.Normalize();
                    Vector3 right = Vector3.Cross(Vector3.up, flatFwd).normalized;
                    float yaw = Mathf.Atan2(flatFwd.x, flatFwd.z) * Mathf.Rad2Deg;

                    for (int side = -1; side <= 1; side += 2)
                    {
                        for (int ri = 0; ri < rowDepths.Length; ri++)
                        {
                            // Keep natural Kenyan urban spacing (leaves realistic alleys/streets & trees between blocks!)
                            if (rng.NextDouble() < (ri >= 2 ? 0.34 : 0.18)) continue;

                            float jitterA = (float)(rng.NextDouble() - 0.5) * 6.5f;
                            float jitterD = (float)(rng.NextDouble() - 0.5) * 5.0f;
                            Vector3 wp = rPt + flatFwd * jitterA + right * (side * (rowDepths[ri] + jitterD));
                            Vector2 wpXZ = new(wp.x, wp.z);

                            if (!KenyaNetworkData.IsClearOfAllRoundabouts(wpXZ, 40f)) continue;
                            if (KenyaNetworkData.GetRiverChannelCarveDepth(wpXZ) > 0.15f) continue;
                            if (!IsClearOfSites(wpXZ)) continue;

                            float bw = 11.5f + (float)rng.NextDouble() * (isMajor ? 10.5f : 7.0f);
                            float bd = 10.0f + (float)rng.NextDouble() * (isMajor ? 8.5f : 6.0f);
                            if (!KenyaNetworkData.IsFootprintClearOfAllRoads(wp, bw * 0.55f, bd * 0.55f, yaw, minBufferFromTarmacEdge: 7.5f)) continue;

                            bool overlap = false;
                            float minSep = (bw + bd) * 0.58f;
                            for (int p = 0; p < placedLocal.Count; p++)
                                if ((wpXZ - placedLocal[p]).sqrMagnitude < minSep * minSep) { overlap = true; break; }
                            if (overlap) continue;
                            placedLocal.Add(wpXZ);

                            float gy = KenyaNetworkData.GetElevationAt(wpXZ);
                            if (terrMc != null && terrMc.Raycast(new Ray(new Vector3(wp.x, gy + 80f, wp.z), Vector3.down), out RaycastHit th, 160f))
                                gy = th.point.y;
                            // Skip submerged ocean/lake cells
                            if (gy < 0.85f) continue;

                            int stories;
                            if (hub.tier == KenyaNetworkData.TownTier.MajorCity)
                                stories = ri == 0 ? rng.Next(4, 10) : (ri == 1 ? rng.Next(3, 8) : rng.Next(2, 6));
                            else if (isMajor) // Kisii, Migori, Busia flagship hubs
                                stories = ri == 0 ? rng.Next(3, 7) : rng.Next(2, 5);
                            else if (isRegional)
                                stories = ri == 0 ? rng.Next(2, 6) : rng.Next(2, 4);
                            else
                                stories = rng.Next(1, 4);

                            float bh = stories * 3.25f + 0.6f;
                            float bYaw = yaw + (float)(rng.NextDouble() - 0.5) * 6f;
                            Quaternion bRot = Quaternion.Euler(0f, bYaw, 0f);
                            Vector3 bR = bRot * Vector3.right;
                            Vector3 bF = bRot * Vector3.forward;

                            int wallSlot = (stories >= 5) ? (rng.NextDouble() < 0.55 ? 0 : (rng.NextDouble() < 0.5 ? 4 : 1))
                                         : (rng.Next(0, 4));
                            Vector3 basePos = new(wp.x, gy, wp.z);

                            // Deep hillside foundation plinth so zero buildings ever float on Kisii/Eldoret/Kericho slopes
                            batch.AddBox(6, basePos + Vector3.up * -3.1f, bR, bF, new(bw + 0.4f, 6.4f, bd + 0.4f), 0.2f);
                            // Main shaft
                            batch.AddBox(wallSlot, basePos + Vector3.up * (bh * 0.5f), bR, bF, new(bw, bh, bd), wallSlot == 0 || wallSlot == 4 ? 0.14f : 0.22f);
                            // Ground-floor arcade overhang on 2+ story commercial blocks
                            if (stories >= 2)
                                batch.AddBox(6, basePos + Vector3.up * 3.5f, bR, bF, new(bw + 1.1f, 0.30f, bd + 1.1f), 0.2f);
                            // Window glass band on non-glass multi-story blocks
                            if (stories >= 3 && wallSlot != 4 && wallSlot != 0)
                                batch.AddBox(4, basePos + Vector3.up * (bh * 0.58f), bR, bF, new(bw + 0.22f, bh * 0.44f, bd + 0.22f), 0.18f);
                            // Roof: mabati pitched/flat cap on low-rise (1-3 story), parapet + rooftop Kentank on 3+ story flats/plazas!
                            if (stories <= 2)
                                batch.AddBox(5, basePos + Vector3.up * (bh + 0.35f), bR, bF, new(bw + 0.7f, 0.65f, bd + 0.7f), 0.28f);
                            else
                            {
                                batch.AddBox(6, basePos + Vector3.up * (bh + 0.45f), bR, bF, new(bw + 0.45f, 0.85f, bd + 0.45f), 0.2f);
                                if (rng.NextDouble() < 0.65)
                                {
                                    Vector3 tk = basePos + Vector3.up * (bh + 1.65f) + bR * (bw * 0.22f);
                                    batch.AddBox(7, tk, bR, bF, new(1.7f, 1.8f, 1.7f), 0.4f);
                                }
                            }
                            batch.buildingCount++;
                        }
                    }
                }

                if (batch.verts.Count == 0) continue;
                var activeMats = new List<Material>(SlotCount);
                var activeTris = new List<List<int>>(SlotCount);
                for (int s = 0; s < SlotCount; s++)
                {
                    if (batch.tris[s].Count > 0) { activeMats.Add(palette[s]); activeTris.Add(batch.tris[s]); }
                }
                if (activeTris.Count == 0) continue;

                var mesh = new Mesh { name = $"UrbanBlock_{h:00}_{hub.name}" };
                if (batch.verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(batch.verts);
                mesh.SetNormals(batch.normals);
                mesh.SetUVs(0, batch.uvs);
                mesh.subMeshCount = activeTris.Count;
                for (int s = 0; s < activeTris.Count; s++) mesh.SetTriangles(activeTris[s], s);
                mesh.RecalculateBounds();

                if (!createdPack) { AssetDatabase.CreateAsset(mesh, packPath); createdPack = true; }
                else AssetDatabase.AddObjectToAsset(mesh, packPath);

                var go = new GameObject($"Urban_{h:00}_{hub.name}");
                go.transform.SetParent(root, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = activeMats.ToArray();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                totalBuildings += batch.buildingCount;
            }

            Debug.Log($"[KenyaUrbanTownExpansionBuilder] Built {totalBuildings} batched multi-block urban buildings across {KenyaNetworkData.Hubs.Length} Kenyan towns!");
            return totalBuildings;
        }

        private static Material MakePbr(string name, Shader sh, Color col, float smooth, float metal, Texture2D alb, Texture2D nrm)
        {
            string path = $"Assets/KenyaStreetSim/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.SetTexture("_BaseMap", alb);
            if (nrm != null) { m.EnableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", 1.15f); }
            else { m.DisableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", null); }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
