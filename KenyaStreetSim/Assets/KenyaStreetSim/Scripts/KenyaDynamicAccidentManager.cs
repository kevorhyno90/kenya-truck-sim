using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Dynamic One-Time Kenyan Highway Accident & Emergency Rescue Incident System!
    /// - Occasionally spawns a realistic road accident on open highway ahead of your coach:
    ///   crashed tilted car + rising dark smoke + Kenya Police Land Cruiser (flashing blue/red beacons) +
    ///   sculpted Red County Fire Rescue Truck (ladder, turret & emergency beacons) + traffic officers &
    ///   firefighters directing traffic + orange cones + flashing bypass chevron sign + compacted red-murram
    ///   temporary roadside bypass detour!
    /// - Both AI traffic and the player bus smoothly follow the roadside bypass around the accident and rejoin the road.
    /// - Once the player passes > 320m beyond the incident, the scene automatically clears and is recorded as cleared —
    ///   the next time you pass that exact stretch of road, the accident will NOT be there (a true one-time incident!).
    /// </summary>
    public class KenyaDynamicAccidentManager : MonoBehaviour
    {
        public static KenyaDynamicAccidentManager Instance { get; private set; }

        public bool HasActiveIncident => activeIncidentRoot != null;
        public Vector3 ActiveIncidentCenter { get; private set; }
        public Vector3 ActiveIncidentForward { get; private set; }
        public float ActiveBypassSideSign { get; private set; } = -1f; // -1 = bypass left shoulder, +1 = bypass right shoulder

        private GameObject activeIncidentRoot;
        private readonly List<Vector2> clearedZonesXZ = new List<Vector2>();
        private readonly List<(Renderer rend, bool isBlue, int group)> beaconRenderers = new List<(Renderer, bool, int)>();
        private readonly List<(Light light, bool isBlue)> beaconLights = new List<(Light, bool)>();
        private MaterialPropertyBlock beaconMpb;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private Vector3 lastCheckedPlayerPos;
        private float cumulativeDriveMeters;
        private float nextTriggerDriveMeters = 240f;
        private bool announcedApproach;
        private bool playerReachedIncident;
        private float sceneSpawnTime;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            beaconMpb = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            ClearActiveIncident(recordCleared: false);
        }

        public void ResetForNewRoute()
        {
            ClearActiveIncident(recordCleared: false);
            cumulativeDriveMeters = 0f;
            nextTriggerDriveMeters = 220f;
            announcedApproach = false;
            playerReachedIncident = false;
        }

        /// <summary>
        /// Called by KenyaSplineTraffic to check whether an AI vehicle is near the active accident
        /// and should smoothly curve onto the temporary roadside bypass lane and reduce speed!
        /// </summary>
        public bool TryGetBypassGuidance(Vector3 vehiclePos, Vector3 vehicleFwd, out float lateralShiftMeters, out float bypassSpeedCapMs)
        {
            lateralShiftMeters = 0f;
            bypassSpeedCapMs = 18f;
            if (activeIncidentRoot == null) return false;

            Vector3 rel = vehiclePos - ActiveIncidentCenter;
            rel.y = 0f;
            if (rel.sqrMagnitude > 88f * 88f) return false;

            float along = Vector3.Dot(rel, ActiveIncidentForward);
            if (Mathf.Abs(along) > 68f) return false;

            // Smooth cosine bell curve guiding vehicles out onto the bypass (~8.2m past road edge) and smoothly back!
            float u = Mathf.Clamp01(1f - Mathf.Abs(along) / 62f);
            float smooth = u * u * (3f - 2f * u);

            // Convert world bypass direction (ActiveBypassSideSign * incidentRight) into the vehicle's own local right direction
            Vector3 incRight = Vector3.Cross(Vector3.up, ActiveIncidentForward).normalized;
            Vector3 bypassWorldDir = incRight * ActiveBypassSideSign;
            Vector3 vehRight = Vector3.Cross(Vector3.up, vehicleFwd).normalized;
            float signInVehSpace = Vector3.Dot(bypassWorldDir, vehRight) >= 0f ? 1f : -1f;

            lateralShiftMeters = signInVehSpace * smooth * 8.6f;
            bypassSpeedCapMs = Mathf.Lerp(11.5f, 6.8f, smooth);
            return true;
        }

        /// <summary>Spawns a one-time rescue accident scene cleanly on open highway ahead of the active vehicle.</summary>
        public bool TrySpawnIncidentAhead(float aheadMinMeters = 195f, float aheadMaxMeters = 320f, bool forceNow = false)
        {
            if (activeIncidentRoot != null) return false;
            var loop = StreetGameLoop.Instance;
            if (loop == null || loop.ActiveVehicle == null) return false;

            var veh = loop.ActiveVehicle;
            Vector3 pPos = veh.transform.position;
            Vector3 pFwd = veh.transform.forward;
            pFwd.y = 0f;
            if (pFwd.sqrMagnitude < 0.01f) pFwd = Vector3.forward;
            pFwd.Normalize();

            float[] tryDists = forceNow
                ? new[] { 95f, 130f, 175f, 220f, 270f }
                : new[] { aheadMinMeters, (aheadMinMeters + aheadMaxMeters) * 0.5f, aheadMaxMeters, aheadMaxMeters + 60f };

            for (int t = 0; t < tryDists.Length; t++)
            {
                Vector3 probe = pPos + pFwd * tryDists[t];
                if (!KenyaNetworkData.FindNearestRoadPoint(probe, out Vector3 roadPt, out Vector3 roadFwd, out float dRoad))
                    continue;
                if (dRoad > 32f) continue;

                // Ensure road direction roughly aligns with player travel so incident sits right ahead!
                if (Vector3.Dot(roadFwd, pFwd) < 0f) roadFwd = -roadFwd;
                Vector2 ptXZ = new Vector2(roadPt.x, roadPt.z);

                // Keep well away from roundabouts, towns/stations, and previously cleared accident spots!
                if (!KenyaNetworkData.IsClearOfAllRoundabouts(ptXZ, 75f)) continue;
                if (!forceNow && IsTooCloseToAnyHub(ptXZ, 95f)) continue;
                if (!forceNow && WasRecentlyCleared(ptXZ, 260f)) continue;

                SpawnRescueSceneAt(roadPt, roadFwd);
                return true;
            }
            return false;
        }

        private void Update()
        {
            var loop = StreetGameLoop.Instance;
            if (loop == null || loop.State != StreetGameLoop.RunState.Running || loop.ActiveVehicle == null)
            {
                return;
            }

            Vector3 pPos = loop.ActiveVehicle.transform.position;
            if (lastCheckedPlayerPos.sqrMagnitude > 0.1f)
            {
                float step = Vector3.Distance(pPos, lastCheckedPlayerPos);
                if (step < 50f) cumulativeDriveMeters += step;
            }
            lastCheckedPlayerPos = pPos;

            // Animate emergency strobes (Kenya Police Blue/Red + County Fire Truck Red/Amber)!
            if (activeIncidentRoot != null)
            {
                AnimateEmergencyBeacons();

                float distToScene = Vector3.Distance(pPos, ActiveIncidentCenter);
                if (!announcedApproach && distToScene < 170f)
                {
                    announcedApproach = true;
                    loop.hud?.ShowToast("ROAD ACCIDENT AHEAD — POLICE & FIRE RESCUE ON SCENE! SLOW DOWN & USE ROADSIDE BYPASS!");
                }
                if (distToScene < 55f)
                {
                    playerReachedIncident = true;
                }

                // Clear incident cleanly once player has passed through and driven > 310m away!
                Vector3 toPlayer = pPos - ActiveIncidentCenter;
                toPlayer.y = 0f;
                float pastDot = Vector3.Dot(toPlayer, ActiveIncidentForward);
                if ((playerReachedIncident && distToScene > 290f) || pastDot > 320f || (Time.time - sceneSpawnTime > 420f && distToScene > 260f))
                {
                    ClearActiveIncident(recordCleared: true);
                    nextTriggerDriveMeters = cumulativeDriveMeters + Random.Range(1400f, 2300f);
                }
                return;
            }

            // Periodically spawn a one-time highway rescue incident ahead when cruising open highway
            if (cumulativeDriveMeters >= nextTriggerDriveMeters && loop.ActiveVehicle.SpeedKmh > 25f)
            {
                if (TrySpawnIncidentAhead(205f, 320f, forceNow: false))
                {
                    nextTriggerDriveMeters = cumulativeDriveMeters + Random.Range(1500f, 2400f);
                }
                else
                {
                    nextTriggerDriveMeters = cumulativeDriveMeters + 140f; // Retry slightly further down the road
                }
            }
        }

        private void SpawnRescueSceneAt(Vector3 centerPos, Vector3 roadFwd)
        {
            ClearActiveIncident(recordCleared: false);

            roadFwd.y = 0f;
            roadFwd.Normalize();
            Vector3 roadRight = Vector3.Cross(Vector3.up, roadFwd).normalized;
            centerPos.y = KenyaNetworkData.GetElevationAt(centerPos.x, centerPos.z) + 0.04f;

            ActiveIncidentCenter = centerPos;
            ActiveIncidentForward = roadFwd;
            ActiveBypassSideSign = -1f; // Smooth temporary left-shoulder bypass in Kenyan LHT!
            announcedApproach = false;
            playerReachedIncident = false;
            sceneSpawnTime = Time.time;

            activeIncidentRoot = new GameObject("Kenya_Dynamic_Accident_Rescue_Incident");
            activeIncidentRoot.transform.position = centerPos;
            activeIncidentRoot.transform.rotation = Quaternion.LookRotation(roadFwd, Vector3.up);
            var root = activeIncidentRoot.transform;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material matFireRed   = MakeMat(lit, new Color(0.76f, 0.08f, 0.08f), 0.72f, 0.20f);
            Material matPolWhite  = MakeMat(lit, new Color(0.92f, 0.93f, 0.95f), 0.65f, 0.14f);
            Material matPolNavy   = MakeMat(lit, new Color(0.08f, 0.18f, 0.38f), 0.55f, 0.12f);
            Material matWreckCar  = MakeMat(lit, new Color(0.28f, 0.34f, 0.42f), 0.52f, 0.30f);
            Material matDarkMetal = MakeMat(lit, new Color(0.14f, 0.15f, 0.17f), 0.38f, 0.45f);
            Material matChrome    = MakeMat(lit, new Color(0.84f, 0.87f, 0.90f), 0.90f, 0.85f);
            Material matGlass     = MakeMat(lit, new Color(0.10f, 0.16f, 0.22f), 0.90f, 0.15f);
            Material matConeOrg   = MakeMat(lit, new Color(0.95f, 0.38f, 0.04f), 0.45f, 0.05f, new Color(0.45f, 0.16f, 0.01f));
            Material matWhiteRef  = MakeMat(lit, new Color(0.96f, 0.96f, 0.94f), 0.55f, 0.05f, new Color(0.25f, 0.25f, 0.22f));
            Material matBypassDirt= MakeMat(lit, new Color(0.56f, 0.35f, 0.22f), 0.12f, 0.0f);
            Material matBlueLed   = MakeMat(lit, new Color(0.10f, 0.45f, 1.00f), 0.85f, 0.10f, new Color(0.10f, 0.45f, 1.0f) * 5.0f);
            Material matRedLed    = MakeMat(lit, new Color(1.00f, 0.12f, 0.08f), 0.85f, 0.10f, new Color(1.00f, 0.12f, 0.08f) * 5.0f);
            Material matAmberLed  = MakeMat(lit, new Color(1.00f, 0.62f, 0.04f), 0.85f, 0.10f, new Color(1.00f, 0.62f, 0.04f) * 4.2f);

            // 1. SMOOTH COMPACTED RED-MURRAM TEMPORARY ROADSIDE BYPASS LANE (drivable around the accident!)
            BuildBypassSurface(root, matBypassDirt);

            // 2. CRASHED SALOON CAR angled across the main lane + rising dark smoke!
            var wreck = new GameObject("CrashedVehicleWreck").transform;
            wreck.SetParent(root, false);
            wreck.localPosition = new Vector3(1.2f, 0.08f, 3.2f);
            wreck.localRotation = Quaternion.Euler(4f, 48f, -11f);
            AddBox(wreck, "WreckBody", new Vector3(0f, 0.62f, 0f), new Vector3(1.82f, 0.62f, 4.35f), matWreckCar, withCol: true);
            AddBox(wreck, "WreckCabin", new Vector3(0f, 1.12f, -0.25f), new Vector3(1.62f, 0.52f, 2.15f), matGlass, withCol: false);
            AddBox(wreck, "CrumpledHood", new Vector3(0.08f, 0.86f, 1.48f), new Vector3(1.68f, 0.16f, 1.10f), matWreckCar, withCol: false)
                .transform.localRotation = Quaternion.Euler(-22f, 6f, 8f);
            AddBox(wreck, "WreckBumper", new Vector3(0f, 0.34f, 2.22f), new Vector3(1.78f, 0.24f, 0.22f), matDarkMetal, withCol: false);
            BuildAccidentSmoke(wreck, new Vector3(0.1f, 1.05f, 1.65f));

            // 3. KENYA POLICE RESCUE LAND CRUISER blocking approach lane with flashing Blue/Red roof beacons!
            var pol = new GameObject("KenyaPoliceRescueCruiser").transform;
            pol.SetParent(root, false);
            pol.localPosition = new Vector3(-0.6f, 0.04f, -7.8f);
            pol.localRotation = Quaternion.Euler(0f, 24f, 0f);
            AddBox(pol, "PolChassis", new Vector3(0f, 0.88f, 0f), new Vector3(1.94f, 0.92f, 4.95f), matPolWhite, withCol: true);
            AddBox(pol, "PolStripe", new Vector3(0f, 0.94f, 0f), new Vector3(1.98f, 0.24f, 4.98f), matPolNavy, withCol: false);
            AddBox(pol, "PolCab", new Vector3(0f, 1.56f, -0.15f), new Vector3(1.78f, 0.64f, 2.35f), matPolWhite, withCol: false);
            AddBox(pol, "PolGlass", new Vector3(0f, 1.56f, -0.15f), new Vector3(1.82f, 0.46f, 2.20f), matGlass, withCol: false);
            AddEmergencyWheels(pol, 0.94f, 1.55f, -1.55f, 0.42f, matDarkMetal, matChrome);
            var polL = AddBox(pol, "PolBeaconBlue", new Vector3(-0.34f, 1.98f, 0.10f), new Vector3(0.56f, 0.16f, 0.24f), matBlueLed, false).GetComponent<Renderer>();
            var polR = AddBox(pol, "PolBeaconRed",  new Vector3( 0.34f, 1.98f, 0.10f), new Vector3(0.56f, 0.16f, 0.24f), matRedLed,  false).GetComponent<Renderer>();
            beaconRenderers.Add((polL, true, 0));
            beaconRenderers.Add((polR, false, 0));
            AddBeaconLight(pol, new Vector3(-0.34f, 2.25f, 0.10f), new Color(0.12f, 0.48f, 1.0f), true);
            AddBeaconLight(pol, new Vector3( 0.34f, 2.25f, 0.10f), new Color(1.0f, 0.12f, 0.08f), false);
            AddSignText(pol, "PolSideL", "KENYA POLICE", new Vector3(-1.01f, 0.94f, 0.2f), new Vector2(2.6f, 0.32f), 1.45f, Color.white, Quaternion.Euler(0f, 90f, 0f));
            AddSignText(pol, "PolSideR", "KENYA POLICE", new Vector3( 1.01f, 0.94f, 0.2f), new Vector2(2.6f, 0.32f), 1.45f, Color.white, Quaternion.Euler(0f, -90f, 0f));

            // 4. COUNTY FIRE RESCUE TRUCK (vivid Fire Red body, silver ladder, hose lockers, water cannon & emergency beacons!)
            var fire = new GameObject("KenyaCountyFireRescueTruck").transform;
            fire.SetParent(root, false);
            fire.localPosition = new Vector3(2.8f, 0.04f, 12.6f);
            fire.localRotation = Quaternion.Euler(0f, -158f, 0f);
            AddBox(fire, "FireCab", new Vector3(0f, 1.56f, 2.65f), new Vector3(2.38f, 2.08f, 2.25f), matFireRed, withCol: true);
            AddBox(fire, "FireWindshield", new Vector3(0f, 1.96f, 3.74f), new Vector3(2.14f, 0.86f, 0.10f), matGlass, false);
            AddBox(fire, "FireBody", new Vector3(0f, 1.66f, -1.25f), new Vector3(2.44f, 2.18f, 5.60f), matFireRed, withCol: true);
            AddBox(fire, "FireWhiteStripe", new Vector3(0f, 1.25f, -0.20f), new Vector3(2.48f, 0.24f, 7.65f), matWhiteRef, false);
            AddBox(fire, "FireLockerL", new Vector3(-1.24f, 1.38f, -1.25f), new Vector3(0.05f, 1.24f, 4.40f), matChrome, false);
            AddBox(fire, "FireLockerR", new Vector3( 1.24f, 1.38f, -1.25f), new Vector3(0.05f, 1.24f, 4.40f), matChrome, false);
            // Roof rescue extension ladder + water monitor turret
            AddBox(fire, "LadderRailL", new Vector3(-0.34f, 2.92f, -1.35f), new Vector3(0.08f, 0.12f, 5.40f), matChrome, false);
            AddBox(fire, "LadderRailR", new Vector3( 0.34f, 2.92f, -1.35f), new Vector3(0.08f, 0.12f, 5.40f), matChrome, false);
            for (int r = 0; r < 10; r++)
                AddBox(fire, $"LadderRung_{r}", new Vector3(0f, 2.92f, -3.7f + r * 0.52f), new Vector3(0.68f, 0.06f, 0.06f), matChrome, false);
            AddBox(fire, "WaterTurret", new Vector3(0f, 2.96f, 1.95f), new Vector3(0.32f, 0.38f, 0.72f), matChrome, false);
            AddEmergencyWheels(fire, 1.14f, 2.55f, -2.10f, 0.48f, matDarkMetal, matChrome);
            var fireL = AddBox(fire, "FireBeaconL", new Vector3(-0.68f, 2.74f, 2.95f), new Vector3(0.54f, 0.20f, 0.26f), matRedLed, false).GetComponent<Renderer>();
            var fireR = AddBox(fire, "FireBeaconR", new Vector3( 0.68f, 2.74f, 2.95f), new Vector3(0.54f, 0.20f, 0.26f), matAmberLed, false).GetComponent<Renderer>();
            beaconRenderers.Add((fireL, false, 1));
            beaconRenderers.Add((fireR, true, 1));
            AddBeaconLight(fire, new Vector3(0f, 3.10f, 2.95f), new Color(1.0f, 0.18f, 0.06f), false);
            AddSignText(fire, "FireSideL", "COUNTY FIRE RESCUE  •  999", new Vector3(-1.28f, 2.28f, -1.15f), new Vector2(4.6f, 0.45f), 2.1f, Color.white, Quaternion.Euler(0f, 90f, 0f));
            AddSignText(fire, "FireSideR", "COUNTY FIRE RESCUE  •  999", new Vector3( 1.28f, 2.28f, -1.15f), new Vector2(4.6f, 0.45f), 2.1f, Color.white, Quaternion.Euler(0f, -90f, 0f));

            // 5. ORANGE TRAFFIC CONES + FLASHING "ACCIDENT AHEAD — USE BYPASS" SIGN directing traffic cleanly onto bypass!
            float[] coneZs = { -28f, -22f, -16f, -11f, -5f, 16f, 22f, 28f };
            for (int c = 0; c < coneZs.Length; c++)
            {
                float cz = coneZs[c];
                float cx = cz < -8f ? Mathf.Lerp(-5.4f, -2.4f, Mathf.InverseLerp(-28f, -11f, cz))
                         : (cz > 14f ? Mathf.Lerp(-2.6f, -5.4f, Mathf.InverseLerp(16f, 28f, cz)) : -3.4f);
                var cone = new GameObject($"RescueCone_{c}").transform;
                cone.SetParent(root, false);
                cone.localPosition = new Vector3(cx, 0f, cz);
                AddBox(cone, "Base", new Vector3(0f, 0.06f, 0f), new Vector3(0.46f, 0.12f, 0.46f), matDarkMetal, false);
                AddBox(cone, "Body", new Vector3(0f, 0.42f, 0f), new Vector3(0.28f, 0.68f, 0.28f), matConeOrg, false);
                AddBox(cone, "Band", new Vector3(0f, 0.48f, 0f), new Vector3(0.30f, 0.16f, 0.30f), matWhiteRef, false);
            }

            // Flashing Bypass Direction Board
            var sign = new GameObject("AccidentBypassSign").transform;
            sign.SetParent(root, false);
            sign.localPosition = new Vector3(-2.6f, 0f, -31f);
            AddBox(sign, "PostL", new Vector3(-1.1f, 1.35f, 0f), new Vector3(0.12f, 2.7f, 0.12f), matDarkMetal, false);
            AddBox(sign, "PostR", new Vector3( 1.1f, 1.35f, 0f), new Vector3(0.12f, 2.7f, 0.12f), matDarkMetal, false);
            AddBox(sign, "Board", new Vector3(0f, 2.15f, 0f), new Vector3(3.15f, 1.18f, 0.12f), matConeOrg, true);
            AddSignText(sign, "Txt", "◄◄ ACCIDENT AHEAD\nPOLICE & FIRE RESCUE\nUSE LEFT BYPASS", new Vector3(0f, 2.15f, -0.09f), new Vector2(2.95f, 1.08f), 2.15f, Color.white, Quaternion.identity);
            var signFlash = AddBox(sign, "SignBeacon", new Vector3(0f, 2.86f, 0f), new Vector3(0.42f, 0.20f, 0.20f), matAmberLed, false).GetComponent<Renderer>();
            beaconRenderers.Add((signFlash, true, 2));

            // 6. REAL 3D EMERGENCY RESCUERS (Traffic Officer directing bypass + Firefighters at wreck!)
            SpawnRescuerHuman(root, "TrafficOfficer_Bypass", new Vector3(-4.6f, 0f, -18.5f), 175f, waving: true, seed: 1);
            SpawnRescuerHuman(root, "Firefighter_Rescue1",   new Vector3(-0.9f, 0f,  4.8f),  70f, waving: false, seed: 3);
            SpawnRescuerHuman(root, "Firefighter_Rescue2",   new Vector3( 3.1f, 0f,  5.5f), -110f, waving: false, seed: 5);
            SpawnRescuerHuman(root, "PoliceOfficer_Scene",   new Vector3(-2.2f, 0f, -4.5f),  40f, waving: true, seed: 2);
        }

        private void BuildBypassSurface(Transform root, Material matBypass)
        {
            // Series of smooth sloped compacted-murram bypass pads curving gently left around the wreck & back onto tarmac!
            const int segs = 12;
            for (int i = 0; i < segs; i++)
            {
                float t0 = (float)i / segs;
                float t1 = (float)(i + 1) / segs;
                float z0 = Mathf.Lerp(-58f, 58f, t0);
                float z1 = Mathf.Lerp(-58f, 58f, t1);
                float zm = (z0 + z1) * 0.5f;
                float u = Mathf.Clamp01(1f - Mathf.Abs(zm) / 58f);
                float smooth = u * u * (3f - 2f * u);
                float xm = ActiveBypassSideSign * (3.6f + smooth * 6.4f);

                Vector3 worldPt = root.TransformPoint(new Vector3(xm, 0f, zm));
                float groundY = KenyaNetworkData.GetElevationAt(worldPt.x, worldPt.z);
                float localY = groundY - root.position.y + 0.03f;

                var pad = AddBox(root, $"TempBypassPad_{i}", new Vector3(xm, localY - 0.14f, zm), new Vector3(6.8f, 0.30f, (116f / segs) + 1.4f), matBypass, withCol: true);
                float zNext = zm + 4f;
                float uNext = Mathf.Clamp01(1f - Mathf.Abs(zNext) / 58f);
                float xNext = ActiveBypassSideSign * (3.6f + (uNext * uNext * (3f - 2f * uNext)) * 6.4f);
                float yaw = Mathf.Atan2(xNext - xm, 4f) * Mathf.Rad2Deg;
                pad.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }

        private void SpawnRescuerHuman(Transform root, string label, Vector3 localPos, float localYaw, bool waving, int seed)
        {
            Vector3 wp = root.TransformPoint(localPos);
            wp.y = KenyaNetworkData.GetElevationAt(wp.x, wp.z) + 0.04f;
            var prefab = Resources.Load<GameObject>($"RealHumans/Kenya_Pax_Walking_{seed % 8}")
                      ?? Resources.Load<GameObject>("RealHumans/Kenya_Player_Driver_Rigged");
            if (prefab == null) return;

            var holder = new GameObject(label);
            holder.transform.SetParent(root, true);
            holder.transform.position = wp;
            holder.transform.rotation = root.rotation * Quaternion.Euler(0f, localYaw, 0f);

            var inst = Instantiate(prefab, holder.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one * 0.96f;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Destroy(c);

            var ped = holder.AddComponent<KenyaPedestrianAI>();
            ped.mode = KenyaPedestrianAI.BehaviorMode.BusStageWaiter;
            ped.useSkeletalRig = true;
            ped.bodyPivot = inst.transform;
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "Torso": ped.torsoBone = t; break;
                    case "Head": ped.headBone = t; break;
                    case "UpperArm.L": ped.leftArm = t; break;
                    case "LowerArm.L": ped.leftForeArm = t; break;
                    case "UpperArm.R": ped.rightArm = t; break;
                    case "LowerArm.R": ped.rightForeArm = t; break;
                    case "UpperLeg.L": ped.leftLeg = t; break;
                    case "LowerLeg.L": ped.leftLowerLeg = t; break;
                    case "UpperLeg.R": ped.rightLeg = t; break;
                    case "LowerLeg.R": ped.rightLowerLeg = t; break;
                }
            }
            ped.SetLoaderState(active: true, walking: false, carrying: false, raiseHandAllClear: waving);
        }

        private void BuildAccidentSmoke(Transform parent, Vector3 localPos)
        {
            var go = new GameObject("AccidentEngineSmoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.75f, 1.95f);
            main.startColor = new Color(0.55f, 0.56f, 0.58f, 0.36f);
            main.maxParticles = 38;
            var em = ps.emission;
            em.rateOverTime = 10f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 22f;
            sh.radius = 0.30f;

            // Soft circular radial-alpha smoke puff texture + Transparent URP Particles material (NEVER black squares!)
            const int sz = 32;
            var puffTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x + 0.5f) / sz * 2f - 1f;
                    float dy = (y + 0.5f) / sz * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * 0.65f;
                    puffTex.SetPixel(x, y, new Color(0.68f, 0.69f, 0.72f, a));
                }
            }
            puffTex.Apply();

            var psr = go.GetComponent<ParticleSystemRenderer>();
            Shader pSh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (pSh != null && psr != null)
            {
                var m = new Material(pSh);
                m.SetTexture("_BaseMap", puffTex);
                m.mainTexture = puffTex;
                m.SetColor("_BaseColor", new Color(0.58f, 0.60f, 0.64f, 0.42f));
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                psr.sharedMaterial = m;
            }
        }

        private void AnimateEmergencyBeacons()
        {
            bool phaseA = Mathf.Sin(Time.time * 13.5f) > 0f;
            for (int i = 0; i < beaconRenderers.Count; i++)
            {
                var b = beaconRenderers[i];
                if (b.rend == null) continue;
                bool lit = b.isBlue ? phaseA : !phaseA;
                Color col = b.group == 2
                    ? (lit ? new Color(6.5f, 3.8f, 0.12f) : Color.black)
                    : (b.isBlue
                        ? (lit ? new Color(0.35f, 1.8f, 7.5f) : Color.black)
                        : (lit ? new Color(7.5f, 0.35f, 0.18f) : Color.black));
                b.rend.GetPropertyBlock(beaconMpb);
                beaconMpb.SetColor(EmissionColorId, col);
                b.rend.SetPropertyBlock(beaconMpb);
            }
            for (int i = 0; i < beaconLights.Count; i++)
            {
                var bl = beaconLights[i];
                if (bl.light == null) continue;
                bool lit = bl.isBlue ? phaseA : !phaseA;
                bl.light.enabled = lit;
                bl.light.intensity = lit ? 9.5f : 0f;
            }
        }

        private void ClearActiveIncident(bool recordCleared)
        {
            if (recordCleared && activeIncidentRoot != null)
            {
                clearedZonesXZ.Add(new Vector2(ActiveIncidentCenter.x, ActiveIncidentCenter.z));
                if (clearedZonesXZ.Count > 24) clearedZonesXZ.RemoveAt(0);
            }
            beaconRenderers.Clear();
            beaconLights.Clear();
            if (activeIncidentRoot != null)
            {
                Destroy(activeIncidentRoot);
                activeIncidentRoot = null;
            }
        }

        private bool WasRecentlyCleared(Vector2 xz, float minDist)
        {
            for (int i = 0; i < clearedZonesXZ.Count; i++)
                if (Vector2.Distance(clearedZonesXZ[i], xz) < minDist) return true;
            return false;
        }

        private static bool IsTooCloseToAnyHub(Vector2 xz, float minDist)
        {
            var hubs = KenyaNetworkData.Hubs;
            for (int i = 0; i < hubs.Length; i++)
                if (Vector2.Distance(hubs[i].xz, xz) < minDist) return true;
            return false;
        }

        private void AddBeaconLight(Transform parent, Vector3 localPos, Color col, bool isBlue)
        {
            var go = new GameObject(isBlue ? "BeaconLightBlue" : "BeaconLightRed");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.range = 16f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            beaconLights.Add((l, isBlue));
        }

        private static void AddEmergencyWheels(Transform parent, float halfX, float frontZ, float rearZ, float rad, Material matTire, Material matRim)
        {
            float[] zs = { frontZ, rearZ };
            for (int a = 0; a < 2; a++)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    w.name = $"Wheel_{a}_{s}";
                    w.transform.SetParent(parent, false);
                    w.transform.localPosition = new Vector3(s * halfX, rad, zs[a]);
                    w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    w.transform.localScale = new Vector3(rad * 2f, 0.16f, rad * 2f);
                    w.GetComponent<Renderer>().sharedMaterial = matTire;
                    Destroy(w.GetComponent<Collider>());
                }
            }
        }

        private static GameObject AddBox(Transform parent, string nm, Vector3 localPos, Vector3 scale, Material mat, bool withCol)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = nm;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!withCol) Destroy(go.GetComponent<Collider>());
            return go;
        }

        private static void AddSignText(Transform parent, string nm, string txt, Vector3 localPos, Vector2 size, float fontSize, Color col, Quaternion localRot)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = txt;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = col;
            tmp.rectTransform.sizeDelta = size;
        }

        private static Material MakeMat(Shader sh, Color baseCol, float smooth, float metal, Color? emission = null)
        {
            var m = new Material(sh);
            m.SetColor("_BaseColor", baseCol);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            return m;
        }
    }
}
