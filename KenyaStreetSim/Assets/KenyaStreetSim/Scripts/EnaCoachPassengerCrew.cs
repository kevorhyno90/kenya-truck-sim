using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Populates the 8K Blender ENA Coach Marcopolo G7 (KDL 166V) with real pre-posed Kenyan human models:
    /// - Uniformed Coach Captain (navy cap w/ gold braid &amp; tie) on Coach_Luxury_DriverSeat (auto-hidden in [1] Cockpit!)
    /// - 18-20 seated Kenyan passengers inside Coach_PassengerCabin_44Seats dressed in grounded matte Kenyan clothing,
    ///   gently swaying with the bus's speed &amp; air-ride suspension.
    /// Zero colliders, zero shadow casters, zero skinning overhead (static posed GLBs -> &lt; 0.1 ms!).
    /// </summary>
    public sealed class EnaCoachPassengerCrew : MonoBehaviour
    {
        public static EnaCoachPassengerCrew Instance { get; private set; }

        public EnaCoachG7RigController rig;
        public MarcopoloBusController bus;

        private GameObject crewRoot;
        private GameObject driverObj;
        private readonly List<(Transform tr, Vector3 basePos, Quaternion baseRot, float phase)> paxList = new();
        private bool driverHiddenForCockpit;
        private int visiblePaxCount;
        private GameObject loadedCargoRoot;

        public int MaxVisualPassengers => paxList.Count;
        public int VisiblePassengerCount => visiblePaxCount;

        private void Awake() { Instance = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public void SetVisiblePassengerCount(int count)
        {
            visiblePaxCount = Mathf.Clamp(count, 0, paxList.Count);
            for (int i = 0; i < paxList.Count; i++)
            {
                if (paxList[i].tr != null && paxList[i].tr.gameObject.activeSelf != (i < visiblePaxCount))
                    paxList[i].tr.gameObject.SetActive(i < visiblePaxCount);
            }
        }

        public void BoardOnePassenger() => SetVisiblePassengerCount(visiblePaxCount + 1);
        public void AlightOnePassenger() => SetVisiblePassengerCount(visiblePaxCount - 1);

        /// <summary>Adds a visible stowed suitcase or brown courier parcel inside the coach's open under-floor luggage bay!</summary>
        public void AddStowedCargoVisual(bool isParcel)
        {
            if (loadedCargoRoot == null)
            {
                loadedCargoRoot = new GameObject("StowedLuggageBayCargo");
                loadedCargoRoot.transform.SetParent(transform, false);
            }
            int idx = loadedCargoRoot.transform.childCount;
            if (idx >= 12) return;
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = isParcel ? $"StowedParcel_{idx}" : $"StowedSuitcase_{idx}";
            var colComp = box.GetComponent<Collider>();
            if (colComp != null) DestroyImmediate(colComp);
            box.transform.SetParent(loadedCargoRoot.transform, false);
            float col = (idx % 4) * 0.72f - 0.55f;
            float row = (idx / 4) * 0.44f;
            box.transform.localPosition = new Vector3(-0.88f + row, 0.76f + (idx % 2) * 0.08f, 1.35f + col);
            box.transform.localScale = isParcel ? new Vector3(0.50f, 0.40f, 0.46f) : new Vector3(0.46f, 0.58f, 0.34f);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            var m = new Material(lit);
            Color c = isParcel
                ? new Color(0.72f, 0.52f, 0.30f)
                : ((idx % 3 == 0) ? new Color(0.14f, 0.22f, 0.38f) : ((idx % 3 == 1) ? new Color(0.58f, 0.14f, 0.16f) : new Color(0.18f, 0.20f, 0.22f)));
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", isParcel ? 0.14f : 0.35f);
            var r = box.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Stows a recognizable regional 3D Kenyan parcel (bananas, clay pot, jiko, etc.) inside the open luggage bay!</summary>
        public void AddRegionalCargoVisual(KenyaRegionalParcelCatalog.CargoKind kind)
        {
            if (loadedCargoRoot == null)
            {
                loadedCargoRoot = new GameObject("StowedLuggageBayCargo");
                loadedCargoRoot.transform.SetParent(transform, false);
            }
            int idx = loadedCargoRoot.transform.childCount;
            if (idx >= 12) return;
            var prop = KenyaRegionalParcelCatalog.BuildCargoProp(kind, loadedCargoRoot.transform, $"Stowed_{kind}_{idx}", scale: 0.85f);
            float col = (idx % 4) * 0.72f - 0.55f;
            float row = (idx / 4) * 0.48f;
            prop.transform.localPosition = new Vector3(-0.92f + row, 0.56f, 1.35f + col);
            prop.transform.localRotation = Quaternion.Euler(0f, (idx * 37) % 360, 0f);
        }

        public int StowedCargoCount => loadedCargoRoot != null ? loadedCargoRoot.transform.childCount : 0;

        public void PopOneStowedCargoVisual()
        {
            if (loadedCargoRoot != null && loadedCargoRoot.transform.childCount > 0)
                Destroy(loadedCargoRoot.transform.GetChild(loadedCargoRoot.transform.childCount - 1).gameObject);
        }

        public void ClearStowedCargoVisuals()
        {
            if (loadedCargoRoot != null)
            {
                for (int i = loadedCargoRoot.transform.childCount - 1; i >= 0; i--)
                    Destroy(loadedCargoRoot.transform.GetChild(i).gameObject);
            }
        }

        // Grounded authentic everyday Kenyan clothing palette (matte cloth, zero neon cartoon gloss!)
        private static readonly Color[] RealisticKenyaOutfits =
        {
            new(0.14f, 0.20f, 0.30f), // Deep navy blazer
            new(0.24f, 0.25f, 0.27f), // Charcoal grey suit
            new(0.54f, 0.24f, 0.16f), // Warm terracotta / kitenge rust
            new(0.22f, 0.34f, 0.22f), // Olive / highland green jacket
            new(0.46f, 0.14f, 0.18f), // Deep maroon / burgundy shirt
            new(0.20f, 0.32f, 0.44f), // Classic faded denim blue
            new(0.80f, 0.77f, 0.71f), // Crisp off-white cotton shirt
            new(0.38f, 0.28f, 0.19f), // Warm khaki / safari brown
            new(0.68f, 0.48f, 0.16f), // Ochre / mustard kitenge accent
            new(0.18f, 0.18f, 0.20f), // Classic matte black jacket
        };

        // Authentic East African skin tones (used strictly for ALL ENA Coach drivers)
        private static readonly Color[] RealisticKenyaSkins =
        {
            new(0.24f, 0.14f, 0.09f),
            new(0.30f, 0.18f, 0.11f),
            new(0.20f, 0.11f, 0.07f),
            new(0.35f, 0.21f, 0.13f),
            new(0.27f, 0.16f, 0.10f),
        };

        // Diverse real-world Kenyan passenger mix (~75% East African, ~25% Kenyan-Asian, Swahili/coastal & international)
        private static readonly Color[] MixedPassengerSkins =
        {
            new(0.24f, 0.14f, 0.09f),
            new(0.30f, 0.18f, 0.11f),
            new(0.20f, 0.11f, 0.07f),
            new(0.35f, 0.21f, 0.13f),
            new(0.27f, 0.16f, 0.10f),
            new(0.32f, 0.19f, 0.12f),
            new(0.22f, 0.13f, 0.08f),
            new(0.28f, 0.17f, 0.10f),
            new(0.38f, 0.23f, 0.14f),
            new(0.60f, 0.43f, 0.30f), // Kenyan-Asian / Swahili warm brown
            new(0.68f, 0.51f, 0.38f), // Coastal / light-olive
            new(0.79f, 0.63f, 0.51f), // International traveler
        };

        private void Start()
        {
            if (rig == null) rig = GetComponent<EnaCoachG7RigController>();
            if (bus == null) bus = GetComponent<MarcopoloBusController>();
            BuildCrew();
        }

        private void BuildCrew()
        {
            var existing = transform.Find("ENA_RealKenya_CrewAndPassengers");
            if (existing != null) Destroy(existing.gameObject);

            crewRoot = new GameObject("ENA_RealKenya_CrewAndPassengers");
            crewRoot.transform.SetParent(transform, false);

            // 1) Uniformed Kenyan Coach Captain seated on Coach_Luxury_DriverSeat (auto-hidden in [1] Cockpit!)
            var driverPrefab = Resources.Load<GameObject>("RealHumans/Kenya_Driver_Seated");
            if (driverPrefab != null)
            {
                Vector3 drvSeatLoc = new(0.56f, 1.48f, 4.95f); // Fallback RHD position
                var seatTr = FindChildDeep("Coach_Luxury_DriverSeat");
                if (seatTr != null)
                {
                    var r = seatTr.GetComponentInChildren<Renderer>(true);
                    if (r != null)
                    {
                        Bounds b = r.bounds;
                        // Position Captain squarely forward on the driver seat cushion gripping the steering wheel!
                        Vector3 worldSeat = new(b.center.x, b.min.y + b.size.y * 0.48f, b.center.z + 0.22f);
                        drvSeatLoc = transform.InverseTransformPoint(worldSeat);
                    }
                }
                else if (rig != null && rig.steeringWheelPivot != null)
                {
                    Vector3 sw = transform.InverseTransformPoint(rig.steeringWheelPivot.position);
                    drvSeatLoc = new(sw.x, sw.y - 0.14f, sw.z - 0.62f);
                }

                driverObj = Instantiate(driverPrefab, crewRoot.transform, false);
                driverObj.name = "Captain_Driver_Seated";
                driverObj.transform.localPosition = drvSeatLoc;
                driverObj.transform.localRotation = Quaternion.identity;
                driverObj.transform.localScale = Vector3.one * 0.90f;
                PrepHumanRenderers(driverObj, seed: 7, keepUniform: true, isDriver: true);
            }

            // 2) Load all 8 realistic pre-posed seated Kenyan passenger GLBs
            var paxPrefabs = new List<GameObject>(8);
            for (int i = 0; i < 8; i++)
            {
                var p = Resources.Load<GameObject>($"RealHumans/Kenya_Pax_Seated_{i}");
                if (p != null) paxPrefabs.Add(p);
            }
            if (paxPrefabs.Count == 0) return;

            // Measure VIP passenger cabin bounds cleanly in coach-local space so every passenger sits on the real VIP seats!
            float minZ = -5.1f, maxZ = 3.2f, seatY = 1.62f;
            var cabinTr = FindChildDeep("Coach_PassengerCabin_44Seats");
            if (cabinTr != null)
            {
                var rends = cabinTr.GetComponentsInChildren<Renderer>(true);
                if (rends.Length > 0)
                {
                    Bounds cb = rends[0].bounds;
                    for (int i = 1; i < rends.Length; i++) cb.Encapsulate(rends[i].bounds);
                    Vector3 lMin = transform.InverseTransformPoint(cb.min);
                    Vector3 lMax = transform.InverseTransformPoint(cb.max);
                    float loZ = Mathf.Min(lMin.z, lMax.z);
                    float hiZ = Mathf.Max(lMin.z, lMax.z);
                    float loY = Mathf.Min(lMin.y, lMax.y);
                    // Coach_PassengerCabin_44Seats spans floor (loY=1.37) to roof rack (hiY=3.61) & partition (hiZ=4.83).
                    // Place passengers squarely ON the leather VIP seat cushions (loY + 0.25 -> feet on floor, hips on cushion!)
                    // and strictly behind the front yellow handrail (hiZ - 1.55)!
                    minZ = loZ + 1.25f;
                    maxZ = hiZ - 1.55f;
                    seatY = loY + 0.25f;
                }
            }

            // Seat varied mixed Kenyan travelers cleanly across 11 rows of 2+1 executive leather VIP seats (33 visual slots, aisle 100% clear!)
            var rng = new System.Random(254166);
            int rows = 11;
            float[] seatXs = { -0.78f, 0.58f, 0.96f };
            int paxIdx = 0;
            for (int row = 0; row < rows; row++)
            {
                float z = Mathf.Lerp(maxZ, minZ, row / (float)Mathf.Max(1, rows - 1));
                for (int col = 0; col < seatXs.Length; col++)
                {
                    var prefab = paxPrefabs[paxIdx % paxPrefabs.Count];
                    var inst = Instantiate(prefab, crewRoot.transform, false);
                    inst.name = $"Kenya_VIP_Passenger_{paxIdx:00}";
                    Vector3 lp = new(seatXs[col] + (float)(rng.NextDouble() - 0.5) * 0.03f, seatY, z);
                    Quaternion lr = Quaternion.Euler(0f, (float)(rng.NextDouble() - 0.5) * 8f, 0f);
                    float scl = 0.86f + (float)rng.NextDouble() * 0.06f;
                    inst.transform.localPosition = lp;
                    inst.transform.localRotation = lr;
                    inst.transform.localScale = Vector3.one * scl;
                    PrepHumanRenderers(inst, seed: 100 + paxIdx * 5, keepUniform: false, isDriver: false);
                    paxList.Add((inst.transform, lp, lr, (float)(rng.NextDouble() * Mathf.PI * 2.0)));
                    paxIdx++;
                }
            }

            // Start with 4 early passengers seated in the Kenya map so the player visibly boards the rest at BAY 1 (full crew in showcase!)
            SetVisiblePassengerCount(EnaCoachKenyaMapBridge.IsActiveMapBridge ? 0 : paxList.Count);
            UpdateDriverVisibility(force: true);
        }

        private void LateUpdate()
        {
            UpdateDriverVisibility(force: false);
            if (loadedCargoRoot != null && bus != null && loadedCargoRoot.activeSelf != bus.LuggageOpen)
                loadedCargoRoot.SetActive(bus.LuggageOpen);

            // Subtle organic passenger head/body breathing & highway air-ride sway (passengers stay visible if you look back in Cockpit!)
            if (paxList.Count == 0) return;

            float spd01 = bus != null ? Mathf.Clamp01(bus.CurrentSpeedKmh / 85f) : 0f;
            float t = Time.time;
            for (int i = 0; i < paxList.Count; i++)
            {
                var p = paxList[i];
                if (p.tr == null) continue;
                float sway = Mathf.Sin(t * (1.8f + spd01 * 2.1f) + p.phase) * (0.9f + spd01 * 2.0f);
                p.tr.localRotation = p.baseRot * Quaternion.Euler(sway * 0.45f, sway * 0.6f, sway * 0.8f);
            }
        }

        private void UpdateDriverVisibility(bool force)
        {
            if (driverObj == null) return;
            // Keep the Captain visibly seated on his seat in ALL exterior views, boarding cam, VIP cabin [9] & rear mirror!
            // Hide strictly inside [1] first-person Cockpit eye cam (when not in boarding cam) so camera never clips inside his head.
            bool wantHidden = EnaDriverWalkController.IsOnFootStatic || (rig != null && rig.cameraMode == 0 && rig.BoardingCamBlend < 0.30f);
            if (force || wantHidden != driverHiddenForCockpit)
            {
                driverHiddenForCockpit = wantHidden;
                driverObj.SetActive(!wantHidden);
            }
        }

        private static void PrepHumanRenderers(GameObject go, int seed, bool keepUniform, bool isDriver = false)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);

            Color[] skinPool = isDriver ? RealisticKenyaSkins : MixedPassengerSkins;
            Color skin = skinPool[Mathf.Abs(seed) % skinPool.Length];
            Color shirt = RealisticKenyaOutfits[Mathf.Abs(seed * 3 + 1) % RealisticKenyaOutfits.Length];
            Color pants = RealisticKenyaOutfits[Mathf.Abs(seed * 5 + 2) % 4]; // Navy/charcoal/denim/dark trousers

            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (r is SkinnedMeshRenderer smr) { smr.quality = SkinQuality.Bone2; smr.updateWhenOffscreen = false; }

                var mats = r.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string mn = m.name.ToLowerInvariant();
                    if (mn.Contains("skin"))
                    {
                        m.SetColor("_BaseColor", skin);
                        m.SetFloat("_Smoothness", 0.16f);
                    }
                    else if (mn.Contains("hair") || mn.Contains("eyebrow"))
                    {
                        m.SetColor("_BaseColor", new Color(0.08f, 0.07f, 0.06f));
                        m.SetFloat("_Smoothness", 0.14f);
                    }
                    else if (!keepUniform && (mn.Contains("purple") || mn.Contains("red") || mn.Contains("orange") || mn.Contains("yellow") || mn.Contains("pink") || mn.Contains("lightblue") || mn.Contains("green") || mn.Contains("blue") || mn.Contains("shirt") || mn.Contains("sweater") || mn.Contains("jacket")))
                    {
                        bool isLeg = r.name.ToLowerInvariant().Contains("leg") || r.name.ToLowerInvariant().Contains("pant");
                        m.SetColor("_BaseColor", isLeg ? pants : shirt);
                        m.SetFloat("_Smoothness", 0.10f); // Natural matte woven cloth — zero plastic shine!
                    }
                }
            }
        }

        private Transform FindChildDeep(string targetName)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == targetName) return t;
            return null;
        }
    }
}
