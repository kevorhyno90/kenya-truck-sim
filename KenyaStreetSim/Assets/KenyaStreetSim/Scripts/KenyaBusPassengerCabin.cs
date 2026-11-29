using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KenyaStreetSim
{
    /// <summary>
    /// Real 3D Anatomical Kenyan Passengers, Uniformed Bus Driver & Makanga Conductor inside every Coach & Matatu!
    /// - Uses real sculpted/posed anatomical 3D human meshes loaded from Resources/RealHumans/ (ZERO primitive cubes/spheres!).
    /// - Seats up to 44 real Kenyan commuters inside Coaches and 14 inside the Migori Matatu, syncing live with
    ///   BusStageZone boarding & alighting!
    /// - Seats a real 3D Uniformed Kenyan Coach Captain gripping the steering wheel (auto-hides in 1st-person Cockpit
    ///   so he never blocks your view, visible in Chase, Showcase, Cabin, Garage & Walk-Around cameras!).
    /// - Places a real 3D Kenyan Makanga Conductor near the front stairwell welcoming commuters aboard.
    /// - Properly upgrades opaque dark bus windows to crystal-tinted URP transparent glass WITHOUT breaking multi-material
    ///   meshes or ever producing magenta/missing shaders across Play Mode reloads!
    /// - Supports BUSSID Cabin Mood Lighting ([I] key) and Garage Window Tint levels!
    /// </summary>
    public class KenyaBusPassengerCabin : MonoBehaviour
    {
        public int MaxSeatCapacity { get; private set; } = 44;
        public int CurrentOnboardCount { get; private set; }
        public int EmptySeatCount => Mathf.Max(0, MaxSeatCapacity - CurrentOnboardCount);
        public int CabinLightMode { get; private set; } // 0 = Auto (Dusk/Night), 1 = Warm Executive, 2 = Cool Blue, 3 = Nganya Party
        public int WindowTintLevel { get; private set; } // 0 = Crystal Clear, 1 = Executive Smoke, 2 = VIP Dark

        private struct SeatedPassenger
        {
            public Transform root;
            public Vector3 baseLocalPos;
            public Quaternion baseLocalRot;
            public float phase;
            public float swayAmp;
        }

        private KenyaStreetVehicle vehicle;
        private readonly List<SeatedPassenger> seats = new List<SeatedPassenger>(56);
        private readonly List<int> passengerDestSteps = new List<int>(56);
        private Transform cabinRoot;
        private GameObject driverModelObj;
        private GameObject conductorModelObj;
        private Light interiorDomeLight;
        private Light interiorRearLight;
        private readonly List<(Renderer rend, int matSlot)> vehicleWindowSlots = new List<(Renderer, int)>();
        private Material instanceCrystalGlassMat;
        private bool built;

        private static GameObject[] cachedPaxPrefabs;
        private static GameObject[] cachedWalkingPaxPrefabs;
        private static GameObject cachedDriverPrefab;
        private static GameObject cachedConductorPrefab;

        private void Awake()
        {
            vehicle = GetComponent<KenyaStreetVehicle>();
            if (vehicle != null && vehicle.jobRole == KenyaStreetVehicle.VehicleJobRole.BusPassenger)
            {
                MaxSeatCapacity = vehicle.isCoach ? 44 : 14;
            }
            else
            {
                MaxSeatCapacity = 0;
            }
        }

        private void Start()
        {
            if (vehicle == null)
            {
                enabled = false;
                return;
            }

            LoadRealHumanPrefabs();
            MakeSideWindowsSeeThrough();
            BuildDriverAndCabin();

            if (vehicle.jobRole == KenyaStreetVehicle.VehicleJobRole.BusPassenger)
            {
                int initialLoad = vehicle.isCoach ? 16 : 6;
                SetOnboardCount(initialLoad);

                if (StreetGameLoop.Instance != null)
                {
                    StreetGameLoop.Instance.OnStageBoarded += HandleStageBoarded;
                    StreetGameLoop.Instance.OnStateChanged += HandleRunStateChanged;
                }
            }
        }

        private void OnDestroy()
        {
            if (StreetGameLoop.Instance != null)
            {
                StreetGameLoop.Instance.OnStageBoarded -= HandleStageBoarded;
                StreetGameLoop.Instance.OnStateChanged -= HandleRunStateChanged;
            }
            if (instanceCrystalGlassMat != null)
            {
                Destroy(instanceCrystalGlassMat);
            }
        }

        private void HandleRunStateChanged(StreetGameLoop.RunState state)
        {
            if (state == StreetGameLoop.RunState.Running && vehicle != null && vehicle.jobRole == KenyaStreetVehicle.VehicleJobRole.BusPassenger)
            {
                int initialLoad = vehicle.isCoach ? 22 : 8;
                SetOnboardCount(initialLoad);
                int totalSteps = StreetGameLoop.Instance != null ? StreetGameLoop.Instance.ActiveRouteStageCount : 5;
                InitializeManifestForRoute(0, totalSteps);
            }
        }

        private void HandleStageBoarded(BusStageZone stage)
        {
            if (StreetGameLoop.Instance == null || StreetGameLoop.Instance.ActiveVehicle != vehicle) return;
            if (stage == null || vehicle.jobRole != KenyaStreetVehicle.VehicleJobRole.BusPassenger) return;
            // BusStageZone already performed realistic Alighting + Boarding strictly capped <= MaxSeatCapacity!
            SetOnboardCount(Mathf.Clamp(CurrentOnboardCount, 0, MaxSeatCapacity));
        }

        /// <summary>Assigns authentic Kenyan drop-off stations across the active route for all currently seated passengers.</summary>
        public void InitializeManifestForRoute(int currentStep, int totalSteps)
        {
            passengerDestSteps.Clear();
            int lastStep = Mathf.Max(currentStep + 1, totalSteps - 1);
            for (int i = 0; i < CurrentOnboardCount; i++)
            {
                // Distribute stops realistically: ~35% go all the way to the final town, rest alight at intermediate towns!
                int dest = (i % 3 == 0 || lastStep <= currentStep + 1)
                    ? lastStep
                    : Random.Range(currentStep + 1, lastStep + 1);
                passengerDestSteps.Add(dest);
            }
        }

        /// <summary>Returns exact number of onboard passengers whose ticket destination is this station (or earlier).</summary>
        public int CountPassengersAlightingAtStep(int stepIndex, int totalSteps)
        {
            if (stepIndex >= totalSteps - 1) return CurrentOnboardCount; // Final terminal: everyone gets off!
            SyncManifestLength(stepIndex, totalSteps);
            int cnt = 0;
            for (int i = 0; i < passengerDestSteps.Count; i++)
            {
                if (passengerDestSteps[i] <= stepIndex) cnt++;
            }
            return Mathf.Clamp(cnt, 0, CurrentOnboardCount);
        }

        /// <summary>Removes passenger tickets that alighted at this step so remaining riders keep their later destinations.</summary>
        public void ConsumeAlightingTicketsForStep(int stepIndex, int totalSteps)
        {
            if (stepIndex >= totalSteps - 1)
            {
                passengerDestSteps.Clear();
                return;
            }
            for (int i = passengerDestSteps.Count - 1; i >= 0; i--)
            {
                if (passengerDestSteps[i] <= stepIndex) passengerDestSteps.RemoveAt(i);
            }
        }

        /// <summary>Assigns realistic future drop-off stops for passengers who just boarded into empty seats.</summary>
        public void AddBoardedPassengerTickets(int boardedCount, int currentStep, int totalSteps)
        {
            int lastStep = Mathf.Max(currentStep + 1, totalSteps - 1);
            for (int i = 0; i < boardedCount; i++)
            {
                int dest = (lastStep <= currentStep + 1 || (i % 2 == 0))
                    ? lastStep
                    : Random.Range(currentStep + 1, lastStep + 1);
                passengerDestSteps.Add(dest);
            }
            while (passengerDestSteps.Count > CurrentOnboardCount)
                passengerDestSteps.RemoveAt(passengerDestSteps.Count - 1);
        }

        private void SyncManifestLength(int currentStep, int totalSteps)
        {
            int lastStep = Mathf.Max(currentStep + 1, totalSteps - 1);
            while (passengerDestSteps.Count < CurrentOnboardCount)
            {
                int dest = (lastStep <= currentStep + 1) ? lastStep : Random.Range(currentStep + 1, lastStep + 1);
                passengerDestSteps.Add(dest);
            }
            while (passengerDestSteps.Count > CurrentOnboardCount)
                passengerDestSteps.RemoveAt(passengerDestSteps.Count - 1);
        }

        /// <summary>Spawns a real 3D UPRIGHT RIGGED Kenyan walking passenger (for Alighting, Boarding & 20s Highway Hotel dining!).</summary>
        public Transform SpawnStandingRealPassenger(Vector3 worldPos, int seed)
        {
            LoadRealHumanPrefabs();
            var pool = (cachedWalkingPaxPrefabs != null && cachedWalkingPaxPrefabs.Length > 0)
                ? cachedWalkingPaxPrefabs
                : cachedPaxPrefabs;
            if (pool == null || pool.Length == 0) return null;
            var prefab = pool[Mathf.Abs(seed) % pool.Length];
            if (prefab == null) return null;

            var rootGo = new GameObject($"KenyaTraveler_{seed}");
            rootGo.transform.position = worldPos;
            rootGo.transform.rotation = Quaternion.identity;

            var modelGo = Instantiate(prefab, rootGo.transform);
            modelGo.name = "RiggedHumanModel";
            modelGo.transform.localPosition = Vector3.zero;
            modelGo.transform.localRotation = Quaternion.identity;
            modelGo.transform.localScale = Vector3.one * (0.94f + (Mathf.Abs(seed) % 3) * 0.03f);
            DisableShadowsAndColliders(modelGo);

            // Wire upright skeletal bones cleanly into KenyaPedestrianAI so arms hang naturally & legs stride while walking!
            var ped = rootGo.AddComponent<KenyaPedestrianAI>();
            ped.mode = KenyaPedestrianAI.BehaviorMode.BusStageWaiter;
            ped.useSkeletalRig = true;
            ped.bodyPivot = modelGo.transform;
            foreach (var t in modelGo.GetComponentsInChildren<Transform>(true))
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
            ped.SetLoaderState(active: true, walking: false, carrying: false, raiseHandAllClear: false);
            return rootGo.transform;
        }

        /// <summary>Spawns a real 3D UPRIGHT walking passenger stepping off the open bus stairs onto the Bus Station platform!</summary>
        public void SpawnTemporaryWalkingCommuter(Vector3 startWorld, Vector3 destWorld, bool destroyAtDest = true)
        {
            var tr = SpawnStandingRealPassenger(startWorld, Random.Range(1, 999));
            if (tr == null) return;
            StartCoroutine(WalkAndFinishRoutine(tr, destWorld, destroyAtDest));
        }

        private System.Collections.IEnumerator WalkAndFinishRoutine(Transform tr, Vector3 dest, bool destroyAtDest)
        {
            var ped = tr != null ? tr.GetComponent<KenyaPedestrianAI>() : null;
            if (ped != null) ped.SetLoaderState(active: true, walking: true, carrying: false, raiseHandAllClear: false);
            float t = 0f;
            while (tr != null && t < 6.0f)
            {
                t += Time.deltaTime;
                Vector3 cur = tr.position;
                Vector3 delta = dest - cur;
                delta.y = 0f;
                if (delta.sqrMagnitude < 0.16f) break;
                Vector3 next = Vector3.MoveTowards(cur, dest, Time.deltaTime * 1.95f);
                next.y = KenyaNetworkData.GetElevationAt(next.x, next.z) + 0.08f;
                tr.position = next;
                tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(delta.normalized, Vector3.up), Time.deltaTime * 9f);
                yield return null;
            }
            if (ped != null) ped.SetLoaderState(active: true, walking: false, carrying: false, raiseHandAllClear: false);
            if (tr != null && destroyAtDest) Destroy(tr.gameObject);
        }

        public void IncrementOnboardOne()
        {
            if (seats.Count == 0) return;
            SetOnboardCount(Mathf.Min(seats.Count, CurrentOnboardCount + 1));
        }

        public void DecrementOnboardOne()
        {
            if (seats.Count == 0) return;
            SetOnboardCount(Mathf.Max(0, CurrentOnboardCount - 1));
        }

        public void SetOnboardCount(int count)
        {
            CurrentOnboardCount = Mathf.Clamp(count, 0, seats.Count);
            for (int i = 0; i < seats.Count; i++)
            {
                if (seats[i].root != null)
                {
                    seats[i].root.gameObject.SetActive(i < CurrentOnboardCount);
                }
            }
        }

        public void CycleCabinLightMode(bool showToast = true)
        {
            CabinLightMode = (CabinLightMode + 1) % 4;
            ApplyCabinLighting(force: true);
            KenyaStreetAudio.Instance?.PlayUiClick();
            if (showToast && StreetGameLoop.Instance?.hud != null)
            {
                string lbl = CabinLightMode switch
                {
                    1 => "WARM EXECUTIVE CABIN LED",
                    2 => "COOL OCEAN VIP CABIN LED",
                    3 => "NAIROBI NGANYA PARTY LED",
                    _ => "AUTO DUSK/NIGHT CABIN LIGHT"
                };
                StreetGameLoop.Instance.hud.ShowToast($"CABIN LIGHTS [I]: {lbl}");
            }
        }

        public void SetWindowTintLevel(int level)
        {
            WindowTintLevel = Mathf.Clamp(level, 0, 2);
            if (instanceCrystalGlassMat != null)
            {
                Color c = WindowTintLevel switch
                {
                    0 => new Color(0.14f, 0.22f, 0.28f, 0.20f),
                    1 => new Color(0.08f, 0.14f, 0.19f, 0.38f),
                    _ => new Color(0.03f, 0.05f, 0.08f, 0.58f)
                };
                instanceCrystalGlassMat.SetColor("_BaseColor", c);
            }
        }

        public void SetDriverVisible(bool visible)
        {
            if (driverModelObj != null && driverModelObj.activeSelf != visible)
            {
                driverModelObj.SetActive(visible);
            }
        }

        private void Update()
        {
            if (!built || vehicle == null) return;

            var loop = StreetGameLoop.Instance;
            bool isActive = loop != null && loop.ActiveVehicle == vehicle;

            // Hide seated 3D driver ONLY when in 1st-person Driver Cockpit camera or during BUSSID Walk-Around Mode!
            if (driverModelObj != null)
            {
                bool inFirstPersonCockpit = isActive && loop.streetCamera != null &&
                    loop.streetCamera.CurrentMode == KenyaStreetCamera.CameraMode.CockpitRHD;
                bool driverOutside = isActive && KenyaDriverWalkAround.Instance != null && KenyaDriverWalkAround.Instance.IsWalkingOutside;
                bool wantDriver = !inFirstPersonCockpit && !driverOutside;
                if (driverModelObj.activeSelf != wantDriver)
                {
                    driverModelObj.SetActive(wantDriver);
                }
            }

            if (isActive && loop.State == StreetGameLoop.RunState.Running && WasCabinLightKeyPressed())
            {
                CycleCabinLightMode(showToast: true);
            }

            ApplyCabinLighting(force: false);

            if (CurrentOnboardCount <= 0 || seats.Count == 0) return;

            // Gentle organic bus-ride sway proportional to speed & cornering!
            float speedFactor = Mathf.Clamp01(vehicle.SpeedKmh / 65f);
            float steerLean = -vehicle.SteerInput * 0.038f * speedFactor;
            float rollDeg = vehicle.SteerInput * 4.5f * speedFactor;
            float t = Time.time;

            for (int i = 0; i < CurrentOnboardCount && i < seats.Count; i++)
            {
                var p = seats[i];
                if (p.root == null) continue;
                float bob = Mathf.Sin(t * (2.4f + p.swayAmp) + p.phase) * (0.008f + 0.014f * speedFactor);
                p.root.localPosition = p.baseLocalPos + new Vector3(steerLean, bob, 0f);
                p.root.localRotation = p.baseLocalRot * Quaternion.Euler(0f, Mathf.Sin(t * 0.65f + p.phase) * 3.5f, rollDeg);
            }
        }

        private void ApplyCabinLighting(bool force)
        {
            if (interiorDomeLight == null) return;
            bool activeBus = StreetGameLoop.Instance != null && StreetGameLoop.Instance.ActiveVehicle == vehicle;
            bool duskOrNight = KenyaTimeOfDay.Instance != null && KenyaTimeOfDay.Instance.CurrentPreset != KenyaTimeOfDay.TimePreset.Day;
            var camRig = StreetGameLoop.Instance != null ? StreetGameLoop.Instance.streetCamera : null;
            bool insideCabinCam = camRig != null && camRig.CurrentMode == KenyaStreetCamera.CameraMode.PassengerCabin;

            bool on = activeBus && (CabinLightMode > 0 || duskOrNight || insideCabinCam);
            interiorDomeLight.enabled = on;
            if (interiorRearLight != null) interiorRearLight.enabled = on;
            if (!on) return;

            Color col;
            float intensity;
            if (CabinLightMode == 3)
            {
                // Vibrant Kenyan Nganya / BUSSID animated party mood LEDs!
                float h = Mathf.Repeat(Time.time * 0.22f, 1f);
                col = Color.HSVToRGB(h, 0.78f, 1.0f);
                intensity = 4.2f;
            }
            else if (CabinLightMode == 2)
            {
                col = new Color(0.28f, 0.72f, 1.0f);
                intensity = 3.8f;
            }
            else
            {
                col = new Color(1.0f, 0.91f, 0.76f);
                intensity = CabinLightMode == 1 ? 4.0f : (duskOrNight ? 3.2f : 2.6f);
            }
            interiorDomeLight.color = col;
            interiorDomeLight.intensity = intensity;
            if (interiorRearLight != null)
            {
                interiorRearLight.color = CabinLightMode == 3 ? Color.HSVToRGB(Mathf.Repeat(Time.time * 0.22f + 0.4f, 1f), 0.78f, 1.0f) : col;
                interiorRearLight.intensity = intensity * 0.9f;
            }
        }

        private void MakeSideWindowsSeeThrough()
        {
            // ALWAYS create a fresh verified URP Lit transparent crystal glass material per vehicle
            // so Domain Reload Off NEVER leaves a destroyed/null (MAGENTA!) static Material!
            Shader lit = Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                      ?? Shader.Find("Sprites/Default");
            if (lit == null) return;

            instanceCrystalGlassMat = new Material(lit) { name = $"KenyaCoach_CrystalGlass_{name}" };
            instanceCrystalGlassMat.SetFloat("_Surface", 1f);
            instanceCrystalGlassMat.SetFloat("_Blend", 0f);
            instanceCrystalGlassMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            instanceCrystalGlassMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            instanceCrystalGlassMat.SetInt("_ZWrite", 0);
            instanceCrystalGlassMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            instanceCrystalGlassMat.DisableKeyword("_ALPHATEST_ON");
            instanceCrystalGlassMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            instanceCrystalGlassMat.SetOverrideTag("RenderType", "Transparent");
            instanceCrystalGlassMat.renderQueue = (int)RenderQueue.Transparent;
            instanceCrystalGlassMat.SetColor("_BaseColor", new Color(0.14f, 0.22f, 0.28f, 0.16f));
            instanceCrystalGlassMat.SetFloat("_Smoothness", 0.94f);
            instanceCrystalGlassMat.SetFloat("_Metallic", 0.10f);

            // Iterate EVERY material slot on EVERY renderer (NEVER clobber slot 0 on multi-material meshes!)
            vehicleWindowSlots.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string on = r.gameObject.name.ToLowerInvariant();
                if (on.Contains("mirror") || on.Contains("head") || on.Contains("fog") ||
                    on.Contains("tail") || on.Contains("brake") || on.Contains("light") ||
                    on.Contains("led") || on.Contains("wheel") || on.Contains("dash")) continue;

                bool isMarcopoloRealGlassObj = (r.gameObject.name == "Object_26" || r.gameObject.name == "Object_69");

                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                bool anyChanged = false;

                for (int mi = 0; mi < mats.Length; mi++)
                {
                    var m = mats[mi];
                    if (m == null || m.shader == null || m.shader.name.Contains("Error"))
                    {
                        // Repair any broken/pink shader slot automatically!
                        mats[mi] = instanceCrystalGlassMat;
                        vehicleWindowSlots.Add((r, mi));
                        anyChanged = true;
                        continue;
                    }

                    string mn = m.name.ToLowerInvariant();
                    if (mn.Contains("scaniacrystal") || mn.Contains("crystalwindshield")) continue;

                    bool isWindowGlass = isMarcopoloRealGlassObj ||
                                         mn.Contains("gl_glass") || mn.Contains("glass_panoramic") ||
                                         mn.Contains("glass_black") || mn.Contains("eut2.glass") ||
                                         mn.Contains("vidro") || mn.Contains("tintedglass") ||
                                         mn.Contains("alcoal3d.png.011_19") || mn.Contains("alcoal3d.png.011_30") ||
                                         (mn.Contains("glass") && !mn.Contains("cover") && !mn.Contains("fog") && !mn.Contains("light"));
                    if (!isWindowGlass) continue;

                    // Preserve already-clear URP transparent glass
                    if (m.shader.name == lit.name && m.HasProperty("_BaseColor") &&
                        m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f &&
                        m.GetColor("_BaseColor").a < 0.25f)
                    {
                        continue;
                    }

                    mats[mi] = instanceCrystalGlassMat;
                    vehicleWindowSlots.Add((r, mi));
                    anyChanged = true;
                }

                if (anyChanged)
                {
                    r.sharedMaterials = mats;
                    if (mats.Length == 1)
                    {
                        r.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }
        }

        private void BuildDriverAndCabin()
        {
            if (built) return;
            built = true;

            cabinRoot = new GameObject("RealKenyanCabinCrewAndPax").transform;
            cabinRoot.SetParent(transform, false);
            cabinRoot.localPosition = Vector3.zero;
            cabinRoot.localRotation = Quaternion.identity;

            // 1. REAL 3D UNIFORMED KENYAN BUS DRIVER seated cleanly behind the steering wheel!
            SpawnRealSeatedDriver();

            if (vehicle.jobRole != KenyaStreetVehicle.VehicleJobRole.BusPassenger)
            {
                return;
            }

            // 2. REAL 3D KENYAN MAKANGA CONDUCTOR welcoming passengers near front stairwell!
            if (vehicle.isCoach)
            {
                SpawnRealMakangaConductor();
            }

            // 3. REAL 3D ANATOMICAL SEATED KENYAN PASSENGERS (ZERO CUBE/SPHERE PRIMITIVES!)
            // Keep first 2 priority front seats (beside the driver visible through the front windshield!) at indices 0..1,
            // then sort remaining seats window-first front-to-back so seated passengers look full and crystal clear outside!
            var seatCoords = ComputeSeatPositions(out int priorityFrontCount);
            MaxSeatCapacity = seatCoords.Count;

            if (seatCoords.Count > priorityFrontCount)
            {
                var rest = seatCoords.GetRange(priorityFrontCount, seatCoords.Count - priorityFrontCount);
                rest.Sort((a, b) =>
                {
                    bool aWin = Mathf.Abs(a.x) > 0.62f;
                    bool bWin = Mathf.Abs(b.x) > 0.62f;
                    if (aWin != bWin) return aWin ? -1 : 1;
                    return b.z.CompareTo(a.z);
                });
                seatCoords.RemoveRange(priorityFrontCount, seatCoords.Count - priorityFrontCount);
                seatCoords.AddRange(rest);
            }

            int seed = Mathf.Abs(name.GetHashCode()) + 17;
            for (int i = 0; i < seatCoords.Count; i++)
            {
                var sp = CreateRealSeatedPassenger(cabinRoot, $"RealPax_{i:00}", seatCoords[i], seed + i * 31);
                if (sp.root != null) seats.Add(sp);
            }

            // 4. Dual Cabin Interior LED Lights (front + rear aisle) for sunset/night & BUSSID mood modes!
            interiorDomeLight = CreateCabinLight("CabinDomeLightFront", new Vector3(0f, vehicle.isCoach ? 2.82f : 2.08f, vehicle.isCoach ? 2.2f : 0.3f), vehicle.isCoach ? 9.5f : 5.2f);
            if (vehicle.isCoach)
            {
                interiorRearLight = CreateCabinLight("CabinDomeLightRear", new Vector3(0f, 2.82f, -2.8f), 9.5f);
            }
        }

        private Light CreateCabinLight(string lightName, Vector3 localPos, float range)
        {
            var lgo = new GameObject(lightName);
            lgo.transform.SetParent(cabinRoot, false);
            lgo.transform.localPosition = localPos;
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.88f, 0.68f);
            l.intensity = 2.8f;
            l.range = range;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        private void SpawnRealSeatedDriver()
        {
            if (cachedDriverPrefab == null) return;

            var bc = GetComponent<BoxCollider>();
            float hullFrontZ = bc != null ? (bc.center.z + bc.size.z * 0.5f) : (vehicle.isCoach ? 6.85f : 2.65f);

            // LOCK DRIVER EXACTLY INTO THE REAL DRIVER SEAT behind the bus's actual exterior-visible 3D steering wheel!
            // Ignore the hidden Cockpit-Only ETS2 overlay steering wheel (which sits high on the upper brow for 1st-person view).
            Transform sw = null;
            if (vehicle.steeringWheelVisual != null && !vehicle.steeringWheelVisual.name.Contains("SteeringWheelPivot"))
            {
                sw = vehicle.steeringWheelVisual;
            }
            if (sw == null)
            {
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    if (t == null) continue;
                    // Skip the cockpit-only overlay rig
                    if (IsInsideCockpitOnlyRig(t)) continue;
                    string tn = t.name;
                    if (tn == "Steering_Wheel" || tn == "ScaniaSteeringPivot" || tn.Contains("SteeringWheel_lp") || tn == "CoachSteerRim" || tn.Contains("SteeringWheel"))
                    {
                        sw = t;
                        break;
                    }
                }
            }

            Vector3 driverPos;
            bool isMarcopoloDD = name.IndexOf("Marcopolo", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isManCoach = name.IndexOf("MAN", System.StringComparison.OrdinalIgnoreCase) >= 0;

            if (isMarcopoloDD)
            {
                // Marcopolo Paradiso 1800 DD has a lower-deck cockpit! Seat Captain squarely behind the real lower-deck wheel!
                Vector3 swLocal = sw != null ? transform.InverseTransformPoint(sw.position) : new Vector3(-0.68f, 1.18f, 6.22f);
                driverPos = new Vector3(
                    Mathf.Clamp(swLocal.x, -0.82f, 0.82f),
                    Mathf.Clamp(swLocal.y - 0.44f, 0.68f, 1.05f),
                    Mathf.Clamp(swLocal.z - 0.46f, 5.20f, hullFrontZ - 0.95f));
            }
            else if (sw != null)
            {
                // Measure exact exterior steering wheel rim center in bus local space -> seat hips cleanly behind & below rim!
                Vector3 swLocal = transform.InverseTransformPoint(sw.position);
                driverPos = new Vector3(
                    Mathf.Clamp(swLocal.x, -0.92f, 0.92f),
                    Mathf.Clamp(swLocal.y - 0.48f, 1.05f, 2.05f),
                    Mathf.Min(swLocal.z - 0.46f, hullFrontZ - 1.05f));
            }
            else if (isManCoach)
            {
                driverPos = new Vector3(0.62f, 1.54f, hullFrontZ - 1.38f);
            }
            else
            {
                driverPos = new Vector3(0.66f, 1.56f, hullFrontZ - 1.42f);
            }

            driverModelObj = Instantiate(cachedDriverPrefab, cabinRoot);
            driverModelObj.name = "RealKenyanBusDriver";
            driverModelObj.transform.localPosition = driverPos;
            driverModelObj.transform.localRotation = Quaternion.identity;
            driverModelObj.transform.localScale = Vector3.one * 0.96f;
            DisableShadowsAndColliders(driverModelObj);

            // Soft natural cab face fill light right in front of the Captain so his authentic dark Kenyan skin
            // and crisp white captain uniform stay clearly visible behind the front windshield day & night!
            var faceLightGo = new GameObject("DriverCabFaceLight");
            faceLightGo.transform.SetParent(driverModelObj.transform, false);
            faceLightGo.transform.localPosition = new Vector3(0f, 0.88f, 0.68f);
            var fl = faceLightGo.AddComponent<Light>();
            fl.type = LightType.Point;
            fl.color = new Color(1.0f, 0.95f, 0.88f);
            fl.intensity = 0.60f;
            fl.range = 2.4f;
            fl.shadows = LightShadows.None;
        }

        private static bool IsInsideCockpitOnlyRig(Transform t)
        {
            var cur = t;
            while (cur != null)
            {
                if (cur.name == "Ets2PanoramicCockpitRig" || cur.name == "ModCockpitDashboardRig") return true;
                cur = cur.parent;
            }
            return false;
        }

        private void SpawnRealMakangaConductor()
        {
            if (cachedConductorPrefab == null) return;

            var bc = GetComponent<BoxCollider>();
            float hullFrontZ = bc != null ? (bc.center.z + bc.size.z * 0.5f) : 6.85f;
            float driverX = driverModelObj != null ? driverModelObj.transform.localPosition.x : 0.68f;
            float driverZ = driverModelObj != null ? driverModelObj.transform.localPosition.z : (hullFrontZ - 1.55f);
            float condSideX = driverX >= 0f ? -0.78f : 0.78f;
            float condY = driverModelObj != null ? Mathf.Max(0.95f, driverModelObj.transform.localPosition.y - 0.18f) : 1.15f;
            Vector3 condPos = new Vector3(condSideX, condY, Mathf.Min(driverZ - 1.10f, hullFrontZ - 2.35f));

            conductorModelObj = Instantiate(cachedConductorPrefab, cabinRoot);
            conductorModelObj.name = "RealKenyanMakangaConductor";
            conductorModelObj.transform.localPosition = condPos;
            conductorModelObj.transform.localRotation = Quaternion.Euler(0f, 165f, 0f);
            conductorModelObj.transform.localScale = Vector3.one * 0.90f;
            DisableShadowsAndColliders(conductorModelObj);
        }

        private List<Vector3> ComputeSeatPositions(out int priorityFrontCount)
        {
            var list = new List<Vector3>(56);
            priorityFrontCount = 0;

            bool isMarcopoloDD = name.IndexOf("Marcopolo", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool hasSeatMeshes = false;
            Vector3 sMin = new Vector3(999f, 999f, 999f);
            Vector3 sMax = new Vector3(-999f, -999f, -999f);

            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string nm = r.name.ToLowerInvariant();
                if (nm.Contains("coachseat") || nm.Contains("passengers_seat"))
                {
                    Vector3 c = transform.InverseTransformPoint(r.bounds.center);
                    sMin = Vector3.Min(sMin, c);
                    sMax = Vector3.Max(sMax, c);
                    hasSeatMeshes = true;
                }
            }

            if (vehicle.isCoach && isMarcopoloDD)
            {
                // PRIORITY #1: Occupy the 2 front lower-deck passenger chairs right beside the driver (visible through front windshield!)
                list.Add(new Vector3(0.40f, 0.72f, 5.42f));
                list.Add(new Vector3(0.86f, 0.72f, 5.42f));
                // PRIORITY #2: Front upper-deck panoramic window seats (immediately visible through upper front glass!)
                list.Add(new Vector3(-0.84f, 2.58f, 5.05f));
                list.Add(new Vector3(-0.38f, 2.58f, 5.05f));
                list.Add(new Vector3( 0.38f, 2.58f, 5.05f));
                list.Add(new Vector3( 0.84f, 2.58f, 5.05f));
                priorityFrontCount = list.Count;

                // Remaining 8 upper-deck rows (32 seats) + 3 lower-deck VIP lounge rows (6 seats) = 44 total real seats!
                for (int r = 1; r <= 8; r++)
                {
                    float z = Mathf.Lerp(4.05f, -4.65f, (r - 1f) / 7f);
                    list.Add(new Vector3(-0.86f, 2.58f, z));
                    list.Add(new Vector3(-0.40f, 2.58f, z));
                    list.Add(new Vector3( 0.40f, 2.58f, z));
                    list.Add(new Vector3( 0.86f, 2.58f, z));
                }
                for (int r = 0; r < 3; r++)
                {
                    float z = Mathf.Lerp(2.40f, -0.40f, r / 2f);
                    list.Add(new Vector3(-0.84f, 0.74f, z));
                    list.Add(new Vector3( 0.84f, 0.74f, z));
                }
            }
            else if (vehicle.isCoach)
            {
                float driverX = driverModelObj != null ? driverModelObj.transform.localPosition.x : 0.64f;
                float driverY = driverModelObj != null ? driverModelObj.transform.localPosition.y : 1.54f;
                float driverZ = driverModelObj != null ? driverModelObj.transform.localPosition.z : 5.2f;
                float oppSign = driverX >= 0f ? -1f : 1f;

                // PRIORITY #1: Occupy the visible front seats right beside the driver behind the front windshield!
                list.Add(new Vector3(oppSign * 0.44f, driverY, driverZ - 0.14f));
                list.Add(new Vector3(oppSign * 0.88f, driverY, driverZ - 0.14f));
                priorityFrontCount = list.Count;

                float zFront = hasSeatMeshes ? Mathf.Clamp(sMax.z - 0.18f, 2.6f, Mathf.Min(4.6f, driverZ - 1.05f)) : Mathf.Min(4.15f, driverZ - 1.05f);
                float zBack  = hasSeatMeshes ? Mathf.Clamp(sMin.z + 0.20f, -6.0f, -3.2f) : -4.8f;
                float seatY  = hasSeatMeshes ? Mathf.Clamp(sMin.y + 0.16f, 1.50f, 1.88f) : 1.66f;
                float xOuter = hasSeatMeshes ? Mathf.Clamp(Mathf.Max(Mathf.Abs(sMin.x), Mathf.Abs(sMax.x)), 0.80f, 0.98f) : 0.88f;
                float xInner = xOuter - 0.44f;

                int rows = 10;
                for (int r = 0; r < rows; r++)
                {
                    float frac = rows > 1 ? (float)r / (rows - 1) : 0f;
                    float z = Mathf.Lerp(zFront, zBack, frac);
                    list.Add(new Vector3(-xOuter, seatY, z));
                    list.Add(new Vector3(-xInner, seatY, z));
                    list.Add(new Vector3( xInner, seatY, z));
                    list.Add(new Vector3( xOuter, seatY, z));
                }
                // Extra rear pair to reach 44 executive seats!
                list.Add(new Vector3(-xInner, seatY, zBack - 0.72f));
                list.Add(new Vector3( xInner, seatY, zBack - 0.72f));
            }
            else
            {
                // Migori 14-Seater Matatu layout
                float seatY = 1.04f;
                float[] rowZs = { 0.85f, -0.10f, -1.05f, -2.00f };
                float[] rowXs3 = { -0.54f, 0.0f, 0.54f };
                float[] rowXs4 = { -0.62f, -0.21f, 0.21f, 0.62f };

                list.Add(new Vector3(-0.50f, seatY, 1.62f));
                list.Add(new Vector3(-0.08f, seatY, 1.62f));
                priorityFrontCount = 2;

                for (int r = 0; r < rowZs.Length; r++)
                {
                    float[] xs = (r == rowZs.Length - 1) ? rowXs4 : rowXs3;
                    if (r == 2)
                    {
                        list.Add(new Vector3(-0.54f, seatY, rowZs[r]));
                        list.Add(new Vector3( 0.54f, seatY, rowZs[r]));
                    }
                    else
                    {
                        for (int c = 0; c < xs.Length; c++)
                            list.Add(new Vector3(xs[c], seatY, rowZs[r]));
                    }
                }
            }

            return list;
        }

        private static SeatedPassenger CreateRealSeatedPassenger(Transform parent, string name, Vector3 seatPos, int seed)
        {
            if (cachedPaxPrefabs == null || cachedPaxPrefabs.Length == 0)
            {
                return default;
            }

            var prefab = cachedPaxPrefabs[Mathf.Abs(seed) % cachedPaxPrefabs.Length];
            if (prefab == null) return default;

            var inst = Instantiate(prefab, parent);
            inst.name = name;
            inst.transform.localPosition = seatPos;
            float yawVar = ((Mathf.Abs(seed * 17) % 14) - 7f);
            Quaternion baseRot = Quaternion.Euler(0f, yawVar, 0f);
            inst.transform.localRotation = baseRot;

            float scaleH = 0.94f + ((Mathf.Abs(seed * 19) % 100) / 100f) * 0.12f;
            inst.transform.localScale = new Vector3(0.96f, scaleH, 0.96f);
            DisableShadowsAndColliders(inst);

            return new SeatedPassenger
            {
                root = inst.transform,
                baseLocalPos = seatPos,
                baseLocalRot = baseRot,
                phase = (seed % 360) * Mathf.Deg2Rad,
                swayAmp = (seed % 7) * 0.15f
            };
        }

        private static void DisableShadowsAndColliders(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
            {
                Destroy(c);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
        }

        private static void LoadRealHumanPrefabs()
        {
            if (cachedPaxPrefabs == null || cachedPaxPrefabs.Length == 0 || cachedPaxPrefabs[0] == null)
            {
                var list = new List<GameObject>(8);
                for (int i = 0; i < 8; i++)
                {
                    var p = Resources.Load<GameObject>($"RealHumans/Kenya_Pax_Seated_{i}");
                    if (p != null) list.Add(p);
                }
                cachedPaxPrefabs = list.ToArray();
            }
            if (cachedWalkingPaxPrefabs == null || cachedWalkingPaxPrefabs.Length == 0 || cachedWalkingPaxPrefabs[0] == null)
            {
                var wList = new List<GameObject>(8);
                for (int i = 0; i < 8; i++)
                {
                    var p = Resources.Load<GameObject>($"RealHumans/Kenya_Pax_Walking_{i}");
                    if (p != null) wList.Add(p);
                }
                cachedWalkingPaxPrefabs = wList.ToArray();
            }
            if (cachedDriverPrefab == null)
            {
                cachedDriverPrefab = Resources.Load<GameObject>("RealHumans/Kenya_Driver_Seated");
            }
            if (cachedConductorPrefab == null)
            {
                cachedConductorPrefab = Resources.Load<GameObject>("RealHumans/Kenya_Conductor_Makanga");
            }
        }

        private static bool WasCabinLightKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.iKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.I);
#endif
        }
    }
}
