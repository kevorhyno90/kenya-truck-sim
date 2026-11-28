using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KenyaStreetSim.Editor
{
    /// <summary>
    /// One-click Editor Builder for the drivable 8x2 Marcopolo Paradiso 1800 DD coach.
    /// Automatically wires:
    ///   - Real 452k-tri, 42-texture Marcopolo Paradiso 1800 DD model with 8 rigged Alcoa wheels
    ///   - 8x2 WheelColliders (4 front twin-steer + 4 rear drive) tuned for 14.5t + 4-axle anti-roll
    ///   - High-visibility ETS2-grade 3D Driver Cockpit (panoramic windshield view over dashboard):
    ///       * Sculpted 32x12 leather MARCOPOLO steering wheel (+/-450 deg)
    ///       * Backlit ETS2 Dashboard (Kenya_ETS2_Bus_Dashboard.glb) with live sweeping Speed & RPM needles
    ///       * Live digital Trip Computer LCD + Center Infotainment/Controls monitor
    ///       * 7 glowing/blinking instrument cluster telltale icons
    ///       * 6 labeled illuminated 3D rocker switches, animated turn/retarder stalks, red air-brake lever & gear shifter
    ///       * Dual animated 3D windshield wipers + A-pillars + sun visor
    ///       * Live RenderTexture Left & Right rear-view wing mirrors
    ///   - Living 1,800m Kenyan Highway Test Corridor with oncoming & same-lane 3D traffic,
    ///     overhead pedestrian footbridges, bus stages, petrol stations, dukas, plazas, guardrails,
    ///     waiting passengers, trees & Rift Valley hills.
    ///   - Saves Prefab (Assets/KenyaStreetSim/Prefabs/Marcopolo_G8_1800_DD_Drivable.prefab)
    ///   - Builds playable Test Drive Scene (Assets/KenyaStreetSim/Scenes/MarcopoloG8_TestDrive.unity)
    /// </summary>
    public static class MarcopoloG8Builder
    {
        public const string GlbPath = "Assets/KenyaStreetSim/ImportedModels/OwnedFleet/Marcopolo_Real_1800_DD.glb";
        public const string FbxPath = "Assets/KenyaStreetSim/ImportedModels/OwnedFleet/Marcopolo_G8_1800_DD.fbx";
        public const string Ets2DashPath = "Assets/KenyaStreetSim/ImportedModels/KenyaMegaPack/Kenya_ETS2_Bus_Dashboard.glb";
        public const string PrefabPath = "Assets/KenyaStreetSim/Prefabs/Marcopolo_G8_1800_DD_Drivable.prefab";
        public const string TestScenePath = "Assets/KenyaStreetSim/Scenes/MarcopoloG8_TestDrive.unity";

        private const string ModelsRoot = "Assets/KenyaStreetSim/ImportedModels";

        [MenuItem("Kenya Street Sim/Build Drivable Marcopolo G8 1800 DD")]
        public static string BuildAll()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath)
                          ?? AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (modelAsset == null)
            {
                throw new System.Exception($"Marcopolo model not found at {GlbPath} or {FbxPath}. Run tools/blender_rig_real_marcopolo_dd.py first.");
            }

            string prefabDir = Path.GetDirectoryName(PrefabPath);
            if (!Directory.Exists(prefabDir)) Directory.CreateDirectory(prefabDir);

            // Build clean playable Test Drive Scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            scene.name = "MarcopoloG8_TestDrive";

            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            // 1. Living 1,800m Kenyan Highway Corridor (tarmac, red-soil shoulders, grass, lane markings, Rift hills)
            var worldRoot = BuildKenyanHighwayCorridor(urpLit);

            // 2. Build the drivable Marcopolo 1800 DD Bus GameObject with high-visibility ETS2 Cockpit
            var busRoot = BuildDrivableBusObject(modelAsset);
            // Kenya LHT: player starts in Left (-X) lane heading +Z so oncoming vehicles approach in Right (+X) lane!
            busRoot.transform.position = new Vector3(-4.2f, 0.05f, 0f);

            // Save standalone Prefab so user can drag it into any scene
            PrefabUtility.SaveAsPrefabAssetAndConnect(busRoot, PrefabPath, InteractionMode.AutomatedAction);

            // 3. Populate Real 3D Kenyan Roadside Features (footbridges, bus stages, petrol stations, dukas, plazas, people, trees, guardrails)
            PopulateHighwayWorldFeatures(worldRoot.transform, urpLit);

            // 4. Spawn Real 3D Oncoming & Same-Lane Moving Kenyan Traffic!
            SpawnHighwayTraffic(worldRoot.transform, busRoot.transform, urpLit);

            // 5. Configure Main Camera with MarcopoloTestDriveCamera (starts in high-visibility ETS2 Cockpit View!)
            var mainCam = Camera.main;
            if (mainCam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                camGo.AddComponent<UniversalAdditionalCameraData>();
            }
            mainCam.nearClipPlane = 0.06f;
            mainCam.farClipPlane = 1400f;
            mainCam.fieldOfView = 68f;

            var cockpitAnchor = busRoot.transform.Find("CockpitCameraAnchor");
            if (cockpitAnchor != null)
            {
                mainCam.transform.SetPositionAndRotation(cockpitAnchor.position, cockpitAnchor.rotation);
            }
            else
            {
                mainCam.transform.position = new Vector3(-4.2f, 4.8f, -15.5f);
                mainCam.transform.LookAt(busRoot.transform.position + Vector3.up * 2.1f);
            }

            var testCam = mainCam.gameObject.AddComponent<MarcopoloTestDriveCamera>();
            testCam.bus = busRoot.GetComponent<MarcopoloBusController>();
            testCam.cockpit = busRoot.GetComponent<MarcopoloEts2Cockpit>();
            testCam.chaseTarget = busRoot.transform;
            testCam.cockpitAnchor = cockpitAnchor;
            testCam.sideAnchor = busRoot.transform.Find("SideCameraAnchor");
            testCam.mode = 1; // Start directly inside the panoramic ETS2 Dashboard Cockpit!
            testCam.cockpitFov = 68f;

            EditorSceneManager.SaveScene(scene, TestScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[MarcopoloG8Builder] Built drivable prefab + living Kenyan highway scene at {TestScenePath}");
            return $"OK: {PrefabPath} + {TestScenePath}";
        }

        private static GameObject BuildKenyanHighwayCorridor(Shader urpLit)
        {
            var worldRoot = new GameObject("KenyaHighwayWorld");

            var roadMat = MakeMat(urpLit, "TestTarmacMat", new Color(0.15f, 0.16f, 0.18f), 0.24f, 0.02f);
            var redSoilMat = MakeMat(urpLit, "KenyaRedSoilShoulder", new Color(0.42f, 0.24f, 0.15f), 0.08f, 0f);
            var grassMat = MakeMat(urpLit, "SavannaGroundMat", new Color(0.24f, 0.35f, 0.16f), 0.06f, 0f);
            var hillMat = MakeMat(urpLit, "RiftValleyHillMat", new Color(0.20f, 0.30f, 0.19f), 0.05f, 0f);
            var yellowLineMat = MakeMat(urpLit, "RoadDashYellow", new Color(0.96f, 0.78f, 0.12f), 0.25f, 0f);
            var whiteLineMat = MakeMat(urpLit, "RoadEdgeWhite", new Color(0.92f, 0.94f, 0.96f), 0.25f, 0f);

            // 1,800m highway tarmac (width 18m: Left lane [-9..0], Right oncoming lane [0..+9])
            var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
            road.name = "TarmacHighway";
            road.transform.SetParent(worldRoot.transform, false);
            road.transform.position = new Vector3(0f, -0.5f, 700f);
            road.transform.localScale = new Vector3(18.5f, 1f, 1800f);
            road.GetComponent<Renderer>().sharedMaterial = roadMat;

            // Kenyan red-soil shoulders outside tarmac
            for (int side = -1; side <= 1; side += 2)
            {
                var sh = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sh.name = side < 0 ? "RedSoilShoulder_L" : "RedSoilShoulder_R";
                sh.transform.SetParent(worldRoot.transform, false);
                sh.transform.position = new Vector3(side * 12.2f, -0.52f, 700f);
                sh.transform.localScale = new Vector3(6.5f, 1f, 1800f);
                sh.GetComponent<Renderer>().sharedMaterial = redSoilMat;
            }

            // Wide savanna terrain
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "SavannaTerrain";
            ground.transform.SetParent(worldRoot.transform, false);
            ground.transform.position = new Vector3(0f, -0.56f, 700f);
            ground.transform.localScale = new Vector3(900f, 1f, 2200f);
            ground.GetComponent<Renderer>().sharedMaterial = grassMat;

            // White outer edge lines at +/- 8.6m
            for (int side = -1; side <= 1; side += 2)
            {
                MakeBox(side < 0 ? "RoadEdgeLine_L" : "RoadEdgeLine_R", worldRoot.transform,
                    new Vector3(side * 8.6f, 0.012f, 700f), new Vector3(0.24f, 0.02f, 1760f), whiteLineMat);
            }

            // Yellow center dividing line dashes
            for (int z = -160; z <= 1560; z += 14)
            {
                MakeBox($"CenterLine_{z}", worldRoot.transform,
                    new Vector3(0f, 0.012f, z), new Vector3(0.22f, 0.02f, 6f), yellowLineMat);
            }

            // Distant Rift Valley escarpment ridges grounded flush into the savanna (no floating undersides!)
            var hillsRoot = new GameObject("RiftValleyHills").transform;
            hillsRoot.SetParent(worldRoot.transform, false);
            var farHillMat = MakeMat(urpLit, "RiftValleyFarRidge", new Color(0.30f, 0.39f, 0.36f), 0.04f, 0f);
            BuildGroundedRidge(hillsRoot, "RiftEscarpment_West1", new Vector3(-230f, 0f, 440f),  260f, 520f, 38f, 1.3f, hillMat);
            BuildGroundedRidge(hillsRoot, "RiftEscarpment_East1", new Vector3( 245f, 0f, 520f),  280f, 560f, 44f, 2.7f, hillMat);
            BuildGroundedRidge(hillsRoot, "RiftEscarpment_West2", new Vector3(-260f, 0f, 1020f), 320f, 680f, 54f, 4.1f, farHillMat);
            BuildGroundedRidge(hillsRoot, "RiftEscarpment_East2", new Vector3( 265f, 0f, 1120f), 310f, 640f, 48f, 5.4f, farHillMat);
            BuildGroundedRidge(hillsRoot, "RiftHorizon_Ngong",    new Vector3(   0f, 0f, 1680f), 920f, 340f, 64f, 0.9f, farHillMat);

            return worldRoot;
        }

        private static void BuildGroundedRidge(
            Transform parent, string name, Vector3 center, float widthX, float lengthZ, float peakHeight, float seed, Material mat)
        {
            const int segX = 16;
            const int segZ = 16;
            var verts = new Vector3[(segX + 1) * (segZ + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segX * segZ * 6];

            int vi = 0;
            for (int iz = 0; iz <= segZ; iz++)
            {
                float vz = (float)iz / segZ; // 0..1
                float nz = vz * 2f - 1f;     // -1..1
                for (int ix = 0; ix <= segX; ix++)
                {
                    float vx = (float)ix / segX;
                    float nx = vx * 2f - 1f;
                    // Smooth cosine dome envelope guaranteed to be 0 at perimeter, buried -1.2m into ground skirt
                    float envX = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(nx * Mathf.PI * 0.5f)), 1.6f);
                    float envZ = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(nz * Mathf.PI * 0.5f)), 1.6f);
                    float undulate = 0.72f
                        + 0.22f * Mathf.Sin(nx * 3.1f + seed) * Mathf.Cos(nz * 2.4f + seed * 0.7f)
                        + 0.14f * Mathf.Cos(nz * 4.7f - seed * 1.3f);
                    float y = -1.2f + (peakHeight + 1.2f) * envX * envZ * Mathf.Clamp(undulate, 0.35f, 1.15f);
                    verts[vi] = new Vector3(nx * widthX * 0.5f, y, nz * lengthZ * 0.5f);
                    uvs[vi] = new Vector2(vx, vz);
                    vi++;
                }
            }

            int ti = 0;
            for (int iz = 0; iz < segZ; iz++)
            {
                for (int ix = 0; ix < segX; ix++)
                {
                    int a = iz * (segX + 1) + ix;
                    int b = a + 1;
                    int c = a + (segX + 1);
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            // Persist procedural ridge mesh to Assets so it survives scene reload & player builds
            const string genDir = "Assets/KenyaStreetSim/Generated";
            if (!AssetDatabase.IsValidFolder(genDir))
                AssetDatabase.CreateFolder("Assets/KenyaStreetSim", "Generated");
            string meshPath = $"{genDir}/{name}_Mesh.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null)
                AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void PopulateHighwayWorldFeatures(Transform parent, Shader urpLit)
        {
            var featuresRoot = new GameObject("KenyaRoadsideFeatures").transform;
            featuresRoot.SetParent(parent, false);

            var footbridge = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/KenyaMegaPack/Kenya_Pedestrian_Footbridge.glb");
            var busStage   = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/KenyaWorldKit/Kenya_BusStage_Terminal.glb");
            var petrol     = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/KenyaWorldKit/Kenya_PetrolStation_Modern.glb");
            var duka       = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/KenyaWorldKit/Kenya_Shop_Duka_2Story.glb");
            var plaza      = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/KenyaWorldKit/Kenya_Plaza_3Story.glb");
            var market     = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/KenyaWorldKit/Kenya_Market_Cluster.glb");
            var hotel      = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/KenyaMegaPack/Kenya_Highway_Hotel_Eatery.glb");
            var school     = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/KenyaMegaPack/Kenya_School_Compound.glb");
            var guardrail  = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/KenyaWorldKit/Kenya_Highway_Guardrail.glb");

            GameObject[] trees =
            {
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/KenyaRealTrees/Kenya_Tree_Acacia_Real.glb"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/KenyaRealTrees/Kenya_Tree_Jacaranda_Real.glb"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/KenyaRealTrees/Kenya_Tree_Palm_Real.glb"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/KenyaRealTrees/Kenya_Tree_Pine_Real.glb"),
            };
            GameObject[] people =
            {
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/People/Man_Casual.glb"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/People/Woman_Casual.glb"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/People/Man_Suit.glb"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/People/Woman_Formal.glb"),
            };

            // 1. Overhead Metallic Pedestrian Footbridges spanning cleanly across the highway!
            float[] bridgeZs = { 95f, 430f, 840f, 1240f };
            for (int i = 0; i < bridgeZs.Length; i++)
            {
                if (footbridge == null) break;
                var inst = PlaceGroundedProp(footbridge, featuresRoot, $"PedestrianFootbridge_{i}", new Vector3(0f, 0f, bridgeZs[i]), 0f, targetWidthX: 25f);
                // Ensure the deck clears the 4.2m double-decker coach comfortably!
                if (inst != null)
                {
                    Bounds b = MeasureBounds(inst);
                    if (b.size.y < 6.4f)
                    {
                        float boost = 6.6f / Mathf.Max(1f, b.size.y);
                        inst.transform.localScale = new Vector3(inst.transform.localScale.x, inst.transform.localScale.y * boost, inst.transform.localScale.z);
                        Bounds nb = MeasureBounds(inst);
                        inst.transform.position += new Vector3(0f, -nb.min.y, 0f);
                    }
                }
            }

            // 2. Kenyan Bus Stages + Waiting Passengers, Petrol Stations, Hotels, Dukas, Plazas, Markets & School!
            (GameObject prefab, float x, float z, float yaw, float targetMaxDim)[] landmarks =
            {
                (busStage, -18.5f,   46f,  90f, 14f),
                (petrol,    23.0f,  155f, -90f, 18f),
                (duka,     -21.0f,  190f,  90f, 13f),
                (plaza,     24.0f,  265f, -90f, 17f),
                (market,   -22.0f,  320f,  90f, 16f),
                (hotel,    -24.0f,  495f,  90f, 18f),
                (busStage,  18.5f,  560f, -90f, 14f),
                (school,    26.0f,  660f, -90f, 20f),
                (duka,     -21.0f,  740f,  90f, 13f),
                (petrol,   -23.0f,  910f,  90f, 18f),
                (plaza,     24.0f,  980f, -90f, 17f),
                (busStage, -18.5f, 1120f,  90f, 14f),
                (market,    22.0f, 1190f, -90f, 16f),
                (hotel,     24.0f, 1340f, -90f, 18f),
            };
            for (int i = 0; i < landmarks.Length; i++)
            {
                var lm = landmarks[i];
                if (lm.prefab == null) continue;
                PlaceGroundedProp(lm.prefab, featuresRoot, $"Landmark_{i}_{lm.prefab.name}", new Vector3(lm.x, 0f, lm.z), lm.yaw, targetMaxDim: lm.targetMaxDim);
            }

            // Waiting 3D Kenyan passengers at the first bus stage (clearly visible out the left windshield!)
            float[] stagePeopleZ = { 41f, 43.5f, 46.5f, 49f, 558f, 561f };
            for (int i = 0; i < stagePeopleZ.Length; i++)
            {
                var pPrefab = people[i % people.Length];
                if (pPrefab == null) continue;
                float px = stagePeopleZ[i] < 200f ? -12.6f : 12.6f;
                float pyaw = px < 0f ? 90f : -90f;
                PlaceGroundedProp(pPrefab, featuresRoot, $"StagePassenger_{i}", new Vector3(px, 0f, stagePeopleZ[i]), pyaw, targetHeightY: 1.72f);
            }

            // 3. Highway Guardrails lining the road edges (clear of stages & petrol entries)
            if (guardrail != null)
            {
                for (float gz = -40f; gz <= 1440f; gz += 24f)
                {
                    // Skip guardrail right across bus stage / petrol station entrances
                    if ((gz > 32f && gz < 62f) || (gz > 140f && gz < 172f) || (gz > 546f && gz < 576f)) continue;
                    PlaceGroundedProp(guardrail, featuresRoot, $"Guardrail_L_{gz:0}", new Vector3(-9.7f, 0f, gz), 0f, targetMaxDim: 12f);
                    PlaceGroundedProp(guardrail, featuresRoot, $"Guardrail_R_{gz:0}", new Vector3( 9.7f, 0f, gz), 180f, targetMaxDim: 12f);
                }
            }

            // 4. Highway Streetlights & Kenyan Distance Signboards along the corridor
            var poleMat = MakeMat(urpLit, "HighwayPoleMat", new Color(0.55f, 0.58f, 0.62f), 0.7f, 0.75f);
            var signGreenMat = MakeMat(urpLit, "KenyaSignGreen", new Color(0.05f, 0.36f, 0.16f), 0.35f, 0.05f);
            var lampEmitMat = MakeMat(urpLit, "HighwayLampGlow", Color.white, 0.8f, 0f, new Color(1f, 0.92f, 0.72f) * 2.5f);

            string[] signTexts = { "NAKURU 120 KM\nELDORET 280 KM", "BUS STAGE\nAHEAD 200m", "NAIVASHA 65 KM\nSPEED LIMIT 80", "KISUMU 310 KM\nKEEP LEFT" };
            float[] signZs = { 68f, 290f, 610f, 1020f };
            for (int s = 0; s < signZs.Length; s++)
            {
                var sign = new GameObject($"KenyaHighwaySign_{s}").transform;
                sign.SetParent(featuresRoot, false);
                sign.position = new Vector3(-11.4f, 0f, signZs[s]);
                MakeCyl("PostL", sign, new Vector3(-1.1f, 1.9f, 0f), new Vector3(0.11f, 1.9f, 0.11f), poleMat, Quaternion.identity);
                MakeCyl("PostR", sign, new Vector3( 1.1f, 1.9f, 0f), new Vector3(0.11f, 1.9f, 0.11f), poleMat, Quaternion.identity);
                MakeBox("Board", sign, new Vector3(0f, 3.35f, 0f), new Vector3(3.2f, 1.45f, 0.10f), signGreenMat);
                Create3dLabel("SignTxt", sign, signTexts[s], new Vector3(0f, 3.35f, -0.065f), new Vector2(3.0f, 1.3f), 2.4f, Color.white, Quaternion.identity);
            }

            for (float lz = 62f; lz <= 1460f; lz += 70f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var lp = new GameObject($"StreetLamp_{side}_{lz:0}").transform;
                    lp.SetParent(featuresRoot, false);
                    lp.position = new Vector3(side * 10.6f, 0f, lz);
                    MakeCyl("Pole", lp, new Vector3(0f, 4.2f, 0f), new Vector3(0.14f, 4.2f, 0.14f), poleMat, Quaternion.identity);
                    MakeBox("Arm", lp, new Vector3(-side * 1.1f, 8.2f, 0f), new Vector3(2.2f, 0.10f, 0.12f), poleMat);
                    MakeBox("Head", lp, new Vector3(-side * 2.0f, 8.12f, 0f), new Vector3(0.65f, 0.08f, 0.28f), lampEmitMat);
                }
            }

            // 5. Lush Kenyan Acacia, Jacaranda, Palm & Pine trees along both highway flanks (SOLID collidable trunks!)
            int treeIdx = 0;
            for (float tz = -30f; tz <= 1480f; tz += 34f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var tPrefab = trees[treeIdx % trees.Length];
                    treeIdx++;
                    if (tPrefab == null) continue;
                    float tx = side * (16.5f + (treeIdx % 4) * 5.2f);
                    float tHeight = 7.5f + (treeIdx % 3) * 2.1f;
                    var treeGo = PlaceGroundedProp(tPrefab, featuresRoot, $"KenyaTree_{treeIdx}", new Vector3(tx, 0f, tz + (side > 0 ? 11f : 0f)), (treeIdx * 47f) % 360f, targetHeightY: tHeight);
                    if (treeGo != null)
                    {
                        var trunkCol = treeGo.AddComponent<CapsuleCollider>();
                        trunkCol.center = new Vector3(0f, 2.3f, 0f);
                        trunkCol.radius = 0.46f;
                        trunkCol.height = 4.6f;
                    }
                }
            }
        }

        private static void SpawnHighwayTraffic(Transform worldParent, Transform playerBus, Shader urpLit)
        {
            var trafficGo = new GameObject("KenyaHighwayTraffic");
            trafficGo.transform.SetParent(worldParent, false);
            var mgr = trafficGo.AddComponent<MarcopoloHighwayTraffic>();
            mgr.playerBus = playerBus;

            var matHead = MakeMat(urpLit, "TrafficHeadlightGlow", Color.white, 0.9f, 0f, new Color(1f, 0.96f, 0.85f) * 4.5f);
            var matTail = MakeMat(urpLit, "TrafficTaillightGlow", Color.red, 0.8f, 0f, new Color(1f, 0.08f, 0.05f) * 3.5f);

            (string path, float length, string label)[] catalog =
            {
                ($"{ModelsRoot}/RealTraffic/Kenya_Matatu_14Seater_PSV.glb",    5.6f, "Matatu_PSV"),
                ($"{ModelsRoot}/KenyaMegaPack/MAN_Lions_Coach_KE.glb",        13.2f, "MAN_Express_Coach"),
                ($"{ModelsRoot}/RealTraffic/Kenya_Canter_Commercial_Truck.glb",6.4f, "Canter_Truck"),
                ($"{ModelsRoot}/RealTraffic/Kenya_Prado_Highland_SUV.glb",     4.9f, "Prado_SUV"),
                ($"{ModelsRoot}/RealTraffic/Kenya_Hilux_DoubleCab_Pickup.glb", 5.2f, "Hilux_Pickup"),
                ($"{ModelsRoot}/OwnedFleet/Savanna_Express_Coach_2026.glb",   13.2f, "Oncoming_Coach"),
                ($"{ModelsRoot}/RealTraffic/Kenya_Probox_Wagon.glb",           4.4f, "Probox_Wagon"),
                ($"{ModelsRoot}/RealTraffic/Kenya_Saloon_Taxi_Sedan.glb",      4.6f, "Saloon_Taxi"),
                ($"{ModelsRoot}/KenyaMegaPack/Kenya_Milk_Tanker_Truck.glb",    7.8f, "Milk_Tanker"),
            };

            var loaded = new List<(GameObject prefab, float len, string label)>();
            foreach (var item in catalog)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(item.path);
                if (p != null) loaded.Add((p, item.length, item.label));
            }
            if (loaded.Count == 0) return;

            // 1. ONCOMING LANE (Right +X lane = +4.2m, moving -Z toward the player with bright headlights!)
            // Iconic Matatu, MAN Coach, Canter Truck & Prado SUV approach right down the oncoming lane from Frame 1!
            float[] oncomingZs = { 46f, 108f, 175f, 248f, 325f, 405f, 490f, 580f, 675f, 775f, 880f, 990f };
            float[] oncomingSpeeds = { -17f, -19f, -15f, -20f, -18f, -19f, -17f, -16f, -15f, -18f, -20f, -17f };
            for (int i = 0; i < oncomingZs.Length; i++)
            {
                var spec = loaded[i % loaded.Count];
                var vRoot = SpawnTrafficVehicle(trafficGo.transform, spec.prefab, $"Oncoming_{i}_{spec.label}",
                    new Vector3(4.2f, 0f, oncomingZs[i]), yawDeg: 180f, targetLength: spec.len, matHead, matTail);
                if (vRoot != null)
                {
                    mgr.vehicles.Add(new MarcopoloHighwayTraffic.TrafficCar
                    {
                        root = vRoot.transform,
                        laneX = 4.2f,
                        speedMs = oncomingSpeeds[i],
                        minZ = -140f,
                        maxZ = 1520f
                    });
                }
            }

            // 2. SAME-DIRECTION LANE (Left -X lane = -4.2m, moving +Z cleanly ahead of player for overtaking!)
            float[] aheadZs = { 82f, 175f, 275f, 385f, 490f };
            float[] aheadSpeeds = { 16f, 17f, 15f, 18f, 16f };
            for (int i = 0; i < aheadZs.Length; i++)
            {
                var spec = loaded[(i + 3) % loaded.Count];
                var vRoot = SpawnTrafficVehicle(trafficGo.transform, spec.prefab, $"TrafficAhead_{i}_{spec.label}",
                    new Vector3(-4.2f, 0f, aheadZs[i]), yawDeg: 0f, targetLength: spec.len, matHead, matTail);
                if (vRoot != null)
                {
                    mgr.vehicles.Add(new MarcopoloHighwayTraffic.TrafficCar
                    {
                        root = vRoot.transform,
                        laneX = -4.2f,
                        speedMs = aheadSpeeds[i],
                        minZ = -140f,
                        maxZ = 1520f
                    });
                }
            }
        }

        private static GameObject SpawnTrafficVehicle(
            Transform parent, GameObject prefab, string name, Vector3 worldPos,
            float yawDeg, float targetLength, Material matHead, Material matTail)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            var pivot = new GameObject("ModelPivot").transform;
            pivot.SetParent(root.transform, false);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetParent(pivot, false);
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            // Align longest axis along +Z, scale to exact real length, ground tire bottoms at Y = 0!
            Bounds raw = MeasureBounds(pivot.gameObject);
            if (raw.size.x > raw.size.z * 1.15f)
            {
                pivot.localRotation = Quaternion.Euler(0f, 90f, 0f);
                raw = MeasureBounds(pivot.gameObject);
            }
            float curLen = Mathf.Max(0.5f, raw.size.z);
            float scale = targetLength / curLen;
            pivot.localScale = Vector3.one * scale;
            Bounds scaled = MeasureBounds(pivot.gameObject);
            Vector3 relCenter = root.transform.InverseTransformPoint(scaled.center);
            float relMinY = scaled.min.y - root.transform.position.y;
            pivot.localPosition = new Vector3(-relCenter.x, -relMinY, -relCenter.z);

            Bounds fin = MeasureBounds(pivot.gameObject);
            float hw = Mathf.Clamp(fin.size.x * 0.40f, 0.65f, 1.15f);
            float hl = Mathf.Max(1.8f, fin.size.z * 0.50f);
            float lightY = Mathf.Clamp(fin.size.y * 0.34f, 0.58f, 1.05f);

            // Bright visible headlights & taillights so oncoming vehicles pop clearly down the highway!
            MakeBox("HeadL", root.transform, new Vector3(-hw, lightY, hl + 0.02f), new Vector3(0.28f, 0.16f, 0.06f), matHead);
            MakeBox("HeadR", root.transform, new Vector3( hw, lightY, hl + 0.02f), new Vector3(0.28f, 0.16f, 0.06f), matHead);
            MakeBox("TailL", root.transform, new Vector3(-hw, lightY, -hl - 0.02f), new Vector3(0.26f, 0.16f, 0.06f), matTail);
            MakeBox("TailR", root.transform, new Vector3( hw, lightY, -hl - 0.02f), new Vector3(0.26f, 0.16f, 0.06f), matTail);

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, fin.size.y * 0.5f, 0f);
            col.size = new Vector3(Mathf.Clamp(fin.size.x * 0.90f, 1.6f, 2.5f), Mathf.Clamp(fin.size.y * 0.90f, 1.4f, 3.6f), fin.size.z * 0.94f);
            return root;
        }

        private static GameObject PlaceGroundedProp(
            GameObject prefab, Transform parent, string name, Vector3 pos, float yawDeg,
            float targetMaxDim = 0f, float targetHeightY = 0f, float targetWidthX = 0f)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.position = pos;
            holder.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetParent(holder.transform, false);
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            Bounds b = MeasureBounds(inst);
            float scale = 1f;
            if (targetHeightY > 0f && b.size.y > 0.05f) scale = targetHeightY / b.size.y;
            else if (targetWidthX > 0f && Mathf.Max(b.size.x, b.size.z) > 0.05f) scale = targetWidthX / Mathf.Max(b.size.x, b.size.z);
            else if (targetMaxDim > 0f)
            {
                float maxD = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maxD > 0.05f) scale = targetMaxDim / maxD;
            }
            inst.transform.localScale = Vector3.one * scale;
            Bounds sb = MeasureBounds(inst);
            Vector3 relC = holder.transform.InverseTransformPoint(sb.center);
            float relMinY = sb.min.y - holder.transform.position.y;
            inst.transform.localPosition = new Vector3(-relC.x, -relMinY, -relC.z);
            return holder;
        }

        public static GameObject BuildDrivableBusObject(GameObject modelAsset)
        {
            var root = new GameObject("Marcopolo_G8_1800_DD_Drivable");

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 14500f;
            rb.linearDamping = 0.04f;
            rb.angularDamping = 0.35f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            var ctrl = root.AddComponent<MarcopoloBusController>();
            ctrl.busRigidbody = rb;
            ctrl.motorTorque = 24000f;
            ctrl.brakeTorque = 42000f;
            ctrl.maxSteerAngle = 32f;
            ctrl.highSpeedSteerAngle = 11f;
            ctrl.maxSpeedKmh = 120f;
            ctrl.antiRollStiffness = 28000f;
            ctrl.centerOfMassOffset = new Vector3(0f, -0.35f, 0.10f);

            // Body visual container
            var modelInst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            modelInst.name = "Marcopolo_G8_Model";
            modelInst.transform.SetParent(root.transform, false);
            if (PrefabUtility.IsPartOfPrefabInstance(modelInst))
                PrefabUtility.UnpackPrefabInstance(modelInst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            // Ensure front of bus faces +Z and wheel bottoms touch Y = 0
            Bounds rawBounds = MeasureBounds(modelInst);
            if (rawBounds.size.x > rawBounds.size.z * 1.15f)
            {
                modelInst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                rawBounds = MeasureBounds(modelInst);
            }
            modelInst.transform.localPosition = new Vector3(
                -rawBounds.center.x,
                -rawBounds.min.y,
                -rawBounds.center.z
            );

            Bounds aligned = MeasureBounds(modelInst);
            var bodyCol = root.AddComponent<BoxCollider>();
            bodyCol.center = new Vector3(0f, aligned.size.y * 0.56f, 0f);
            bodyCol.size = new Vector3(
                Mathf.Clamp(aligned.size.x * 0.94f, 2.2f, 2.6f),
                Mathf.Clamp(aligned.size.y * 0.74f, 2.6f, 3.3f),
                Mathf.Clamp(aligned.size.z * 0.96f, 12.5f, 14.2f)
            );

            // Auto-wire Wheels, Steering Wheel, Door, Luggage Hatches, Wipers & Emissive Materials
            var wcParent = new GameObject("WheelColliders").transform;
            wcParent.SetParent(root.transform, false);
            var visParent = new GameObject("WheelVisualPivots").transform;
            visParent.SetParent(root.transform, false);

            var luggageHinges = new List<Transform>();
            var wiperPivots = new List<Transform>();
            var wheelMap = new Dictionary<string, Transform>();

            foreach (var t in modelInst.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.StartsWith("Wheel_") && !n.EndsWith("_Steer_Pivot") && !n.EndsWith("_Rim"))
                {
                    if (!wheelMap.ContainsKey(n)) wheelMap[n] = t;
                }
                else if (n == "Steering_Wheel")
                {
                    ctrl.steeringWheel = t;
                }
                else if (n == "Coach_PassengerDoor_Pivot" || n == "Door_Hinge_Pivot")
                {
                    ctrl.frontDoorHinge = t;
                }
                else if (n.StartsWith("Luggage_Hinge_"))
                {
                    luggageHinges.Add(t);
                }
                else if (n.StartsWith("Wiper_") && n.EndsWith("_Pivot"))
                {
                    wiperPivots.Add(t);
                }

                var rend = t.GetComponent<Renderer>();
                if (rend != null)
                {
                    foreach (var mat in rend.sharedMaterials)
                    {
                        if (mat == null) continue;
                        string mn = mat.name;
                        if (mn.StartsWith("Headlight_Bulb") && ctrl.headlightMat == null) ctrl.headlightMat = mat;
                        else if (mn.StartsWith("Taillight_Bulb") && ctrl.taillightMat == null) ctrl.taillightMat = mat;
                        else if (mn.StartsWith("Cabin_LED_Strip") && ctrl.cabinLightMat == null) ctrl.cabinLightMat = mat;
                        else if (mn.StartsWith("Indicator_Left_Bulb") && ctrl.indicatorLeftMat == null) ctrl.indicatorLeftMat = mat;
                        else if (mn.StartsWith("Indicator_Right_Bulb") && ctrl.indicatorRightMat == null) ctrl.indicatorRightMat = mat;
                    }
                }
            }

            ctrl.luggageBayHinges = luggageHinges.ToArray();
            ctrl.wiperPivots = wiperPivots.ToArray();

            // Create and bind all 8 WheelColliders (4 front steer + 4 rear drive)
            BindWheel(root.transform, wcParent, visParent, wheelMap, "Wheel_FL1", out ctrl.wc_FL1, out ctrl.vis_FL1);
            BindWheel(root.transform, wcParent, visParent, wheelMap, "Wheel_FR1", out ctrl.wc_FR1, out ctrl.vis_FR1);
            BindWheel(root.transform, wcParent, visParent, wheelMap, "Wheel_FL2", out ctrl.wc_FL2, out ctrl.vis_FL2);
            BindWheel(root.transform, wcParent, visParent, wheelMap, "Wheel_FR2", out ctrl.wc_FR2, out ctrl.vis_FR2);
            BindWheel(root.transform, wcParent, visParent, wheelMap, "Wheel_RL1", out ctrl.wc_RL1, out ctrl.vis_RL1);
            BindWheel(root.transform, wcParent, visParent, wheelMap, "Wheel_RR1", out ctrl.wc_RR1, out ctrl.vis_RR1);
            BindWheel(root.transform, wcParent, visParent, wheelMap, "Wheel_RL2", out ctrl.wc_RL2, out ctrl.vis_RL2);
            BindWheel(root.transform, wcParent, visParent, wheelMap, "Wheel_RR2", out ctrl.wc_RR2, out ctrl.vis_RR2);

            // Real SpotLight Headlight Beams
            var beamL = CreateHeadlightSpot(root.transform, "HeadlightBeam_L", new Vector3(-0.90f, 0.90f, aligned.max.z + 0.08f));
            var beamR = CreateHeadlightSpot(root.transform, "HeadlightBeam_R", new Vector3( 0.90f, 0.90f, aligned.max.z + 0.08f));
            ctrl.headlightBeams = new[] { beamL, beamR };

            // Build high-visibility panoramic ETS2 3D Dashboard, Steering Wheel, Illuminated Controls, Wipers & Live Side Mirrors!
            BuildEts2CockpitRig(root, ctrl, aligned);

            // Attach 5-layer Real Field-Recorded Volvo Turbo Coach Audio Driver (Start, Idle, Load, High, Turbo, Retarder, Air-Brake!)
            var volvoAudio = root.AddComponent<VolvoBusAudioDriver>();
            volvoAudio.bus = ctrl;

            var sideCam = new GameObject("SideCameraAnchor").transform;
            sideCam.SetParent(root.transform, false);
            sideCam.localPosition = new Vector3(-11.5f, 2.8f, 5.5f);

            return root;
        }

        private static void BuildEts2CockpitRig(GameObject root, MarcopoloBusController ctrl, Bounds aligned)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material matLeather    = MakeMat(urpLit, "Ets2_Leather",    new Color(0.10f, 0.11f, 0.13f), 0.32f, 0.08f);
            Material matSoftDash   = MakeMat(urpLit, "Ets2_SoftDash",   new Color(0.14f, 0.155f, 0.18f), 0.25f, 0.08f);
            Material matChrome     = MakeMat(urpLit, "Ets2_Chrome",     new Color(0.76f, 0.80f, 0.86f), 0.88f, 0.85f);
            Material matBlack      = MakeMat(urpLit, "Ets2_PianoBlack", new Color(0.05f, 0.055f, 0.065f), 0.65f, 0.15f);
            Material matLedBase    = MakeMat(urpLit, "Ets2_Telltale",   new Color(0.15f, 0.18f, 0.20f), 0.55f, 0.0f, Color.white * 0.2f);
            Material matWiperRub   = MakeMat(urpLit, "Ets2_WiperRub",   new Color(0.06f, 0.065f, 0.075f), 0.18f, 0.05f);

            // Position cockpit rig cleanly at front windshield line (only visible in Cockpit View!)
            float cabY = 2.22f;
            float cabZ = aligned.max.z + 0.34f;
            float driverX = 0.26f; // RHD Kenyan coach position: center console & 6 switches cleanly to driver's left!

            var cockpitRig = new GameObject("MarcopoloEts2CockpitRig").transform;
            cockpitRig.SetParent(root.transform, false);
            cockpitRig.localPosition = new Vector3(0f, cabY, cabZ);

            var cockpitComp = root.AddComponent<MarcopoloEts2Cockpit>();
            cockpitComp.bus = ctrl;
            cockpitComp.cockpitRigRoot = cockpitRig.gameObject;

            // 1. Mount real sculpted ETS2 Bus Dashboard GLB LOWER relative to driver eye so the entire upper 55% of
            //    the screen is a wide-open panoramic highway windshield showing oncoming vehicles & roadside features!
            var dashAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Ets2DashPath);
            float dashScale = 1.00f;
            Vector3 dashOrigin = new Vector3(driverX, -0.25f, 0.42f);
            Transform dashClusterScreen = null;
            Transform dashNavScreen = null;
            if (dashAsset != null)
            {
                var dashInst = (GameObject)PrefabUtility.InstantiatePrefab(dashAsset);
                dashInst.name = "ETS2_Bus_Dashboard_Model";
                dashInst.transform.SetParent(cockpitRig, false);
                dashInst.transform.localPosition = dashOrigin;
                dashInst.transform.localRotation = Quaternion.identity;
                dashInst.transform.localScale = Vector3.one * dashScale;
                if (PrefabUtility.IsPartOfPrefabInstance(dashInst))
                    PrefabUtility.UnpackPrefabInstance(dashInst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

                foreach (var c in dashInst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

                var rockers = new Transform[6];
                var leds = new Renderer[6];
                Transform airBrakeKnob = null;
                foreach (var t in dashInst.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name;
                    if (n == "SpeedNeedlePivot") cockpitComp.speedNeedlePivot = t;
                    else if (n == "RpmNeedlePivot") cockpitComp.rpmNeedlePivot = t;
                    else if (n == "DashClusterScreen") dashClusterScreen = t;
                    else if (n == "DashNavScreen") dashNavScreen = t;
                    else if (n == "CenterConsoleWing")
                    {
                        t.localScale = new Vector3(1.0f, 0.65f, 0.80f);
                        t.localPosition += new Vector3(0f, -0.055f, 0.14f);
                    }
                    else if (n == "ClusterGlareHood")
                    {
                        // Slim the glare hood slightly so it frames the dials cleanly without blocking highway sightline
                        t.localScale = new Vector3(1.0f, 0.65f, 0.85f);
                        t.localPosition += new Vector3(0f, -0.025f, 0f);
                    }
                    else if (n == "StalkIndicatorL") cockpitComp.indicatorStalkPivot = t;
                    else if (n == "StalkRetarderR") cockpitComp.retarderStalkPivot = t;
                    else if (n == "AirBrakeLever") cockpitComp.airBrakeLeverPivot = t;
                    else if (n == "AirBrakeKnobRed") airBrakeKnob = t;
                    else if (n.StartsWith("RockerSw_") && int.TryParse(n.Substring(9), out int si) && si >= 0 && si < 6)
                        rockers[si] = t;
                    else if (n.StartsWith("RockerLED_") && int.TryParse(n.Substring(10), out int li) && li >= 0 && li < 6)
                        leds[li] = t.GetComponent<Renderer>();
                }
                if (cockpitComp.airBrakeLeverPivot != null && airBrakeKnob != null)
                    airBrakeKnob.SetParent(cockpitComp.airBrakeLeverPivot, true);

                cockpitComp.rockerSwitches = rockers;
                cockpitComp.rockerLeds = leds;

                string[] swLabels = { "LIGHT\n[H]", "HAZ\n[Z]", "WIPER\n[K]", "CABIN\n[I]", "P-BRK\n[P]", "RET\n[N]" };
                for (int i = 0; i < 6; i++)
                {
                    if (rockers[i] == null) continue;
                    Vector3 swPos = cockpitRig.InverseTransformPoint(rockers[i].position);
                    Create3dLabel($"SwLabel_{i}", cockpitRig, swLabels[i],
                        new Vector3(swPos.x, swPos.y - 0.042f, swPos.z - 0.036f),
                        new Vector2(0.056f, 0.036f), 0.10f, new Color(0.90f, 0.96f, 1f), Quaternion.Euler(14f, 18f, 0f));
                }
                if (cockpitComp.airBrakeLeverPivot != null)
                {
                    Vector3 abPos = cockpitRig.InverseTransformPoint(cockpitComp.airBrakeLeverPivot.position);
                    Create3dLabel("AirBrakeLabel", cockpitRig, "AIR BRAKE\n[P]",
                        new Vector3(abPos.x, abPos.y - 0.105f, abPos.z - 0.090f),
                        new Vector2(0.16f, 0.048f), 0.12f, new Color(1f, 0.50f, 0.44f), Quaternion.Euler(14f, -14f, 0f));
                }
            }

            // Full-width wrap-around cab deck placed cleanly BEHIND the gauges & BELOW the rocker switches (zero road/gauge blockage!)
            MakeBox("DashDeckWide",     cockpitRig, new Vector3(0f, -0.34f, 0.96f),  new Vector3(2.42f, 0.10f, 0.34f), matSoftDash);
            MakeBox("DashLowerWide",    cockpitRig, new Vector3(0f, -0.62f, 0.66f),  new Vector3(2.40f, 0.42f, 0.56f), matLeather);
            MakeBox("DashChromeAccent", cockpitRig, new Vector3(0f, -0.415f, 0.38f), new Vector3(2.26f, 0.014f, 0.022f), matChrome);

            // 2. Live Digital Trip Computer LCD mounted FLUSH on DashClusterScreen between Speedo & RPM dials!
            Transform clusterHost = dashClusterScreen != null ? dashClusterScreen : cockpitRig;
            Vector3 lcdLocalPos = dashClusterScreen != null
                ? new Vector3(0f, -0.052f, -0.012f)
                : new Vector3(driverX, -0.26f, 0.62f);
            cockpitComp.tripComputerText = Create3dLabel(
                "TripComputerLCD", clusterHost, "000 km/h  N\nAIR 8.4 BAR | FUEL 88%\nRET 0 | CC OFF",
                lcdLocalPos, new Vector2(0.165f, 0.088f), 0.105f, new Color(0.80f, 0.98f, 1f), Quaternion.identity);

            // 3. Live Center Infotainment / All-Controls Monitor Text mounted FLUSH on DashNavScreen!
            Transform navHost = dashNavScreen != null ? dashNavScreen : cockpitRig;
            Vector3 navLocalPos = dashNavScreen != null
                ? new Vector3(0f, 0.0f, -0.010f)
                : new Vector3(driverX - 0.49f, -0.20f, 0.49f);
            Quaternion navLocalRot = dashNavScreen != null ? Quaternion.identity : Quaternion.Euler(0f, 18f, 0f);
            cockpitComp.navScreenText = Create3dLabel(
                "NavControlsScreenText", navHost, "MARCOPOLO 1800 DD\nREADY",
                navLocalPos, new Vector2(0.28f, 0.19f), 0.155f, Color.white, navLocalRot);

            // 4. Seven Glowing/Blinking ETS2 Instrument Cluster Telltale Icons mounted FLUSH along the top brow of DashClusterScreen!
            float ttY = dashClusterScreen != null ? 0.094f : -0.14f;
            float ttZ = dashClusterScreen != null ? -0.012f : 0.62f;
            float ttX0 = dashClusterScreen != null ? 0f : driverX;
            cockpitComp.telltaleLeft       = MakeTelltale(clusterHost, "TT_Left",   "<",   new Vector3(ttX0 - 0.195f, ttY, ttZ), matLedBase);
            cockpitComp.telltaleHeadlights = MakeTelltale(clusterHost, "TT_Light",  "LGT", new Vector3(ttX0 - 0.130f, ttY, ttZ), matLedBase);
            cockpitComp.telltaleBrake      = MakeTelltale(clusterHost, "TT_Brake",  "(P)", new Vector3(ttX0 - 0.065f, ttY, ttZ), matLedBase);
            cockpitComp.telltaleHazard     = MakeTelltale(clusterHost, "TT_Hazard", "HAZ", new Vector3(ttX0 + 0.000f, ttY, ttZ), matLedBase);
            cockpitComp.telltaleWipers     = MakeTelltale(clusterHost, "TT_Wiper",  "WIP", new Vector3(ttX0 + 0.065f, ttY, ttZ), matLedBase);
            cockpitComp.telltaleCruise     = MakeTelltale(clusterHost, "TT_Cruise", "CC",  new Vector3(ttX0 + 0.130f, ttY, ttZ), matLedBase);
            cockpitComp.telltaleRight      = MakeTelltale(clusterHost, "TT_Right",  ">",   new Vector3(ttX0 + 0.195f, ttY, ttZ), matLedBase);

            // 5. Real Sculpted 32x12 Smooth Leather MARCOPOLO Steering Wheel (100% framed above bottom control bar!)
            cockpitComp.cockpitSteeringWheel = KenyaVehicleFeaturesBuilder.BuildSmoothSteeringWheel(
                cockpitRig,
                new Vector3(driverX, -0.315f, 0.34f),
                tiltPitchDeg: 64f,
                scaleFactor: 0.84f,
                brandLabel: "MARCOPOLO",
                matLeather: matLeather,
                matChrome: matChrome,
                matDarkHub: matBlack);
            var badge = cockpitComp.cockpitSteeringWheel.Find("WheelBrandBadge");
            if (badge != null && badge.TryGetComponent<TextMeshPro>(out var badgeTmp))
            {
                badge.localPosition = new Vector3(0f, 0.048f, 0f);
                badgeTmp.textWrappingMode = TextWrappingModes.NoWrap;
                badgeTmp.fontSize = 0.082f;
                badgeTmp.color = Color.white;
                badgeTmp.rectTransform.sizeDelta = new Vector2(0.16f, 0.032f);
            }

            // 6. Animated Gear Selector Lever on driver's left lower console
            var shifter = new GameObject("GearShiftLever").transform;
            shifter.SetParent(cockpitRig, false);
            shifter.localPosition = new Vector3(driverX - 0.25f, -0.51f, 0.34f);
            shifter.localRotation = Quaternion.Euler(10f, 0f, -5f);
            MakeCyl("ShiftBoot", shifter, new Vector3(0f, 0.03f, 0f), new Vector3(0.075f, 0.045f, 0.075f), matLeather, Quaternion.identity);
            MakeCyl("ShiftRod",  shifter, new Vector3(0f, 0.11f, 0f), new Vector3(0.014f, 0.10f, 0.014f), matChrome, Quaternion.identity);
            var knob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            knob.name = "ShiftKnob";
            knob.transform.SetParent(shifter, false);
            knob.transform.localPosition = new Vector3(0f, 0.20f, 0f);
            knob.transform.localScale = new Vector3(0.045f, 0.052f, 0.045f);
            Object.DestroyImmediate(knob.GetComponent<Collider>());
            knob.GetComponent<Renderer>().sharedMaterial = matLeather;
            cockpitComp.gearShiftLeverPivot = shifter;

            // 7. Wide Panoramic Cab A-Pillars, Overhead Roof Header & Sun Visor (framed wide outside windshield!)
            var pilL = MakeBox("CabAPillarL", cockpitRig, new Vector3(-1.26f, 0.36f, 0.72f), new Vector3(0.085f, 1.48f, 0.11f), matLeather);
            pilL.transform.localRotation = Quaternion.Euler(-14f, 0f, -3f);
            var pilR = MakeBox("CabAPillarR", cockpitRig, new Vector3( 1.26f, 0.36f, 0.72f), new Vector3(0.085f, 1.48f, 0.11f), matLeather);
            pilR.transform.localRotation = Quaternion.Euler(-14f, 0f,  3f);
            MakeBox("CabRoofHeader",  cockpitRig, new Vector3(0f, 1.04f, 0.42f), new Vector3(2.68f, 0.14f, 0.56f), matSoftDash);
            MakeBox("DriverSunVisor", cockpitRig, new Vector3(driverX, 0.94f, 0.26f), new Vector3(0.58f, 0.09f, 0.024f), matLeather);

            // 8. Dual Animated 3D Windshield Wipers parked sleek & flat along the lower cowl!
            var wiperRoot = new GameObject("CockpitWindshieldWipers").transform;
            wiperRoot.SetParent(cockpitRig, false);
            wiperRoot.localPosition = new Vector3(0.02f, -0.18f, 0.92f);
            wiperRoot.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            cockpitComp.wiperPivotL = BuildWiperArm(wiperRoot, "WiperPivotL", new Vector3(-0.46f, 0f, 0f), 0.56f, matWiperRub, matBlack);
            cockpitComp.wiperPivotR = BuildWiperArm(wiperRoot, "WiperPivotR", new Vector3( 0.46f, 0f, 0f), 0.56f, matWiperRub, matBlack);

            // 9. BOTH WORKING LIVE ETS2 LEFT & RIGHT REAR-VIEW SIDE MIRRORS (symmetrically 100% framed inside 16:9 view!)
            var mirL = BuildMirrorHousing(cockpitRig, "Ets2MirrorL",
                new Vector3(driverX - 0.88f, 0.28f, 0.56f),
                new Vector3(-1.26f, 0.28f, 0.64f),
                new Vector3(0f, -24f, 0f), new Vector2(0.21f, 0.42f), matBlack, matChrome);
            var mirR = BuildMirrorHousing(cockpitRig, "Ets2MirrorR",
                new Vector3(driverX + 0.86f, 0.28f, 0.52f),
                new Vector3( 1.24f, 0.28f, 0.62f),
                new Vector3(0f,  26f, 0f), new Vector2(0.21f, 0.42f), matBlack, matChrome);

            var camL = new GameObject("MirrorCamAnchorL").transform;
            camL.SetParent(root.transform, false);
            camL.localPosition = new Vector3(-1.56f, cabY + 0.22f, aligned.max.z - 0.35f);
            camL.localRotation = Quaternion.Euler(4f, 169f, 0f);

            var camR = new GameObject("MirrorCamAnchorR").transform;
            camR.SetParent(root.transform, false);
            camR.localPosition = new Vector3( 1.56f, cabY + 0.22f, aligned.max.z - 0.35f);
            camR.localRotation = Quaternion.Euler(4f, 191f, 0f);

            cockpitComp.leftMirrorSurfaces = new[] { mirL };
            cockpitComp.rightMirrorSurfaces = new[] { mirR };
            cockpitComp.leftMirrorCameraAnchor = camL;
            cockpitComp.rightMirrorCameraAnchor = camR;

            // 10. High-Visibility Driver Eye Cockpit Anchor:
            //     Looks cleanly OVER the dashboard (tarmac visible ~8m ahead + all oncoming vehicles & road features!)
            //     while keeping 100% of steering wheel, dials, controls, switches & mirrors in view!
            var cockpitCam = new GameObject("CockpitCameraAnchor").transform;
            cockpitCam.SetParent(root.transform, false);
            cockpitCam.localPosition = new Vector3(driverX, cabY + 0.24f, cabZ - 0.34f);
            cockpitCam.localRotation = Quaternion.Euler(14.5f, 0f, 0f);
        }

        private static Renderer MakeTelltale(Transform parent, string name, string symbol, Vector3 localPos, Material baseMat)
        {
            var quad = MakeBox(name, parent, localPos, new Vector3(0.046f, 0.024f, 0.006f), baseMat);
            Create3dLabel(name + "_Txt", quad.transform, symbol,
                new Vector3(0f, 0f, -0.008f), new Vector2(0.048f, 0.026f), 0.115f, Color.white, Quaternion.identity);
            return quad.GetComponent<Renderer>();
        }

        private static Transform BuildWiperArm(Transform parent, string name, Vector3 localPos, float bladeLen, Material matRub, Material matBlk)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPos;
            pivot.localRotation = Quaternion.Euler(0f, 0f, -82f);
            MakeBox("Arm", pivot, new Vector3(0f, bladeLen * 0.42f, 0f), new Vector3(0.014f, bladeLen * 0.84f, 0.012f), matBlk);
            MakeBox("Blade", pivot, new Vector3(0.01f, bladeLen * 0.68f, 0.008f), new Vector3(0.020f, bladeLen * 0.56f, 0.014f), matRub);
            return pivot;
        }

        private static Renderer BuildMirrorHousing(
            Transform parent, string name, Vector3 headPos, Vector3 armAnchor, Vector3 headEuler,
            Vector2 glassSize, Material matBlack, Material matChrome)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = headPos;
            holder.localRotation = Quaternion.Euler(headEuler);

            MakeBox("HousingBack", holder, new Vector3(0f, 0f, 0.024f), new Vector3(glassSize.x + 0.04f, glassSize.y + 0.04f, 0.036f), matBlack);
            MakeBox("ChromeTrim",  holder, new Vector3(0f, 0f, 0.008f), new Vector3(glassSize.x + 0.022f, glassSize.y + 0.022f, 0.012f), matChrome);

            var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glass.name = "MirrorGlass";
            glass.transform.SetParent(holder, false);
            glass.transform.localPosition = new Vector3(0f, 0f, -0.004f);
            glass.transform.localRotation = Quaternion.identity;
            glass.transform.localScale = new Vector3(glassSize.x, glassSize.y, 1f);
            Object.DestroyImmediate(glass.GetComponent<Collider>());

            Vector3 mid = (headPos + armAnchor) * 0.5f;
            Vector3 diff = armAnchor - headPos;
            var arm = MakeBox(name + "_Arm", parent, mid, new Vector3(Mathf.Max(0.04f, diff.magnitude), 0.028f, 0.028f), matBlack);
            if (diff.sqrMagnitude > 0.001f)
                arm.transform.localRotation = Quaternion.FromToRotation(Vector3.right, diff.normalized);

            return glass.GetComponent<Renderer>();
        }

        private static TextMeshPro Create3dLabel(
            string name, Transform parent, string text, Vector3 localPos, Vector2 size,
            float fontSize, Color color, Quaternion localRot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.rectTransform.sizeDelta = size;
            return tmp;
        }

        private static Material MakeMat(Shader shader, string name, Color col, float smoothness, float metallic, Color? emission = null)
        {
            var m = new Material(shader) { name = name };
            m.SetColor("_BaseColor", col);
            m.color = col;
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            return m;
        }

        private static GameObject MakeBox(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject MakeCyl(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            go.transform.localScale = localScale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void BindWheel(
            Transform busRoot, Transform wcParent, Transform visParent,
            Dictionary<string, Transform> wheelMap, string wheelName,
            out WheelCollider wcOut, out Transform visOut)
        {
            wcOut = null;
            visOut = null;
            if (!wheelMap.TryGetValue(wheelName, out Transform wheelMesh) || wheelMesh == null) return;

            var rend = wheelMesh.GetComponent<Renderer>();
            Vector3 worldCenter = rend != null ? rend.bounds.center : wheelMesh.position;
            float radius = rend != null ? Mathf.Clamp(rend.bounds.extents.y, 0.42f, 0.58f) : 0.50f;
            Vector3 localPos = busRoot.InverseTransformPoint(worldCenter);

            var wcGo = new GameObject($"WC_{wheelName}");
            wcGo.transform.SetParent(wcParent, false);
            float suspDist = 0.24f;
            float targetPos = 0.50f;
            wcGo.transform.localPosition = new Vector3(localPos.x, radius + suspDist * targetPos, localPos.z);
            var wc = wcGo.AddComponent<WheelCollider>();
            wc.radius = radius;
            wc.suspensionDistance = suspDist;
            wc.mass = 65f;

            var spr = wc.suspensionSpring;
            spr.spring = 155000f;
            spr.damper = 16500f;
            spr.targetPosition = targetPos;
            wc.suspensionSpring = spr;

            var fwd = wc.forwardFriction; fwd.stiffness = 1.65f; wc.forwardFriction = fwd;
            var side = wc.sidewaysFriction; side.stiffness = 1.45f; wc.sidewaysFriction = side;

            var pivot = new GameObject($"Vis_{wheelName}").transform;
            pivot.SetParent(visParent, false);
            pivot.position = worldCenter;
            pivot.rotation = busRoot.rotation;
            wheelMesh.SetParent(pivot, true);

            wcOut = wc;
            visOut = pivot;
        }

        private static Light CreateHeadlightSpot(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = 65f;
            l.spotAngle = 58f;
            l.intensity = 45f;
            l.color = new Color(1f, 0.96f, 0.88f);
            return l;
        }

        private static Bounds MeasureBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }
    }
}
