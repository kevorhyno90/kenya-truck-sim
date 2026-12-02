using System.Collections.Generic;
using KenyaStreetSim.RealWorld;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Live Nairobi National Park Southern Border Wildlife & Crossing Hazard Manager:
    /// - Spawns 18 real sculpted Kenyan Elephants, Giraffes & Zebras framing the golden savannah
    ///   and actively crossing the Southern Bypass & Park Main Gate corridor.
    /// - Emits live HUD Wildlife Crossing Hazard alerts when a coach approaches within 115 m.
    /// - Supports Horn [H] Safe-Clear Reaction (sounding horn speeds crossing herds safely off tarmac!).
    /// - Enforces non-wedging Wildlife Safety Collision Penalty (camera impact shake + emergency slow + warning).
    /// </summary>
    public sealed class NairobiWildlifeHazardManager : MonoBehaviour
    {
        public static NairobiWildlifeHazardManager Instance { get; private set; }

        public KenyaRealWorldAssetBank assetBank;
        public string ActiveHazardAlert { get; private set; } = "";
        public int ActiveCrossingCount => crossingAnimals.Count;
        public int TotalWildlifeCount => allAnimals.Count;

        private sealed class AnimalAgent
        {
            public Transform root;
            public Transform visualChild;
            public string species;
            public Vector3 pointA;
            public Vector3 pointB;
            public float baseSpeed;
            public float progress;
            public float dir = 1f;
            public float phase;
            public float pauseTimer;
            public float rushClearTimer;
            public bool isRoadCrosser;
            public float collisionCooldown;
        }

        private readonly List<AnimalAgent> allAnimals = new List<AnimalAgent>();
        private readonly List<AnimalAgent> crossingAnimals = new List<AnimalAgent>();
        private NairobiHubLayoutData layout;
        private float hornToastCooldown;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            layout = NairobiHubLayoutData.GetOrBuild();
            if (assetBank == null) assetBank = FindAnyObjectByType<KenyaRealWorldAssetBank>();
            if (assetBank == null) return;

            SpawnSavannahWildlife();
        }

        private void SpawnSavannahWildlife()
        {
            var herdRoot = new GameObject("NairobiNationalPark_LiveWildlife").transform;
            herdRoot.SetParent(transform, false);

            // 1) SIX ACTIVE WILDLIFE CROSSING HAZARDS ALONG SOUTHERN BYPASS / PARK MAIN GATE (Z ~ -1560)!
            //    Pairs of Elephants, Giraffes & Zebras stepping gracefully across the park-edge corridor
            SpawnAnimal(herdRoot, assetBank.wildlifeElephant, "ELEPHANT",
                new Vector3(-280f, 0f, -1594f), new Vector3(-280f, 0f, -1526f), 2.2f, 0.42f, true, 1.05f);
            SpawnAnimal(herdRoot, assetBank.wildlifeElephant, "ELEPHANT",
                new Vector3(-270f, 0f, -1596f), new Vector3(-270f, 0f, -1528f), 2.0f, 0.34f, true, 0.85f);

            SpawnAnimal(herdRoot, assetBank.wildlifeGiraffe, "GIRAFFE",
                new Vector3(-795f, 0f, -1594f), new Vector3(-795f, 0f, -1524f), 2.5f, 0.50f, true, 1.05f);
            SpawnAnimal(herdRoot, assetBank.wildlifeGiraffe, "GIRAFFE",
                new Vector3(-784f, 0f, -1594f), new Vector3(-784f, 0f, -1524f), 2.4f, 0.41f, true, 0.92f);

            SpawnAnimal(herdRoot, assetBank.wildlifeZebra, "ZEBRA",
                new Vector3(175f, 0f, -1586f), new Vector3(175f, 0f, -1518f), 3.1f, 0.46f, true, 1.08f);
            SpawnAnimal(herdRoot, assetBank.wildlifeZebra, "ZEBRA",
                new Vector3(186f, 0f, -1586f), new Vector3(186f, 0f, -1518f), 3.0f, 0.37f, true, 1.00f);

            // 2) TWELVE GRAZING SAVANNAH HERDS VISIBLE INSIDE NAIROBI NATIONAL PARK (Z in [-1630, -1930])!
            var rng = new System.Random(25499);
            Vector2[] herdCenters =
            {
                new Vector2(-420f, -1660f), new Vector2(-395f, -1675f), new Vector2(-370f, -1655f),
                new Vector2(-120f, -1720f), new Vector2(-95f,  -1735f), new Vector2(-65f,  -1710f),
                new Vector2(-650f, -1760f), new Vector2(-620f, -1785f), new Vector2(-980f, -1740f),
                new Vector2(260f,  -1740f), new Vector2(310f,  -1775f), new Vector2(540f,  -1820f)
            };
            for (int i = 0; i < herdCenters.Length; i++)
            {
                int pick = i % 3;
                GameObject prefab = pick == 0 ? assetBank.wildlifeZebra : (pick == 1 ? assetBank.wildlifeGiraffe : assetBank.wildlifeElephant);
                string species = pick == 0 ? "ZEBRA" : (pick == 1 ? "GIRAFFE" : "ELEPHANT");
                Vector2 c = herdCenters[i];
                Vector2 end = c + new Vector2(Mathf.Cos(i * 1.4f) * 42f, Mathf.Sin(i * 1.4f) * 28f);
                SpawnAnimal(herdRoot, prefab, species,
                    new Vector3(c.x, 0f, c.y), new Vector3(end.x, 0f, end.y),
                    1.3f + (float)rng.NextDouble() * 0.8f, (float)rng.NextDouble(), false, 0.92f + (float)rng.NextDouble() * 0.22f);
            }
        }

        private void SpawnAnimal(
            Transform parent, GameObject prefab, string species,
            Vector3 pA, Vector3 pB, float speed, float initProgress, bool isCrosser, float scale)
        {
            if (prefab == null) return;
            var root = new GameObject($"NairobiPark_{species}_{allAnimals.Count}");
            root.transform.SetParent(parent, false);
            var visual = Instantiate(prefab, root.transform);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            visual.transform.localScale = Vector3.one * scale;
            foreach (var c in visual.GetComponentsInChildren<Collider>(true)) Destroy(c);

            pA.y = layout.SampleTerrainHeight(pA.x, pA.z);
            pB.y = layout.SampleTerrainHeight(pB.x, pB.z);
            root.transform.position = Vector3.Lerp(pA, pB, initProgress);

            var agent = new AnimalAgent
            {
                root = root.transform,
                visualChild = visual.transform,
                species = species,
                pointA = pA,
                pointB = pB,
                baseSpeed = speed,
                progress = initProgress,
                dir = 1f,
                phase = allAnimals.Count * 1.37f,
                isRoadCrosser = isCrosser
            };
            allAnimals.Add(agent);
            if (isCrosser) crossingAnimals.Add(agent);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (hornToastCooldown > 0f) hornToastCooldown -= dt;

            var veh = KenyaRealWorldDriveController.ActiveVehicleStatic;
            Vector3 vehPos = veh != null ? veh.transform.position : new Vector3(0f, 999f, 0f);
            bool hornPressed = WasHornPressed();

            string nearestAlert = "";
            float nearestDist = 999f;
            bool clearedAnyWithHorn = false;

            for (int i = 0; i < allAnimals.Count; i++)
            {
                var a = allAnimals[i];
                if (a.root == null) continue;
                if (a.collisionCooldown > 0f) a.collisionCooldown -= dt;
                if (a.rushClearTimer > 0f) a.rushClearTimer -= dt;

                Vector3 curPos = a.root.position;
                float distToVeh = veh != null ? Vector2.Distance(new Vector2(vehPos.x, vehPos.z), new Vector2(curPos.x, curPos.z)) : 999f;

                if (a.isRoadCrosser && veh != null && Mathf.Abs(vehPos.y - curPos.y) < 4.5f)
                {
                    // Early warning alert when approaching an active wildlife crossing on Southern Bypass!
                    if (distToVeh < 118f && distToVeh < nearestDist)
                    {
                        nearestDist = distToVeh;
                        nearestAlert = $"WILDLIFE CROSSING AHEAD ({Mathf.RoundToInt(distToVeh)} m) — {a.species} ON SOUTHERN BYPASS • SLOW DOWN OR SOUND HORN [H]!";
                    }

                    // Horn [H] Safe-Clear Reaction: animal hurries smoothly off tarmac toward the nearest road edge!
                    if (hornPressed && distToVeh < 78f)
                    {
                        a.rushClearTimer = 4.5f;
                        a.pauseTimer = 0f;
                        a.dir = (a.progress < 0.5f) ? -1f : 1f;
                        clearedAnyWithHorn = true;
                    }

                    // Collision Safety Penalty (gentle air-brake + impact camera shake, never flips bus!)
                    if (distToVeh < 5.2f && veh.SpeedKmh > 18f && a.collisionCooldown <= 0f)
                    {
                        a.collisionCooldown = 4.0f;
                        a.rushClearTimer = 5.0f;
                        a.dir = (a.progress < 0.5f) ? -1f : 1f;
                        if (veh.Rb != null) veh.Rb.linearVelocity *= 0.42f;
                        KenyaRealWorldDriveController.ActiveCameraStatic?.TriggerImpactShake(0.85f);
                        KenyaRealWorldDriveController.ShowGlobalToast(
                            $"WILDLIFE SAFETY ALERT! BRAKE FOR NAIROBI NATIONAL PARK {a.species} — KWS SPEED LIMIT 50 KM/H!");
                    }
                }

                // Smooth walking & grazing locomotion
                bool walking = false;
                if (a.pauseTimer > 0f)
                {
                    a.pauseTimer -= dt;
                }
                else
                {
                    float speed = a.rushClearTimer > 0f ? a.baseSpeed * 2.85f : a.baseSpeed;
                    float len = Mathf.Max(4f, Vector3.Distance(a.pointA, a.pointB));
                    a.progress += (a.dir * speed / len) * dt;
                    if (a.progress >= 1f)
                    {
                        a.progress = 1f;
                        a.dir = -1f;
                        a.pauseTimer = a.isRoadCrosser ? 4.2f : 6.0f;
                    }
                    else if (a.progress <= 0f)
                    {
                        a.progress = 0f;
                        a.dir = 1f;
                        a.pauseTimer = a.isRoadCrosser ? 4.2f : 6.0f;
                    }
                    walking = true;
                }

                Vector3 nextPos = Vector3.Lerp(a.pointA, a.pointB, a.progress);
                nextPos.y = layout != null ? layout.SampleTerrainHeight(nextPos.x, nextPos.z) : 0f;
                // Keep flush on road tarmac if crossing Southern Bypass
                if (a.isRoadCrosser && a.progress > 0.25f && a.progress < 0.75f)
                    nextPos.y = Mathf.Max(nextPos.y, NairobiHubLayoutData.GroundRoadY);
                a.root.position = nextPos;

                // Distance-cull wildlife visuals > 620 m away (zero GPU cost in CBD/Westlands/Karura!)
                bool visible = distToVeh < 620f;
                if (a.root.gameObject.activeSelf != visible)
                    a.root.gameObject.SetActive(visible);

                if (visible)
                {
                    Vector3 moveDir = a.dir > 0f ? (a.pointB - a.pointA) : (a.pointA - a.pointB);
                    moveDir.y = 0f;
                    if (moveDir.sqrMagnitude > 0.01f)
                    {
                        a.root.rotation = Quaternion.Slerp(a.root.rotation, Quaternion.LookRotation(moveDir.normalized, Vector3.up), dt * 4.5f);
                    }

                    // Organic stride bob & gentle sway on sculpted Blender wildlife mesh
                    if (a.visualChild != null)
                    {
                        float freq = a.rushClearTimer > 0f ? 8.5f : 4.8f;
                        float bob = walking ? Mathf.Abs(Mathf.Sin(Time.time * freq + a.phase)) * 0.08f : 0f;
                        float sway = walking ? Mathf.Sin(Time.time * freq + a.phase) * 2.6f : 0f;
                        a.visualChild.localPosition = new Vector3(0f, bob, 0f);
                        a.visualChild.localRotation = Quaternion.Euler(0f, 180f, sway);
                    }
                }
            }

            ActiveHazardAlert = nearestAlert;

            if (clearedAnyWithHorn && hornToastCooldown <= 0f)
            {
                hornToastCooldown = 5.0f;
                KenyaRealWorldDriveController.ShowGlobalToast("WILDLIFE CLEARED SOUTHERN BYPASS SAFELY — ASANTE DRIVER!");
            }
        }

        private static bool WasHornPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.hKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.H);
#endif
        }
    }
}
