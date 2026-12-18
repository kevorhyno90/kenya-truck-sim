using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KenyaStreetSim.Editor
{
    /// <summary>
    /// One-click Editor Builder for the custom 8K Blender ENA Coach Marcopolo Paradiso G7 1200 (KDL 166V, 6x2).
    /// Wires:
    ///   - Full-size 2.60m x 13.95m x 3.80m Class-A smoothed GLB with built-in 3D luxury wrap-around cockpit & 34-seat VIP cabin
    ///   - 6x2 WheelColliders (2 front steer + 4 dual middle drive + 2 rear tag) with realistic 13.8t coach physics
    ///   - Live steering wheel, Speed/RPM needles, pedals, park brake, passenger door [O], driver door [U], all 6 luggage bays [L], wipers [K]
    ///   - 4-mode ETS2 Camera Rig [C / 1-4] starting directly inside the wide RHD ETS2 Driver Cockpit!
    ///   - Saves Prefab: Assets/KenyaStreetSim/Prefabs/ENA_Coach_MarcopoloG7_Drivable.prefab
    ///   - Saves Playable Test Scene: Assets/KenyaStreetSim/Scenes/ENA_Coach_G7_TestDrive.unity
    /// </summary>
    public static class EnaCoachG7Builder
    {
        public const string GlbPath = "Assets/KenyaStreetSim/ImportedModels/OwnedFleet/ENA_Coach_MarcopoloG7_KDL166V.glb";
        public const string PrefabPath = "Assets/KenyaStreetSim/Prefabs/ENA_Coach_MarcopoloG7_Drivable.prefab";
        public const string TemplateScenePath = "Assets/KenyaStreetSim/Scenes/MarcopoloG8_TestDrive.unity";
        public const string TestScenePath = "Assets/KenyaStreetSim/Scenes/ENA_Coach_G7_TestDrive.unity";
        public const string FirstKenyaMapScenePath = "Assets/KenyaStreetSim/Scenes/KenyaTownStreets.unity";
        public const string ExtractedMatDir = "Assets/KenyaStreetSim/Materials/EnaCoachG7";

        [MenuItem("Kenya Street Sim/Build Drivable ENA Coach Marcopolo G7 (KDL 166V)")]
        public static string BuildAll()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
            if (modelAsset == null)
            {
                throw new System.Exception($"ENA Coach GLB not found at {GlbPath}. Export it from Blender first.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            Directory.CreateDirectory(ExtractedMatDir);

            // Load living 1,800m Kenyan Highway corridor (tarmac, Rift hills, traffic, footbridges, stages, dukas, trees!)
            UnityEngine.SceneManagement.Scene scene;
            if (File.Exists(TemplateScenePath))
            {
                scene = EditorSceneManager.OpenScene(TemplateScenePath, OpenSceneMode.Single);
                // Remove old Marcopolo G8 DD bus cleanly (we keep the highway & traffic untouched!)
                var oldBus = GameObject.Find("Marcopolo_G8_1800_DD_Drivable");
                if (oldBus != null) Object.DestroyImmediate(oldBus);
                var oldEna = GameObject.Find("ENA_Coach_MarcopoloG7_Drivable");
                if (oldEna != null) Object.DestroyImmediate(oldEna);
            }
            else
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            }

            // Build the drivable ENA Coach Marcopolo G7 (KDL 166V)
            var busRoot = BuildDrivableEnaCoach(modelAsset);
            // Kenyan Left-Hand Traffic: start cleanly in Left (-X = -4.2m) lane facing +Z!
            busRoot.transform.position = new Vector3(-4.2f, 0.04f, 0f);
            busRoot.transform.rotation = Quaternion.identity;

            // Re-bind oncoming & ahead highway traffic manager to our new ENA Coach!
            var trafficMgr = Object.FindAnyObjectByType<MarcopoloHighwayTraffic>();
            if (trafficMgr != null) trafficMgr.playerBus = busRoot.transform;

            // Save standalone drivable prefab
            PrefabUtility.SaveAsPrefabAssetAndConnect(busRoot, PrefabPath, InteractionMode.AutomatedAction);

            // Configure sunlit Kenyan highland lighting & Main Camera starting directly in ETS2 Driver Cockpit POV!
            var mainCam = Camera.main;
            if (mainCam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                camGo.AddComponent<UniversalAdditionalCameraData>();
            }
            // Remove legacy G8 camera script so EnaCoachG7RigController controls our 4-mode ETS2 camera cleanly!
            var oldCamScript = mainCam.GetComponent<MarcopoloTestDriveCamera>();
            if (oldCamScript != null) Object.DestroyImmediate(oldCamScript);

            mainCam.nearClipPlane = 0.05f;
            mainCam.farClipPlane = 1500f;
            mainCam.fieldOfView = 74f;
            mainCam.allowHDR = true;

            var rig = busRoot.GetComponent<EnaCoachG7RigController>();
            if (rig != null && rig.cockpitCameraAnchor != null)
            {
                mainCam.transform.SetPositionAndRotation(rig.cockpitCameraAnchor.position, rig.cockpitCameraAnchor.rotation);
            }

            // Boost directional sunlight warmth & clarity for crisp outdoor clearcoat highlights
            var sun = Object.FindAnyObjectByType<Light>();
            if (sun != null && sun.type == LightType.Directional)
            {
                sun.intensity = 2.1f;
                sun.color = new Color(1.0f, 0.975f, 0.93f);
                sun.transform.rotation = Quaternion.Euler(44f, -34f, 0f);
            }

            EditorSceneManager.SaveScene(scene, TestScenePath);
            AssetDatabase.SaveAssets();

            Bounds fb = MeasureBounds(busRoot);
            string summary = $"OK: Built {PrefabPath} & {TestScenePath} | Unity Bounds: W={fb.size.x:F2}m L={fb.size.z:F2}m H={fb.size.y:F2}m";
            Debug.Log($"[EnaCoachG7Builder] {summary}");
            return summary;
        }

        [MenuItem("Kenya Street Sim/Play ENA Coach G7 in First Kenya Map (KenyaTownStreets)")]
        public static string InstallIntoKenyaTownStreets()
        {
            var coachPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (coachPrefab == null)
            {
                BuildAll();
                coachPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            }
            if (coachPrefab == null)
                throw new System.Exception($"Missing ENA Coach prefab at {PrefabPath}");
            if (!File.Exists(FirstKenyaMapScenePath))
                throw new System.Exception($"First Kenya map scene not found at {FirstKenyaMapScenePath}");

            var scene = EditorSceneManager.OpenScene(FirstKenyaMapScenePath, OpenSceneMode.Single);

            // Clean up any previous ENA Coach G7 or proxy instances cleanly (idempotent)
            foreach (var oldName in new[] { "ENA_Coach_MarcopoloG7_Drivable", "ENA_Coach_MapProxy" })
            {
                var oldObj = GameObject.Find(oldName);
                if (oldObj != null) Object.DestroyImmediate(oldObj);
            }

            // Deactivate legacy PlayerFleet coaches cleanly (keep them untouched inside scene!)
            var oldFleet = GameObject.Find("PlayerFleet");
            if (oldFleet != null) oldFleet.SetActive(false);

            var loop = Object.FindAnyObjectByType<StreetGameLoop>();
            var routeMap = Object.FindAnyObjectByType<KenyaRouteMapUI>();

            // Spawn cleanly INSIDE Nairobi Wakulima HQ Flagship Terminal BAY 1 (ETS2/BUSSID start — player opens Door [O],
            // Luggage Bay [Y] to board passengers & cargo, then starts the Scania engine with [U] and exits through Gate OUT!)
            Vector3 spawnPos = new(-3.8f, 19.50f, 120.0f);
            Quaternion spawnRot = Quaternion.identity;
            BusStageZone nbiStage = null;
            foreach (var st in Object.FindObjectsByType<BusStageZone>(FindObjectsInactive.Include))
            {
                if (st.stageIndex == 0 && st.departureSpawnAnchor != null) { nbiStage = st; break; }
            }
            if (nbiStage != null)
            {
                spawnPos = nbiStage.departureSpawnAnchor.position;
                Vector3 fwd = nbiStage.departureSpawnAnchor.forward; fwd.y = 0f;
                spawnRot = fwd.sqrMagnitude > 0.01f ? Quaternion.LookRotation(fwd.normalized, Vector3.up) : Quaternion.identity;
            }

            // Raycast downward onto exact highway tarmac elevation so all 6x2 wheels sit flush on tarmac
            Physics.SyncTransforms();
            float groundY = KenyaNetworkData.GetElevationAt(spawnPos.x, spawnPos.z);
            if (Physics.Raycast(new Vector3(spawnPos.x, Mathf.Max(spawnPos.y, groundY) + 18f, spawnPos.z), Vector3.down, out RaycastHit hit, 45f, ~0, QueryTriggerInteraction.Ignore))
            {
                groundY = hit.point.y;
            }
            spawnPos.y = groundY + 0.14f;

            // Instantiate connected prefab of our 8K Blender ENA Coach Marcopolo G7 (KDL 166V)!
            var busObj = (GameObject)PrefabUtility.InstantiatePrefab(coachPrefab, scene);
            busObj.name = "ENA_Coach_MarcopoloG7_Drivable";
            busObj.transform.SetPositionAndRotation(spawnPos, spawnRot);

            // Create lightweight invisible kinematic proxy so all 42+ AI vehicles, 41 streaming towns,
            // 3D GPS arrows & [M] 41-Town Kenya Map Fast-Travel track our ENA Coach G7 natively!
            var proxyGo = new GameObject("ENA_Coach_MapProxy");
            proxyGo.transform.SetPositionAndRotation(spawnPos, spawnRot);
            var proxyRb = proxyGo.AddComponent<Rigidbody>();
            proxyRb.isKinematic = true;
            proxyRb.useGravity = false;
            var proxyVeh = proxyGo.AddComponent<KenyaStreetVehicle>();
            proxyVeh.displayName = "ENA Coach Marcopolo G7 (KDL 166V)";
            proxyVeh.jobRole = KenyaStreetVehicle.VehicleJobRole.BusPassenger;
            proxyVeh.isCoach = true;
            proxyVeh.enabled = false;

            var bridge = busObj.GetComponent<EnaCoachKenyaMapBridge>() ?? busObj.AddComponent<EnaCoachKenyaMapBridge>();
            bridge.bus = busObj.GetComponent<MarcopoloBusController>();
            bridge.rig = busObj.GetComponent<EnaCoachG7RigController>();
            bridge.gameLoop = loop;
            bridge.proxyVehicle = proxyVeh;
            bridge.routeMap = routeMap;

            var crew = busObj.GetComponent<EnaCoachPassengerCrew>() ?? busObj.AddComponent<EnaCoachPassengerCrew>();
            crew.bus = bridge.bus;
            crew.rig = bridge.rig;

            if (loop != null)
            {
                loop.externalPlayerCoachMode = true;
                loop.fleet = new[] { proxyVeh };
            }

            // Disable conflicting legacy camera/HUD/audio scripts (leave world, traffic, weather, time-of-day, streaming & [M] map active!)
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                var oldCam = mainCam.GetComponent<KenyaStreetCamera>();
                if (oldCam != null) oldCam.enabled = false;
                mainCam.nearClipPlane = 0.05f;
                mainCam.farClipPlane = 1500f;
                mainCam.fieldOfView = 79f;
                mainCam.allowHDR = true;

                var rig = busObj.GetComponent<EnaCoachG7RigController>();
                if (rig != null && rig.cockpitCameraAnchor != null)
                {
                    mainCam.transform.SetPositionAndRotation(rig.cockpitCameraAnchor.position, rig.cockpitCameraAnchor.rotation);
                }
            }

            void DisableLegacy<T>() where T : MonoBehaviour
            {
                var c = Object.FindAnyObjectByType<T>();
                if (c != null) c.enabled = false;
            }
            DisableLegacy<KenyaStreetAudio>();
            DisableLegacy<KenyaStreetHUD>();
            DisableLegacy<KenyaEts2RouteAdvisor>();
            DisableLegacy<KenyaDriverWalkAround>();
            DisableLegacy<KenyaBussidGarageUI>();
            DisableLegacy<KenyaBusCareerManager>();
            DisableLegacy<KenyaDynamicAccidentManager>();
            DisableLegacy<KenyaUltraGraphicsController>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, FirstKenyaMapScenePath);
            AssetDatabase.SaveAssets();

            // Put KenyaTownStreets.unity first & ensure NairobiHubWorld.unity is enabled in Build Settings for seamless portals!
            const string nairobiPath = "Assets/KenyaStreetSim/Scenes/NairobiHubWorld.unity";
            var buildScenes = new List<EditorBuildSettingsScene> { new(FirstKenyaMapScenePath, true) };
            if (File.Exists(nairobiPath)) buildScenes.Add(new(nairobiPath, true));
            foreach (var s in EditorBuildSettings.scenes)
            {
                if (s != null && s.path != FirstKenyaMapScenePath && s.path != nairobiPath) buildScenes.Add(s);
            }
            EditorBuildSettings.scenes = buildScenes.ToArray();

            string msg = $"OK: Installed ENA Coach Marcopolo G7 (KDL 166V) into First Kenya Map ({FirstKenyaMapScenePath}) @ {spawnPos:F2} yaw={spawnRot.eulerAngles.y:F1} deg!";
            Debug.Log($"[EnaCoachG7Builder] {msg}");
            return msg;
        }

        [MenuItem("Kenya Street Sim/ENA Coach G7/Install ENA Coach G7 into Full 1:1 Nairobi Map (NairobiHubWorld)")]
        public static string InstallIntoNairobiHubWorld()
        {
            const string nairobiPath = "Assets/KenyaStreetSim/Scenes/NairobiHubWorld.unity";
            var coachPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (coachPrefab == null)
            {
                BuildAll();
                coachPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            }
            if (coachPrefab == null) throw new System.Exception($"Missing ENA Coach prefab at {PrefabPath}");
            if (!File.Exists(nairobiPath)) throw new System.Exception($"NairobiHubWorld scene not found at {nairobiPath}");

            var scene = EditorSceneManager.OpenScene(nairobiPath, OpenSceneMode.Single);
            var oldBus = GameObject.Find("ENA_Coach_MarcopoloG7_Drivable");
            if (oldBus != null) Object.DestroyImmediate(oldBus);

            var oldFleet = GameObject.Find("PlayerFleet");
            if (oldFleet != null) oldFleet.SetActive(false);

            var layout = KenyaStreetSim.NairobiHub.NairobiHubLayoutData.GetOrBuild();
            Vector3 spawnPos = new(0f, 1.0f, 0f);
            float yawDeg = 68f;
            if (layout != null && layout.jumpPresets.Count > 0)
            {
                spawnPos = layout.jumpPresets[0].position;
                yawDeg = layout.jumpPresets[0].yawDeg;
            }
            Physics.SyncTransforms();
            if (Physics.Raycast(spawnPos + Vector3.up * 24f, Vector3.down, out RaycastHit hit, 50f, ~0, QueryTriggerInteraction.Ignore))
                spawnPos.y = hit.point.y + 0.16f;
            else
                spawnPos.y += 0.20f;

            var busObj = (GameObject)PrefabUtility.InstantiatePrefab(coachPrefab, scene);
            busObj.name = "ENA_Coach_MarcopoloG7_Drivable";
            busObj.transform.SetPositionAndRotation(spawnPos, Quaternion.Euler(0f, yawDeg, 0f));

            var nBridge = busObj.GetComponent<KenyaStreetSim.NairobiHub.EnaCoachNairobiHubBridge>()
                       ?? busObj.AddComponent<KenyaStreetSim.NairobiHub.EnaCoachNairobiHubBridge>();
            nBridge.bus = busObj.GetComponent<MarcopoloBusController>();
            nBridge.rig = busObj.GetComponent<EnaCoachG7RigController>();

            var crew = busObj.GetComponent<EnaCoachPassengerCrew>() ?? busObj.AddComponent<EnaCoachPassengerCrew>();
            crew.bus = nBridge.bus;
            crew.rig = nBridge.rig;

            var mainCam = Camera.main;
            if (mainCam != null)
            {
                var oldCam = mainCam.GetComponent<KenyaStreetCamera>();
                if (oldCam != null) oldCam.enabled = false;
                mainCam.nearClipPlane = 0.05f;
                mainCam.farClipPlane = 540f;
                mainCam.fieldOfView = 79f;
                mainCam.allowHDR = true;
            }

            // Disable conflicting legacy Nairobi Hub HUD/audio scripts cleanly (keep full 1:1 OSM roads/buildings/landmarks/weather!)
            var oldHub = Object.FindAnyObjectByType<KenyaStreetSim.NairobiHub.NairobiHubController>();
            if (oldHub != null) oldHub.enabled = false;
            var oldMir = Object.FindAnyObjectByType<KenyaStreetSim.NairobiHub.NairobiAaaMirrorsHud>();
            if (oldMir != null) oldMir.enabled = false;
            var oldAud = Object.FindAnyObjectByType<KenyaStreetAudio>();
            if (oldAud != null) oldAud.enabled = false;
            var oldMus = Object.FindAnyObjectByType<KenyaBusMusicPlayer>();
            if (oldMus != null) oldMus.enabled = false;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, nairobiPath);
            AssetDatabase.SaveAssets();

            string msg = $"OK: Installed ENA Coach Marcopolo G7 (KDL 166V) into Full 1:1 Real Nairobi ({nairobiPath}) @ {spawnPos:F1}!";
            Debug.Log($"[EnaCoachG7Builder] {msg}");
            return msg;
        }

        public static GameObject BuildDrivableEnaCoach(GameObject modelAsset)
        {
            var root = new GameObject("ENA_Coach_MarcopoloG7_Drivable");

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 14200f;
            rb.linearDamping = 0.014f;
            rb.angularDamping = 0.85f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            // Real Scania K440iB / Marcopolo Paradiso G7 6x2 ETS2-standard heavy diesel coach dynamics
            var ctrl = root.AddComponent<MarcopoloBusController>();
            ctrl.busRigidbody = rb;
            ctrl.ets2CoachPhysicsMode = true;  // True 12-speed Opticruise shifts (D1-D12), cushioned ETS2 steering & highway glide!
            ctrl.motorTorque = 2550f;          // Realistic heavy 14.5t Scania DC13 pull (NOT a sports car!)
            ctrl.brakeTorque = 28000f;         // Smooth progressive pneumatic air brakes
            ctrl.maxSteerAngle = 46f;          // Tight terminal parking lock at low speed
            ctrl.highSpeedSteerAngle = 12.5f;  // Confident smooth ETS2 highway curve tracking at 85-104 km/h
            ctrl.maxSpeedKmh = 96f;
            ctrl.antiRollStiffness = 7800f;    // Plush realistic pneumatic coach air-ride lean through turns
            ctrl.centerOfMassOffset = new Vector3(0f, 0.25f, 0.15f);

            var rig = root.AddComponent<EnaCoachG7RigController>();
            rig.bus = ctrl;

            // Instantiate & unpack clean glTFast model hierarchy
            var modelInst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            modelInst.name = "ENA_Coach_G7_Model";
            modelInst.transform.SetParent(root.transform, false);
            if (PrefabUtility.IsPartOfPrefabInstance(modelInst))
                PrefabUtility.UnpackPrefabInstance(modelInst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            // Verify orientation: Front (+Z) & wheel bottoms cleanly touching Y = 0!
            Bounds rawBounds = MeasureBounds(modelInst);
            if (rawBounds.size.x > rawBounds.size.z * 1.15f)
            {
                modelInst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                rawBounds = MeasureBounds(modelInst);
            }
            // Check whether steering wheel is on Right (+X) or Left (-X) — if SteeringWheel_Pivot is on -X (meaning bus faces -Z), rotate 180 deg!
            Transform swCheck = FindDeep(modelInst.transform, "SteeringWheel_Pivot");
            if (swCheck != null)
            {
                Vector3 swLocal = root.transform.InverseTransformPoint(swCheck.position);
                if (swLocal.z < 0f)
                {
                    modelInst.transform.localRotation *= Quaternion.Euler(0f, 180f, 0f);
                    rawBounds = MeasureBounds(modelInst);
                }
            }

            modelInst.transform.localPosition = new Vector3(
                -rawBounds.center.x,
                -rawBounds.min.y,
                -rawBounds.center.z
            );

            Bounds aligned = MeasureBounds(modelInst);
            var bodyCol = root.AddComponent<BoxCollider>();
            bodyCol.center = new Vector3(0f, aligned.size.y * 0.54f, 0f);
            bodyCol.size = new Vector3(
                Mathf.Clamp(aligned.size.x * 0.90f, 2.35f, 2.65f),
                Mathf.Clamp(aligned.size.y * 0.72f, 2.6f, 3.2f),
                Mathf.Clamp(aligned.size.z * 0.95f, 13.0f, 14.2f)
            );

            // Upgrade URP glass, clearcoat paint, chrome, sunstrip & emissive dashboard materials cleanly!
            UpgradeUrpCoachMaterials(modelInst);

            // Wire 6x2 WheelColliders (Axle1 Steer FL/FR, Axle2 Dual Drive RL1/RR1, Axle3 Single Tag RL2/RR2)
            var wcParent = new GameObject("WheelColliders").transform;
            wcParent.SetParent(root.transform, false);
            var visParent = new GameObject("WheelVisualPivots").transform;
            visParent.SetParent(root.transform, false);

            var wheelMap = new Dictionary<string, Transform>();
            foreach (var t in modelInst.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n == "Wheel_FL" || n == "Wheel_FR" || n == "Wheel_RL1" || n == "Wheel_RR1" || n == "Wheel_RL2" || n == "Wheel_RR2")
                {
                    if (!wheelMap.ContainsKey(n)) wheelMap[n] = t;
                }
            }

            // Note: In glTF -> Unity X-negation, Blender's Wheel_FL (+X) is Unity's Left (-X), Wheel_FR (-X) is Unity's Right (+X) -> matches FL/FR directly!
            BindWheel(root.transform, wcParent, visParent, wheelMap, "Wheel_FL",  true,  out ctrl.wc_FL1, out ctrl.vis_FL1);
            BindWheel(root.transform, wcParent, visParent, wheelMap, "Wheel_FR",  true,  out ctrl.wc_FR1, out ctrl.vis_FR1);
            BindWheel(root.transform, wcParent, visParent, wheelMap, "Wheel_RL1", false, out ctrl.wc_RL1, out ctrl.vis_RL1);
            BindWheel(root.transform, wcParent, visParent, wheelMap, "Wheel_RR1", false, out ctrl.wc_RR1, out ctrl.vis_RR1);
            BindWheel(root.transform, wcParent, visParent, wheelMap, "Wheel_RL2", false, out ctrl.wc_RL2, out ctrl.vis_RL2);
            BindWheel(root.transform, wcParent, visParent, wheelMap, "Wheel_RR2", false, out ctrl.wc_RR2, out ctrl.vis_RR2);

            // Wire Built-in 3D Luxury Cockpit, Doors, Luggage Bays & Wipers to EnaCoachG7RigController!
            rig.steeringWheelPivot  = FindDeep(modelInst.transform, "SteeringWheel_Pivot");
            rig.speedNeedlePivot    = FindDeep(modelInst.transform, "Needle_Speedo");
            rig.rpmNeedlePivot      = FindDeep(modelInst.transform, "Needle_RPM");
            rig.parkBrakeLeverPivot = FindDeep(modelInst.transform, "ParkBrake_Lever_Pivot");
            rig.pedalAccelerator    = FindDeep(modelInst.transform, "Pedal_Accelerator");
            rig.pedalBrake          = FindDeep(modelInst.transform, "Pedal_Brake");
            rig.wiperLeft           = FindDeep(modelInst.transform, "Wiper_L");
            rig.wiperRight          = FindDeep(modelInst.transform, "Wiper_R");
            rig.passengerDoorPivot  = FindDeep(modelInst.transform, "Door_Passenger_Pivot");
            rig.driverDoorPivot     = FindDeep(modelInst.transform, "Door_Driver_Pivot");

            rig.luggageRightPivots = new[]
            {
                FindDeep(modelInst.transform, "LuggagePivot_R1"),
                FindDeep(modelInst.transform, "LuggagePivot_R2"),
                FindDeep(modelInst.transform, "LuggagePivot_R3"),
            };
            rig.luggageLeftPivots = new[]
            {
                FindDeep(modelInst.transform, "LuggagePivot_L1"),
                FindDeep(modelInst.transform, "LuggagePivot_L2"),
                FindDeep(modelInst.transform, "LuggagePivot_L3"),
            };

            // Real Headlight SpotLight Beams
            var beamL = CreateHeadlightSpot(root.transform, "HeadlightBeam_L", new Vector3(-0.85f, 0.96f, aligned.max.z + 0.08f));
            var beamR = CreateHeadlightSpot(root.transform, "HeadlightBeam_R", new Vector3( 0.85f, 0.96f, aligned.max.z + 0.08f));
            ctrl.headlightBeams = new[] { beamL, beamR };

            // Exact ETS2 Full-Dashboard RHD Cockpit Camera Anchor derived directly from SteeringWheel_Pivot!
            // Seated back in the captain's chair so the FULL walnut Scania wheel, all 16 amber switches,
            // 10" live GPS map, glowing gauges, right panel, 7" live CCTV & highway road are all clearly visible!
            var cockpitAnchor = new GameObject("CockpitCameraAnchor").transform;
            cockpitAnchor.SetParent(root.transform, false);
            if (rig.steeringWheelPivot != null)
            {
                Vector3 swLoc = root.transform.InverseTransformPoint(rig.steeringWheelPivot.position);
                cockpitAnchor.localPosition = new Vector3(swLoc.x, swLoc.y + 0.54f, swLoc.z - 0.60f);
                cockpitAnchor.localRotation = Quaternion.Euler(10.2f, 0f, 0f);
            }
            else
            {
                cockpitAnchor.localPosition = new Vector3(0.67f, 1.87f, 4.81f);
                cockpitAnchor.localRotation = Quaternion.Euler(11.5f, 0f, 0f);
            }
            rig.cockpitCameraAnchor = cockpitAnchor;

            // Executive 2+1 Cabin Camera Anchor (down center crimson-carpet aisle looking forward at Bus TVs!)
            var cabinAnchor = new GameObject("CabinCameraAnchor").transform;
            cabinAnchor.SetParent(root.transform, false);
            cabinAnchor.localPosition = new Vector3(0f, 2.34f, -2.2f);
            cabinAnchor.localRotation = Quaternion.Euler(4f, 0f, 0f);
            rig.cabinCameraAnchor = cabinAnchor;

            // Real-Photo Front-Right 3/4 Showcase Anchor (cleanly inside oncoming lane clearance so traffic doesn't block view!)
            var frontAnchor = new GameObject("FrontShowcaseAnchor").transform;
            frontAnchor.SetParent(root.transform, false);
            frontAnchor.localPosition = new Vector3(5.8f, 1.95f, 11.4f);
            frontAnchor.LookAt(root.transform.TransformPoint(new Vector3(0f, 1.85f, 0.2f)));
            rig.frontShowcaseAnchor = frontAnchor;

            // Attach 5-layer Real Field-Recorded Turbo Coach Audio Engine!
            var audioDrv = root.AddComponent<VolvoBusAudioDriver>();
            audioDrv.bus = ctrl;

            return root;
        }

        private static void UpgradeUrpCoachMaterials(GameObject modelInst)
        {
            var clonedMats = new Dictionary<Material, Material>();
            foreach (var rend in modelInst.GetComponentsInChildren<Renderer>(true))
            {
                var mats = rend.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var orig = mats[i];
                    if (orig == null) continue;
                    if (!clonedMats.TryGetValue(orig, out var mat))
                    {
                        mat = Object.Instantiate(orig);
                        string safeName = orig.name.Replace("/", "_").Replace(":", "_");
                        string assetPath = $"{ExtractedMatDir}/{safeName}.mat";
                        if (AssetDatabase.LoadAssetAtPath<Material>(assetPath) != null)
                            AssetDatabase.DeleteAsset(assetPath);

                        TuneMaterialForUrp(mat, safeName);
                        AssetDatabase.CreateAsset(mat, assetPath);
                        clonedMats[orig] = mat;
                    }
                    mats[i] = mat;
                    changed = true;
                }
                if (changed) rend.sharedMaterials = mats;
            }
        }

        private static void TuneMaterialForUrp(Material mat, string name)
        {
            string nl = name.ToLowerInvariant();

            // 1. Crystal-Clear Anti-Glare Windshield Glass (100% invisible from inside cockpit, clean glass sheen outside!)
            if (nl.Contains("windshield_clearglass") || nl.Contains("clearpoly_glass"))
            {
                ConfigureTransparentGlass(mat, new Color(0.10f, 0.22f, 0.34f, 0.08f), 0.72f, 3000, antiGlare: true, singleSidedExterior: true);
            }
            // 2. Sleek Rich Midnight-Navy Touring Coach Side Glass (glossy tinted outside, 100% crystal-clear looking out from inside!),
            //    Crystal-Clear Anti-Glare Driver Door Glass & Cab Modesty Glass
            else if (nl.Contains("side_tintedglass") || nl.Contains("door_tintedglass") || nl.Contains("modestyglass"))
            {
                if (nl.Contains("door"))
                    ConfigureTransparentGlass(mat, new Color(0.12f, 0.24f, 0.34f, 0.04f), 0.18f, 3000, antiGlare: true, singleSidedExterior: true);
                else if (nl.Contains("modesty"))
                    ConfigureTransparentGlass(mat, new Color(0.06f, 0.14f, 0.24f, 0.22f), 0.65f, 3000, antiGlare: true, singleSidedExterior: false);
                else
                    ConfigureTransparentGlass(mat, new Color(0.014f, 0.042f, 0.105f, 0.74f), 0.94f, 3000, antiGlare: false, singleSidedExterior: true);
            }
            else if (nl.Contains("rear_tinted_glass"))
            {
                ConfigureTransparentGlass(mat, new Color(0.02f, 0.08f, 0.18f, 0.78f), 0.96f, 3000, antiGlare: false, singleSidedExterior: true);
            }
            // 3. Crisp Front Golden-Yellow ENA Coach Sunstrip (URP Unlit Transparent -> ZERO milky specular sheet on alpha=0 glass!)
            else if (nl.Contains("sunstrip"))
            {
                Texture sunTex = mat.HasProperty("baseColorTexture") ? mat.GetTexture("baseColorTexture")
                               : (mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : mat.mainTexture);
                var urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
                if (urpUnlit != null && sunTex != null)
                {
                    mat.shader = urpUnlit;
                    mat.SetFloat("_Surface", 1f);
                    mat.SetFloat("_Blend", 0f);
                    mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_ZWrite", 0f);
                    mat.SetFloat("_Cull", (float)CullMode.Back); // Exterior decal renders outside, mirrored interior decal renders readable inside!
                    mat.SetTexture("_BaseMap", sunTex);
                    mat.SetColor("_BaseColor", Color.white);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = 3060;
                }
            }
            // 4. Crisp Automotive Gloss Coach Paint & Vibrant Livery (balanced clearcoat so ENA Coach pops with ZERO white washout!)
            else if (nl.Contains("flankdoors") || nl.Contains("rear_hatch"))
            {
                if (mat.HasProperty("_RoughnessFactor")) mat.SetFloat("_RoughnessFactor", 0.28f);
                if (mat.HasProperty("_MetallicFactor")) mat.SetFloat("_MetallicFactor", 0.02f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.66f);
            }
            else if (nl.Contains("pearlwhite") || nl.Contains("fieryorange"))
            {
                if (mat.HasProperty("_RoughnessFactor")) mat.SetFloat("_RoughnessFactor", 0.18f);
                if (mat.HasProperty("_MetallicFactor")) mat.SetFloat("_MetallicFactor", 0.04f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.78f);
            }
            // 5. Blazing Mirror-Chrome Alcoa Rims, Hub, Lug Nuts & Headlight Reflectors
            else if (nl.Contains("mirrorchrome") || nl.Contains("machined_chrome"))
            {
                if (mat.HasProperty("_MetallicFactor")) mat.SetFloat("_MetallicFactor", 0.98f);
                if (mat.HasProperty("_RoughnessFactor")) mat.SetFloat("_RoughnessFactor", 0.07f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.98f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.93f);
            }
            // 6. Glowing Backlit Dashboard Gauges, Screens, Bus TVs & LEDs
            else if (nl.Contains("cluster") || nl.Contains("multimedia") || nl.Contains("cctv")
                  || nl.Contains("amber_switch") || nl.Contains("right_panel") || nl.Contains("bustv"))
            {
                if (mat.HasProperty("_RoughnessFactor")) mat.SetFloat("_RoughnessFactor", 0.14f);
            }
        }

        private static void ConfigureTransparentGlass(Material mat, Color rgba, float smoothness, int queue, bool antiGlare = false, bool singleSidedExterior = true)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit != null)
            {
                mat.shader = urpLit;
                mat.SetFloat("_Surface", 1f); // Transparent
                mat.SetFloat("_Blend", 0f);   // Alpha
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                // Exterior single-sided culling keeps glossy tinted coach glass from outside while giving
                // 100% crystal-clear, zero-haze visibility looking outward from inside the cockpit & cabin!
                mat.SetFloat("_Cull", (float)((antiGlare || singleSidedExterior) ? CullMode.Back : CullMode.Off));
                mat.SetColor("_BaseColor", rgba);
                mat.SetFloat("_Metallic", antiGlare ? 0.0f : 0.12f);
                mat.SetFloat("_Smoothness", smoothness);
                if (antiGlare)
                {
                    mat.SetFloat("_EnvironmentReflections", 0f);
                    mat.SetFloat("_SpecularHighlights", 0f);
                    mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                    mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                }
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = queue;
            }
        }

        private static void BindWheel(
            Transform busRoot, Transform wcParent, Transform visParent,
            Dictionary<string, Transform> wheelMap, string wheelName, bool isSteer,
            out WheelCollider wcOut, out Transform visPivotOut)
        {
            wcOut = null;
            visPivotOut = null;
            if (!wheelMap.TryGetValue(wheelName, out Transform wheelMesh) || wheelMesh == null)
            {
                Debug.LogWarning($"[EnaCoachG7Builder] Wheel mesh '{wheelName}' not found in GLB!");
                return;
            }

            Bounds wb = MeasureBounds(wheelMesh.gameObject);
            Vector3 localCenter = busRoot.InverseTransformPoint(wb.center);
            float radius = Mathf.Clamp(wb.extents.y, 0.48f, 0.56f);

            // Clean world-aligned visual pivot centered dead-on the wheel axle!
            var visPivot = new GameObject($"VisPivot_{wheelName}").transform;
            visPivot.SetParent(visParent, false);
            visPivot.localPosition = localCenter;
            visPivot.localRotation = Quaternion.identity;
            wheelMesh.SetParent(visPivot, worldPositionStays: true);
            visPivotOut = visPivot;

            // Plush Real Marcopolo G7 6x2 Pneumatic Air-Ride WheelCollider Suspension!
            var wcGo = new GameObject($"WC_{wheelName}");
            wcGo.transform.SetParent(wcParent, false);
            wcGo.transform.localPosition = new Vector3(localCenter.x, localCenter.y + 0.09f, localCenter.z);
            var wc = wcGo.AddComponent<WheelCollider>();
            wc.mass = 110f;
            wc.radius = radius;
            wc.suspensionDistance = 0.38f;
            wc.wheelDampingRate = 0.24f;
            wc.forceAppPointDistance = 0.24f;

            var spring = wc.suspensionSpring;
            spring.spring = isSteer ? 68000f : 74000f;
            spring.damper = 8200f;
            spring.targetPosition = 0.42f;
            wc.suspensionSpring = spring;

            var fwd = wc.forwardFriction;
            fwd.stiffness = 1.55f;
            wc.forwardFriction = fwd;

            var side = wc.sidewaysFriction;
            side.stiffness = isSteer ? 1.80f : 1.70f;
            wc.sidewaysFriction = side;

            wcOut = wc;
        }

        private static Light CreateHeadlightSpot(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = 95f;
            l.spotAngle = 62f;
            l.intensity = 1400f;
            l.color = new Color(0.95f, 0.97f, 1.0f);
            return l;
        }

        private static Transform FindDeep(Transform root, string targetName)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == targetName) return t;
            }
            return null;
        }

        private static Bounds MeasureBounds(GameObject go)
        {
            var rends = go.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in rends)
            {
                if (r == null) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }
    }
}
