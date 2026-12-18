using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

#pragma warning disable IDE0130
namespace KenyaStreetSim.Editor
#pragma warning restore IDE0130
{
    /// <summary>
    /// Spatial static mesh batcher that collapses tens of thousands of individual primitive/prop MeshRenderers
    /// into compact 320m x 320m per-material mesh chunks stored in GitHub-safe (&lt; 45 MB) sharded asset packs,
    /// AND deduplicates all AI traffic vehicles + all twin sister ENA Coach Marcopolo G7 buses (highway +
    /// terminal parked + terminal live shuttles) into shared combined meshes so VRAM, draw calls &amp; repo size
    /// stay tiny while keeping ALL Colliders, spinning wheels, unique number plates and animated props intact!
    /// </summary>
    public static class KenyaSceneMeshBatcher
    {
        public const string PackAssetPath = "Assets/KenyaStreetSim/Meshes/Kenya_Combined_World_Batches";
        public const string TrafficPackAssetPath = "Assets/KenyaStreetSim/Meshes/Kenya_Combined_Traffic_Bodies";
        private const int MaxVertsPerShard = 380000; // ~26 MB in Unity ForceText YAML (strictly under GitHub 100 MB limit!)

        private sealed class ShardedMeshPackWriter
        {
            private readonly string basePath;
            private int shardIndex;
            private int shardVerts;
            private bool shardCreated;
            private string currentPath;
            public int ShardCount { get; private set; }

            public ShardedMeshPackWriter(string basePathWithoutExt)
            {
                basePath = basePathWithoutExt;
                DeleteOldShards(basePath);
            }

            public static void DeleteOldShards(string basePathWithoutExt)
            {
                string legacy = basePathWithoutExt + ".asset";
                if (AssetDatabase.LoadMainAssetAtPath(legacy) != null || File.Exists(legacy))
                    AssetDatabase.DeleteAsset(legacy);

                string dir = Path.GetDirectoryName(basePathWithoutExt);
                string prefix = Path.GetFileName(basePathWithoutExt) + "_";
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    foreach (var file in Directory.GetFiles(dir, prefix + "*.asset"))
                    {
                        string rel = file.Replace('\\', '/');
                        AssetDatabase.DeleteAsset(rel);
                    }
                }
            }

            public void Save(Mesh m)
            {
                if (m == null) return;
                int v = m.vertexCount;
                if (!shardCreated || (shardVerts > 0 && shardVerts + v > MaxVertsPerShard))
                {
                    currentPath = $"{basePath}_{shardIndex:00}.asset";
                    shardIndex++;
                    ShardCount++;
                    shardVerts = v;
                    shardCreated = true;
                    AssetDatabase.CreateAsset(m, currentPath);
                }
                else
                {
                    shardVerts += v;
                    AssetDatabase.AddObjectToAsset(m, currentPath);
                }
            }
        }

        public static string BatchNationalKenyaScene(Transform worldRoot, IEnumerable<Renderer> protectedRenderers = null)
        {
            if (worldRoot == null) return "Batch skipped: worldRoot null";

            string dir = Path.GetDirectoryName(PackAssetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            var worldWriter = new ShardedMeshPackWriter(PackAssetPath);
            var skipSet = CollectProtectedRenderers(worldRoot, protectedRenderers);
            int beforeMrs = worldRoot.GetComponentsInChildren<MeshRenderer>(true).Length;

            int totalMergedInputs = 0;
            int totalBatchesCreated = 0;
            int totalSkippedNonReadable = 0;

            void BatchUnder(Transform groupRoot, float cellSize, string prefix, bool keepPerDirectChild)
            {
                if (groupRoot == null) return;
                if (keepPerDirectChild)
                {
                    var children = new List<Transform>(groupRoot.childCount);
                    for (int i = 0; i < groupRoot.childCount; i++) children.Add(groupRoot.GetChild(i));
                    foreach (var ch in children)
                        BatchSubtree(ch, cellSize, $"{prefix}_{Sanitize(ch.name)}", skipSet, worldWriter.Save,
                            ref totalMergedInputs, ref totalBatchesCreated, ref totalSkippedNonReadable);
                }
                else
                {
                    BatchSubtree(groupRoot, cellSize, prefix, skipSet, worldWriter.Save,
                        ref totalMergedInputs, ref totalBatchesCreated, ref totalSkippedNonReadable);
                }
            }

            // 1. W-Beam guardrails & static world features (boda stages, markets, cliffs, signs)
            BatchUnder(worldRoot.Find("Kenya_Escarpment_WBeam_Guardrails"), 340f, "Guard", keepPerDirectChild: false);
            var featRoot = worldRoot.Find("Kenya_Authentic_World_Features");
            if (featRoot != null)
            {
                for (int i = 0; i < featRoot.childCount; i++)
                {
                    var ch = featRoot.GetChild(i);
                    if (ch.name.Contains("Wildlife") || ch.name.Contains("Airport")) continue;
                    BatchSubtree(ch, 340f, $"Feat_{Sanitize(ch.name)}", skipSet, worldWriter.Save,
                        ref totalMergedInputs, ref totalBatchesCreated, ref totalSkippedNonReadable);
                }
            }

            // 2. Per-town static meshes (keeps KenyaWorldPerformanceManager per-town streaming intact; SisterENA_* protected!)
            BatchUnder(worldRoot.Find("Kenya_41_Towns_And_Stages"), 260f, "Town", keepPerDirectChild: true);

            // 3. Modern cities, flyovers, hotels, schools
            BatchUnder(worldRoot.Find("Kenya_Modern_Cities_Flyovers_Hotels_Schools"), 280f, "City", keepPerDirectChild: true);

            // 4. Real rivers, landmarks & signage
            BatchUnder(worldRoot.Find("Kenya_Real_Rivers_Landmarks_And_Signage"), 360f, "Land", keepPerDirectChild: true);

            // 5. Gantries, roundabout monuments, Nairobi CBD, ETS2 Service Garages & Petrol Stations
            BatchUnder(worldRoot.Find("Kenya_Landmarks_And_KeNHA_Gantries"), 360f, "Gant", keepPerDirectChild: false);
            BatchUnder(worldRoot.Find("Nairobi_CBD_Core"), 240f, "Nrb", keepPerDirectChild: false);
            BatchUnder(worldRoot.Find("Kenya_ETS2_Service_Garages"), 200f, "Gar", keepPerDirectChild: true);

            var topChildren = new List<Transform>(worldRoot.childCount);
            for (int i = 0; i < worldRoot.childCount; i++) topChildren.Add(worldRoot.GetChild(i));
            foreach (var ch in topChildren)
            {
                if (ch.name.StartsWith("PetrolStation_", StringComparison.Ordinal))
                    BatchSubtree(ch, 160f, $"Fuel_{Sanitize(ch.name)}", skipSet, worldWriter.Save,
                        ref totalMergedInputs, ref totalBatchesCreated, ref totalSkippedNonReadable);
            }

            // 6. Deduplicated AI traffic bodies + shared twin SisterENA G7 meshes across highways AND all 47 terminals!
            var trafficWriter = new ShardedMeshPackWriter(TrafficPackAssetPath);
            int trafficMerged = 0, trafficInstances = 0, trafficUniqueMeshes = 0;
            int sisterDynamicShared = 0, sisterStaticShared = 0;
            var trafficRoot = worldRoot.Find("Kenya_Highway_LHT_Traffic");
            var townsRoot = worldRoot.Find("Kenya_41_Towns_And_Stages");
            BatchAllTrafficAndSisterCoaches(
                trafficRoot, townsRoot, skipSet, trafficWriter,
                ref trafficMerged, ref trafficInstances, ref trafficUniqueMeshes,
                ref sisterDynamicShared, ref sisterStaticShared);

            AssetDatabase.SaveAssets();
            int afterMrs = worldRoot.GetComponentsInChildren<MeshRenderer>(true).Length;
            return $"MeshBatcher: worldMRs {beforeMrs} -> {afterMrs} (world {totalMergedInputs} -> {totalBatchesCreated} chunks in {worldWriter.ShardCount} shards, vehicles {trafficMerged} -> {trafficInstances} inst / {trafficUniqueMeshes} unique meshes in {trafficWriter.ShardCount} shards, SisterENA dyn={sisterDynamicShared} static={sisterStaticShared}, nonReadableSkipped={totalSkippedNonReadable})";
        }

        private static HashSet<Renderer> CollectProtectedRenderers(Transform root, IEnumerable<Renderer> extra)
        {
            var set = new HashSet<Renderer>();
            if (extra != null)
                foreach (var r in extra) if (r != null) set.Add(r);

            void ProtectSubtree(Transform t)
            {
                if (t == null) return;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    if (r != null) set.Add(r);
            }

            foreach (var c in root.GetComponentsInChildren<StreetTrafficLight>(true)) ProtectSubtree(c.transform);
            foreach (var c in root.GetComponentsInChildren<EnaTerminalBusShuttle>(true)) ProtectSubtree(c.transform);
            foreach (var c in root.GetComponentsInChildren<KenyaFlyoverTraffic>(true)) ProtectSubtree(c.transform);
            foreach (var c in root.GetComponentsInChildren<KenyaPedestrianAI>(true)) ProtectSubtree(c.transform);
            foreach (var c in root.GetComponentsInChildren<EnaStationWasherAI>(true)) ProtectSubtree(c.transform);
            foreach (var c in root.GetComponentsInChildren<EnaStationManagerTag>(true)) ProtectSubtree(c.transform);
            foreach (var c in root.GetComponentsInChildren<KenyaServiceGarageZone>(true))
            {
                if (c.padRenderers != null)
                    foreach (var r in c.padRenderers) if (r != null) set.Add(r);
            }
            foreach (var c in root.GetComponentsInChildren<KenyaSchoolCrossingZone>(true))
            {
                ProtectSubtree(c.crossingGuard);
                if (c.schoolKids != null)
                    foreach (var k in c.schoolKids) ProtectSubtree(k);
            }
            foreach (var c in root.GetComponentsInChildren<BusStageZone>(true))
            {
                foreach (Transform ch in c.GetComponentsInChildren<Transform>(true))
                {
                    string n = ch.name;
                    if (n.StartsWith("SisterENA_", StringComparison.Ordinal) ||
                        n.Contains("Helper") || n.Contains("Loader") || n.Contains("Parcel") || n.Contains("Luggage") ||
                        n.Contains("Suitcase") || n.Contains("BayLine") || n.Contains("BayPad") || n.Contains("BayPost") ||
                        n.Contains("Beacon") || n.Contains("Gate") || n.Contains("Commuter") ||
                        n.Contains("RegionalParcelPile") || n.Contains("WashBucket") || n.Contains("BusWasher") ||
                        n.Contains("StationManager") || n.Contains("Talker") || n.Contains("Stroller"))
                    {
                        ProtectSubtree(ch);
                    }
                }
            }
            foreach (var c in root.GetComponentsInChildren<KenyaSplineTraffic>(true))
            {
                if (c.wheelVisuals != null)
                    foreach (var w in c.wheelVisuals) ProtectSubtree(w);
                if (c.policeLightbarL != null) set.Add(c.policeLightbarL);
                if (c.policeLightbarR != null) set.Add(c.policeLightbarR);
                foreach (Transform ch in c.GetComponentsInChildren<Transform>(true))
                    if (ch.name.Contains("PlateOverlay")) ProtectSubtree(ch);
            }
            foreach (var c in root.GetComponentsInChildren<Animator>(true)) ProtectSubtree(c.transform);
            foreach (var c in root.GetComponentsInChildren<TMPro.TMP_Text>(true)) ProtectSubtree(c.transform);
            foreach (var c in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (c == null) continue;
                string n = c.name;
                if (n.Contains("Water") || n.Contains("River") || n.Contains("Holo") || n.Contains("Lake") ||
                    n.Contains("Ocean") || n.Contains("LampGlow") || n == "Head" || n.Contains("Beacon") ||
                    n.Contains("Traffic") || n.Contains("Signal") || n.Contains("Tarmac_") ||
                    n.Contains("FullKenyaTerrain") || n.Contains("VegBatch") || n.Contains("UrbanBlock_") ||
                    n.Contains("CatEye"))
                {
                    set.Add(c);
                }
                else
                {
                    var m = c.sharedMaterial;
                    if (m != null && m.shader != null)
                    {
                        string sn = m.shader.name;
                        if (sn.Contains("Water") || sn.Contains("Terrain") || sn.Contains("TextMeshPro"))
                            set.Add(c);
                    }
                }
            }

            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                string tn = mb.GetType().Name;
                if (tn.Contains("Wildlife") || tn.Contains("Airplane") || tn.Contains("Jet") || tn.Contains("Rotor") ||
                    tn.Contains("MealStop") || tn.Contains("FuelStation") || tn.Contains("Police") || tn.Contains("Wind"))
                {
                    if (tn.Contains("MealStop"))
                    {
                        foreach (Transform ch in mb.GetComponentsInChildren<Transform>(true))
                            if (ch.name.Contains("Greeter") || ch.name.Contains("Beacon") || ch.name.Contains("Pad"))
                                ProtectSubtree(ch);
                    }
                    else if (tn.Contains("FuelStation"))
                    {
                        foreach (Transform ch in mb.GetComponentsInChildren<Transform>(true))
                            if (ch.name.Contains("Attendant") || ch.name.Contains("Beacon") || ch.name.Contains("Pad") || ch.name.Contains("Zone"))
                                ProtectSubtree(ch);
                    }
                    else if (!tn.Contains("Police"))
                    {
                        ProtectSubtree(mb.transform);
                    }
                }
            }
            return set;
        }

        private struct CellMatKey : IEquatable<CellMatKey>
        {
            public int cx, cz;
            public Material mat;
            public bool Equals(CellMatKey o) => cx == o.cx && cz == o.cz && ReferenceEquals(mat, o.mat);
            public override int GetHashCode() => (cx * 73856093) ^ (cz * 19349663) ^ (mat != null ? mat.GetHashCode() * 83492791 : 0);
        }

        private static void BatchSubtree(
            Transform subtree, float cellSize, string prefix, HashSet<Renderer> skipSet,
            Action<Mesh> saveMesh, ref int mergedInputs, ref int batchesCreated, ref int skippedNonReadable)
        {
            if (subtree == null) return;
            var mrs = subtree.GetComponentsInChildren<MeshRenderer>(false);
            if (mrs.Length < 4) return;

            var buckets = new Dictionary<CellMatKey, (Material mat, List<CombineInstance> cis, int vertSum, Vector3 posSum)>();
            var toStrip = new List<(MeshFilter mf, MeshRenderer mr)>();

            for (int i = 0; i < mrs.Length; i++)
            {
                var mr = mrs[i];
                if (mr == null || !mr.enabled || skipSet.Contains(mr)) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mesh = mf.sharedMesh;
                if (!mesh.isReadable) { skippedNonReadable++; continue; }
                var mats = mr.sharedMaterials;
                if (mats == null || mats.Length == 0 || mats.Length > 8) continue;
                if (mesh.subMeshCount != mats.Length) continue;
                Bounds b = mr.bounds;
                if (b.size.x > 140f || b.size.z > 140f || mesh.vertexCount > 30000) continue;

                bool allValid = true;
                for (int s = 0; s < mats.Length; s++) if (mats[s] == null) { allValid = false; break; }
                if (!allValid) continue;

                int cx = Mathf.FloorToInt(b.center.x / cellSize);
                int cz = Mathf.FloorToInt(b.center.z / cellSize);
                Matrix4x4 l2w = mr.transform.localToWorldMatrix;

                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    Material mat = mats[s];
                    var key = new CellMatKey { cx = cx, cz = cz, mat = mat };
                    if (!buckets.TryGetValue(key, out var bkt))
                        bkt = (mat, new List<CombineInstance>(32), 0, Vector3.zero);
                    bkt.cis.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = l2w });
                    bkt.vertSum += mesh.vertexCount;
                    bkt.posSum += b.center;
                    buckets[key] = bkt;
                }
                toStrip.Add((mf, mr));
            }

            var eligibleMats = new HashSet<CellMatKey>();
            foreach (var kv in buckets)
                if (kv.Value.cis.Count >= 2) eligibleMats.Add(kv.Key);
            if (eligibleMats.Count == 0) return;

            buckets.Clear();
            var finalStrip = new List<(MeshFilter mf, MeshRenderer mr)>(toStrip.Count);
            foreach (var (mf, mr) in toStrip)
            {
                var mesh = mf.sharedMesh;
                var mats = mr.sharedMaterials;
                Bounds b = mr.bounds;
                int cx = Mathf.FloorToInt(b.center.x / cellSize);
                int cz = Mathf.FloorToInt(b.center.z / cellSize);
                bool ok = true;
                for (int s = 0; s < mats.Length; s++)
                {
                    if (!eligibleMats.Contains(new CellMatKey { cx = cx, cz = cz, mat = mats[s] }))
                    { ok = false; break; }
                }
                if (!ok) continue;

                Matrix4x4 l2w = mr.transform.localToWorldMatrix;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    Material mat = mats[s];
                    var key = new CellMatKey { cx = cx, cz = cz, mat = mat };
                    if (!buckets.TryGetValue(key, out var bkt))
                        bkt = (mat, new List<CombineInstance>(32), 0, Vector3.zero);
                    bkt.cis.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = l2w });
                    bkt.vertSum += mesh.vertexCount;
                    bkt.posSum += b.center;
                    buckets[key] = bkt;
                }
                finalStrip.Add((mf, mr));
            }

            if (finalStrip.Count == 0) return;

            var batchHolder = new GameObject($"_Batched_{prefix}");
            batchHolder.transform.SetParent(null, true);
            batchHolder.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            batchHolder.transform.localScale = Vector3.one;
            batchHolder.transform.SetParent(subtree, true);
            Matrix4x4 holderW2L = batchHolder.transform.worldToLocalMatrix;

            var createdMeshes = new List<Mesh>(buckets.Count);
            int idx = 0;
            bool anyFailed = false;
            foreach (var kv in buckets)
            {
                var (mat, cis, vertSum, _) = kv.Value;
                if (cis.Count == 0) continue;
                var arr = cis.ToArray();
                for (int k = 0; k < arr.Length; k++)
                    arr[k].transform = holderW2L * arr[k].transform;

                var combined = new Mesh { name = $"B_{prefix}_{kv.Key.cx}_{kv.Key.cz}_{idx++}" };
                if (vertSum > 64000) combined.indexFormat = IndexFormat.UInt32;
                try
                {
                    combined.CombineMeshes(arr, mergeSubMeshes: true, useMatrices: true, hasLightmapData: false);
                }
                catch
                {
                    Object.DestroyImmediate(combined);
                    anyFailed = true;
                    break;
                }
                if (combined.vertexCount == 0) { Object.DestroyImmediate(combined); continue; }
                combined.RecalculateBounds();
                createdMeshes.Add(combined);

                var go = new GameObject(combined.name);
                go.transform.SetParent(batchHolder.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = combined;
                var nmr = go.AddComponent<MeshRenderer>();
                nmr.sharedMaterial = mat;
                nmr.shadowCastingMode = ShadowCastingMode.Off;
                nmr.receiveShadows = true;
            }

            if (anyFailed)
            {
                Object.DestroyImmediate(batchHolder);
                foreach (var cm in createdMeshes) Object.DestroyImmediate(cm);
                return;
            }
            foreach (var cm in createdMeshes) { saveMesh(cm); batchesCreated++; }

            var unpackedRoots = new HashSet<GameObject>();
            foreach (var (mf, mr) in finalStrip)
            {
                if (mr == null) continue;
                GameObject go = mr.gameObject;
                if (PrefabUtility.IsPartOfPrefabInstance(go))
                {
                    var pRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
                    if (pRoot != null && unpackedRoots.Add(pRoot))
                        PrefabUtility.UnpackPrefabInstance(pRoot, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                }
                if (mr != null) Object.DestroyImmediate(mr);
                if (mf != null) Object.DestroyImmediate(mf);
                mergedInputs++;
                if (go != null && go.transform.childCount == 0 && go.GetComponents<Component>().Length == 1)
                    Object.DestroyImmediate(go);
            }
        }

        private static bool IsUnderNamedAncestor(Transform t, Transform stopAt, string needle)
        {
            var cur = t;
            while (cur != null && cur != stopAt)
            {
                if (cur.name.Contains(needle, StringComparison.Ordinal)) return true;
                cur = cur.parent;
            }
            return false;
        }

        private static void BatchAllTrafficAndSisterCoaches(
            Transform trafficRoot, Transform townsRoot, HashSet<Renderer> skipSet,
            ShardedMeshPackWriter writer,
            ref int mergedInputs, ref int instanceCount, ref int uniqueMeshCount,
            ref int sisterDynCount, ref int sisterStaticCount)
        {
            var sharedCache = new Dictionary<string, (Mesh mesh, Material[] mats)>(StringComparer.Ordinal);
            var sigSb = new StringBuilder(512);
            var sigParts = new List<string>(32);
            int locMerged = mergedInputs, locInstances = instanceCount, locUnique = uniqueMeshCount;

            void CombineVehicle(
                Transform vehicleRoot, string fixedCacheKey, string meshLabel,
                bool includeWheels, bool honorSkipSet, bool isStaticCoach, out bool succeeded)
            {
                succeeded = false;
                if (vehicleRoot == null) return;
                var mrs = vehicleRoot.GetComponentsInChildren<MeshRenderer>(true);
                if (mrs.Length < 4) return;

                var strip = new List<(MeshFilter mf, MeshRenderer mr)>(mrs.Length);
                sigParts.Clear();
                Matrix4x4 rootW2L = vehicleRoot.worldToLocalMatrix;

                for (int m = 0; m < mrs.Length; m++)
                {
                    var mr = mrs[m];
                    if (mr == null || !mr.gameObject.activeSelf || !mr.enabled) continue;
                    if (honorSkipSet && skipSet.Contains(mr)) continue;
                    string n = mr.name;
                    if (n.Contains("PlateOverlay", StringComparison.Ordinal) ||
                        IsUnderNamedAncestor(mr.transform, vehicleRoot, "PlateOverlay"))
                        continue;
                    if (n.Contains("AiHead", StringComparison.Ordinal) ||
                        n.Contains("AiBrake", StringComparison.Ordinal) ||
                        n.Contains("Lightbar", StringComparison.Ordinal))
                        continue;
                    if (!includeWheels && (
                        n.Contains("Wheel", StringComparison.Ordinal) ||
                        n.Contains("Tyre", StringComparison.Ordinal) ||
                        n.Contains("Tire", StringComparison.Ordinal) ||
                        n.Contains("Rim", StringComparison.Ordinal) ||
                        IsUnderNamedAncestor(mr.transform, vehicleRoot, "VisPivot_Wheel_")))
                        continue;

                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    var mesh = mf.sharedMesh;
                    var mats = mr.sharedMaterials;
                    if (mats == null || mats.Length != mesh.subMeshCount) continue;
                    bool ok = true;
                    for (int s = 0; s < mats.Length; s++) if (mats[s] == null) { ok = false; break; }
                    if (!ok) continue;

                    strip.Add((mf, mr));
                    if (string.IsNullOrEmpty(fixedCacheKey))
                    {
                        Matrix4x4 rel = rootW2L * mr.transform.localToWorldMatrix;
                        Vector3 rs = rel.lossyScale;
                        sigSb.Clear();
                        sigSb.Append(mesh.name).Append(':').Append(mesh.vertexCount).Append(':').Append(mesh.subMeshCount);
                        sigSb.Append(':').Append(Mathf.RoundToInt(rs.x * 50f)).Append(',').Append(Mathf.RoundToInt(rs.y * 50f)).Append(',').Append(Mathf.RoundToInt(rs.z * 50f));
                        for (int s = 0; s < mats.Length; s++)
                            sigSb.Append('|').Append(mats[s].GetEntityId().GetHashCode());
                        sigParts.Add(sigSb.ToString());
                    }
                }

                if (strip.Count < 3) return;

                string cacheKey = fixedCacheKey;
                if (string.IsNullOrEmpty(cacheKey))
                {
                    sigParts.Sort(StringComparer.Ordinal);
                    cacheKey = string.Join(";", sigParts);
                }

                Mesh useMesh;
                Material[] useMats;
                if (sharedCache.TryGetValue(cacheKey, out var cached))
                {
                    useMesh = cached.mesh;
                    useMats = cached.mats;
                }
                else
                {
                    var byMat = new Dictionary<Material, List<CombineInstance>>();
                    int totalVerts = 0;
                    for (int i = 0; i < strip.Count; i++)
                    {
                        var (mf, mr) = strip[i];
                        var mesh = mf.sharedMesh;
                        var mats = mr.sharedMaterials;
                        Matrix4x4 rel = rootW2L * mr.transform.localToWorldMatrix;
                        for (int s = 0; s < mesh.subMeshCount; s++)
                        {
                            if (!byMat.TryGetValue(mats[s], out var list)) { list = new List<CombineInstance>(8); byMat[mats[s]] = list; }
                            list.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = rel });
                        }
                        totalVerts += mesh.vertexCount;
                    }
                    if (byMat.Count == 0) return;

                    var subMeshes = new List<CombineInstance>(byMat.Count);
                    var matList = new List<Material>(byMat.Count);
                    var tempMeshes = new List<Mesh>(byMat.Count);
                    bool failed = false;
                    foreach (var kv in byMat)
                    {
                        var sub = new Mesh();
                        if (totalVerts > 64000) sub.indexFormat = IndexFormat.UInt32;
                        try
                        {
                            sub.CombineMeshes(kv.Value.ToArray(), mergeSubMeshes: true, useMatrices: true, hasLightmapData: false);
                        }
                        catch
                        {
                            Object.DestroyImmediate(sub);
                            failed = true;
                            break;
                        }
                        tempMeshes.Add(sub);
                        subMeshes.Add(new CombineInstance { mesh = sub, subMeshIndex = 0, transform = Matrix4x4.identity });
                        matList.Add(kv.Key);
                    }
                    if (failed || subMeshes.Count == 0)
                    {
                        foreach (var tm in tempMeshes) Object.DestroyImmediate(tm);
                        return;
                    }

                    var finalMesh = new Mesh { name = meshLabel };
                    if (totalVerts > 64000) finalMesh.indexFormat = IndexFormat.UInt32;
                    try
                    {
                        finalMesh.CombineMeshes(subMeshes.ToArray(), mergeSubMeshes: false, useMatrices: false, hasLightmapData: false);
                    }
                    catch
                    {
                        Object.DestroyImmediate(finalMesh);
                        foreach (var tm in tempMeshes) Object.DestroyImmediate(tm);
                        return;
                    }
                    foreach (var tm in tempMeshes) Object.DestroyImmediate(tm);
                    finalMesh.RecalculateBounds();

                    writer.Save(finalMesh);
                    locUnique++;

                    useMesh = finalMesh;
                    useMats = matList.ToArray();
                    sharedCache[cacheKey] = (useMesh, useMats);
                }

                var bodyGo = new GameObject("CombinedBodyMesh");
                bodyGo.transform.SetParent(vehicleRoot, false);
                bodyGo.isStatic = isStaticCoach;
                bodyGo.AddComponent<MeshFilter>().sharedMesh = useMesh;
                var bmr = bodyGo.AddComponent<MeshRenderer>();
                bmr.sharedMaterials = useMats;
                bmr.shadowCastingMode = ShadowCastingMode.Off;
                bmr.receiveShadows = true;
                locInstances++;

                var unpackedRoots = new HashSet<GameObject>();
                foreach (var (mf, mr) in strip)
                {
                    if (mr != null && PrefabUtility.IsPartOfPrefabInstance(mr.gameObject))
                    {
                        var pr = PrefabUtility.GetOutermostPrefabInstanceRoot(mr.gameObject);
                        if (pr != null && unpackedRoots.Add(pr))
                            PrefabUtility.UnpackPrefabInstance(pr, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    }
                    if (mr != null) Object.DestroyImmediate(mr);
                    if (mf != null) Object.DestroyImmediate(mf);
                    locMerged++;
                }
                succeeded = true;
            }

            // A) Highway AI traffic (including 20 highway twin SisterENA coaches + all deduplicated AI models!)
            if (trafficRoot != null)
            {
                var cars = trafficRoot.GetComponentsInChildren<KenyaSplineTraffic>(true);
                int uniqueIdx = 0;
                for (int i = 0; i < cars.Length; i++)
                {
                    var ai = cars[i];
                    if (ai == null) continue;
                    bool isSister = ai.isEnaSisterCoach && ai.name.StartsWith("SisterENA_", StringComparison.Ordinal);
                    CombineVehicle(
                        ai.transform,
                        fixedCacheKey: isSister ? "SISTER_ENA_G7_DYN" : null,
                        meshLabel: isSister ? "TBody_SisterENA_Shared" : $"TBody_Shared_{uniqueIdx++:000}_{Sanitize(ai.name)}",
                        includeWheels: false,
                        honorSkipSet: true,
                        isStaticCoach: false,
                        out bool ok);
                    if (ok && isSister) sisterDynCount++;
                }
            }

            // B) All 47 terminal SisterENA twin G7 coaches (live shuttles share TBody_SisterENA_Shared; parked bays share TBody_SisterENA_Static_Shared!)
            if (townsRoot != null)
            {
                var stages = townsRoot.GetComponentsInChildren<BusStageZone>(true);
                for (int s = 0; s < stages.Length; s++)
                {
                    var st = stages[s];
                    if (st == null) continue;
                    for (int c = 0; c < st.transform.childCount; c++)
                    {
                        var ch = st.transform.GetChild(c);
                        if (!ch.name.StartsWith("SisterENA_", StringComparison.Ordinal)) continue;
                        bool isShuttle = ch.GetComponent<EnaTerminalBusShuttle>() != null;
                        CombineVehicle(
                            ch,
                            fixedCacheKey: isShuttle ? "SISTER_ENA_G7_DYN" : "SISTER_ENA_G7_STATIC",
                            meshLabel: isShuttle ? "TBody_SisterENA_Shared" : "TBody_SisterENA_Static_Shared",
                            includeWheels: !isShuttle,
                            honorSkipSet: false,
                            isStaticCoach: !isShuttle,
                            out bool ok);
                        if (ok)
                        {
                            if (isShuttle) sisterDynCount++;
                            else sisterStaticCount++;
                        }
                    }
                }
            }

            mergedInputs = locMerged;
            instanceCount = locInstances;
            uniqueMeshCount = locUnique;
        }

        private static string Sanitize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "X";
            if (s.Length > 18) s = s.Substring(0, 18);
            var arr = s.ToCharArray();
            for (int i = 0; i < arr.Length; i++)
                if (!char.IsLetterOrDigit(arr[i]) && arr[i] != '_') arr[i] = '_';
            return new string(arr);
        }
    }
}
