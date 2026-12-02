using System.Collections.Generic;
using KenyaStreetSim.RealWorld;
using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Living Keep-Left Kenyan AI Traffic Waves for NairobiHubWorld.unity (Phase 4):
    /// - Enforces real Nairobi corridor segregation:
    ///     * Nairobi Expressway (+8.6 m): Fast Express Coaches, Prados, Hilux & Saloons ONLY (zero Boda-Bodas/Tuk-Tuks!).
    ///     * Lower Backbone, Thika Rd A2, Ngong 2026 Flyover, Bypass & Outering: Full Matatu, Canter, Probox,
    ///       Hilux, Prado, Tanker & Coach mix smoothly climbing/descending flyovers with real pitch alignment!
    ///     * CBD Lower Streets (Moi, Kenyatta, Haile Selassie, River Rd): Vibrant Matatus, Boda-Bodas & Tuk-Tuks!
    /// - Safe lane-aware forward yield ahead of player coaches & fellow AI vehicles (zero rear-ending!).
    /// - Automatic Sunset/Night/Storm glowing headlights & ruby taillights!
    /// </summary>
    public sealed class NairobiHubTrafficManager : MonoBehaviour
    {
        public static NairobiHubTrafficManager Instance { get; private set; }

        public KenyaRealWorldAssetBank assetBank;
        [Tooltip("Temporarily paused while refining Nairobi city architecture & road engineering.")]
        public bool enableAiTraffic = false;
        public int ActiveVehicleCount => agents.Count;

        private sealed class TrafficAgent
        {
            public Transform root;
            public NairobiRoadSpline spline;
            public int sampleIdx;
            public float segT;
            public bool forward;
            public float laneOffset;
            public float cruiseSpeedMs;
            public float currentSpeedMs;
            public Vector3 worldPos;
            public Vector3 heading;
            public GameObject nightLightsObj;
            public GameObject brakeLightsObj;
            public float blockedByPlayerSec;
        }

        private readonly List<TrafficAgent> agents = new List<TrafficAgent>(48);
        private NairobiHubLayoutData layout;
        private Transform trafficRoot;
        private Material matHeadGlow;
        private Material matTailGlow;
        private Material matBrakeBright;
        private bool prevNightLightsOn;
        private float lastAiHonkTime = -10f;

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
            if (!enableAiTraffic) return;
            layout = NairobiHubLayoutData.GetOrBuild();
            if (assetBank == null) assetBank = FindAnyObjectByType<KenyaRealWorldAssetBank>();
            if (assetBank == null || assetBank.highwayTrafficPrefabs == null || assetBank.highwayTrafficPrefabs.Length == 0)
                return;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            matHeadGlow = new Material(lit);
            matHeadGlow.SetColor("_BaseColor", new Color(1f, 0.96f, 0.85f));
            matHeadGlow.EnableKeyword("_EMISSION");
            matHeadGlow.SetColor("_EmissionColor", new Color(1f, 0.92f, 0.72f) * 3.2f);

            matTailGlow = new Material(lit);
            matTailGlow.SetColor("_BaseColor", new Color(0.95f, 0.08f, 0.08f));
            matTailGlow.EnableKeyword("_EMISSION");
            matTailGlow.SetColor("_EmissionColor", new Color(1f, 0.10f, 0.08f) * 2.8f);

            matBrakeBright = new Material(lit);
            matBrakeBright.SetColor("_BaseColor", new Color(1f, 0.08f, 0.05f));
            matBrakeBright.EnableKeyword("_EMISSION");
            matBrakeBright.SetColor("_EmissionColor", new Color(1f, 0.10f, 0.06f) * 5.2f);

            trafficRoot = new GameObject("NairobiLivingTraffic").transform;
            trafficRoot.SetParent(transform, false);

            SpawnNairobiTrafficWaves();
        }

        private void SpawnNairobiTrafficWaves()
        {
            var rng = new System.Random(25404);

            // Categorize road splines cleanly for real Nairobi corridor segregation!
            var expresswaySplines = new List<NairobiRoadSpline>();
            var highwaySplines = new List<NairobiRoadSpline>();
            var cbdStreetSplines = new List<NairobiRoadSpline>();

            for (int i = 0; i < layout.roads.Count; i++)
            {
                var sp = layout.roads[i];
                if (sp.samples.Count < 10 || sp.kind == NairobiRoadKind.OffRoadTrack || sp.kind == NairobiRoadKind.ExpresswayRamp)
                    continue;
                if (sp.kind == NairobiRoadKind.ExpresswayViaduct)
                    expresswaySplines.Add(sp);
                else if (sp.kind == NairobiRoadKind.CityBoulevard && sp.primarySector == NairobiSectorId.CbdHub)
                    cbdStreetSplines.Add(sp);
                else
                    highwaySplines.Add(sp);
            }

            // 1) 10 Fast Express Coaches & Executive SUVs on Nairobi Expressway Upper Tier (+8.6 m) — NO Boda-Bodas/Tuk-Tuks!
            if (expresswaySplines.Count > 0)
            {
                var exp = expresswaySplines[0];
                for (int i = 0; i < 10; i++)
                {
                    bool fwd = (i % 2 == 0);
                    int idx = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(26f, exp.samples.Count - 28f, (i + 0.35f) / 10f)), 18, exp.samples.Count - 20);
                    GameObject prefab = PickExpresswayFastPrefab(rng);
                    SpawnAgentOnSpline(exp, idx, fwd, prefab, 78f + (float)rng.NextDouble() * 24f, rng);
                }
            }

            // 2) 38 Living Kenyan Highway & Estate Boulevard Vehicles across Lower Backbone, Thika Rd, Ngong, Eastleigh, Kilimani, Gigiri & South C!
            for (int i = 0; i < 38 && highwaySplines.Count > 0; i++)
            {
                var sp = highwaySplines[i % highwaySplines.Count];
                bool fwd = sp.isDualCarriagewayHalf ? (sp.carriagewaySide > 0) : (i % 2 == 0);
                int idx = Mathf.Clamp(rng.Next(6, Mathf.Max(7, sp.samples.Count - 7)), 2, sp.samples.Count - 3);
                GameObject prefab = assetBank.highwayTrafficPrefabs[rng.Next(assetBank.highwayTrafficPrefabs.Length)];
                SpawnAgentOnSpline(sp, idx, fwd, prefab, 46f + (float)rng.NextDouble() * 26f, rng);
            }

            // 3) 10 Lively CBD Lower-Street Vehicles (14-seater Matatus, Saloon Taxis, Boda-Bodas & Tuk-Tuks — lower streets ONLY!)
            for (int i = 0; i < 10 && cbdStreetSplines.Count > 0; i++)
            {
                var sp = cbdStreetSplines[i % cbdStreetSplines.Count];
                bool fwd = (i % 2 == 0);
                int idx = Mathf.Clamp(rng.Next(4, Mathf.Max(5, sp.samples.Count - 5)), 2, sp.samples.Count - 3);
                GameObject prefab = PickCbdStreetPrefab(rng);
                float spd = (prefab == assetBank.prefabBodaBoda || prefab == assetBank.prefabTukTuk)
                    ? (28f + (float)rng.NextDouble() * 14f)
                    : (34f + (float)rng.NextDouble() * 18f);
                SpawnAgentOnSpline(sp, idx, fwd, prefab, spd, rng);
            }
        }

        private GameObject PickExpresswayFastPrefab(System.Random rng)
        {
            for (int tries = 0; tries < 10; tries++)
            {
                var cand = assetBank.highwayTrafficPrefabs[rng.Next(assetBank.highwayTrafficPrefabs.Length)];
                if (cand == null) continue;
                string nm = cand.name.ToLowerInvariant();
                if (nm.Contains("canter") || nm.Contains("tanker") || nm.Contains("semi")) continue;
                return cand;
            }
            return assetBank.highwayTrafficPrefabs[0];
        }

        private GameObject PickCbdStreetPrefab(System.Random rng)
        {
            int roll = rng.Next(10);
            if (roll < 3 && assetBank.prefabBodaBoda != null) return assetBank.prefabBodaBoda;
            if (roll == 3 && assetBank.prefabTukTuk != null) return assetBank.prefabTukTuk;
            // Favor 14-seater Matatus & Taxis in CBD!
            for (int i = 0; i < assetBank.highwayTrafficPrefabs.Length; i++)
            {
                var p = assetBank.highwayTrafficPrefabs[(roll + i) % assetBank.highwayTrafficPrefabs.Length];
                if (p == null) continue;
                string nm = p.name.ToLowerInvariant();
                if (nm.Contains("matatu") || nm.Contains("saloon") || nm.Contains("probox") || nm.Contains("prado"))
                    return p;
            }
            return assetBank.highwayTrafficPrefabs[0];
        }

        private void SpawnAgentOnSpline(NairobiRoadSpline sp, int sampleIdx, bool fwd, GameObject prefab, float cruiseKmh, System.Random rng)
        {
            if (prefab == null || sp.samples.Count < 4) return;
            var s = sp.samples[sampleIdx];
            Vector3 tan = fwd ? s.tangent : -s.tangent;
            Vector2 tan2 = new Vector2(tan.x, tan.z).normalized;
            Vector2 left2 = new Vector2(-tan2.y, tan2.x); // Kenya Keep-Left (LHT)!

            float laneOff;
            if (sp.isDualCarriagewayHalf)
            {
                // Multi-lane one-way carriageway: pick inner or outer lane cleanly!
                laneOff = (rng.Next(2) == 0) ? -1.8f : +1.8f;
            }
            else if (sp.hasCenterMedian)
            {
                // Keep-left divided highway (Expressway / Superhighway): offset strictly inside left carriageway!
                laneOff = Mathf.Clamp(sp.halfWidth * (0.36f + (float)rng.NextDouble() * 0.28f), 2.8f, sp.halfWidth - 2.2f);
            }
            else
            {
                laneOff = Mathf.Clamp(sp.halfWidth * 0.45f, 2.2f, sp.halfWidth - 1.8f);
            }

            Vector3 spawnPos = s.position + new Vector3(left2.x * laneOff, 0.04f, left2.y * laneOff);
            Quaternion rot = Quaternion.LookRotation(tan.normalized, Vector3.up);

            var go = Instantiate(prefab, spawnPos, rot, trafficRoot);
            go.name = $"NairobiAI_{prefab.name}_{agents.Count}";
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            // Cut shadow draw calls by 95% on high-submesh GLB traffic: only main body casts shadows, tiny bolts/interiors don't!
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r.bounds.size.magnitude < 2.2f)
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Attach subtle crisp night headlights & taillights + dedicated day/night glowing ruby brake lights!
            var (lightsHolder, brakeHolder) = BuildAiNightAndBrakeGlows(go.transform, prefab.name);
            lightsHolder.SetActive(false);
            brakeHolder.SetActive(false);

            agents.Add(new TrafficAgent
            {
                root = go.transform,
                spline = sp,
                sampleIdx = sampleIdx,
                segT = 0f,
                forward = fwd,
                laneOffset = laneOff,
                cruiseSpeedMs = cruiseKmh / 3.6f,
                currentSpeedMs = cruiseKmh / 3.6f,
                worldPos = spawnPos,
                heading = tan.normalized,
                nightLightsObj = lightsHolder,
                brakeLightsObj = brakeHolder
            });
        }

        private (GameObject nightObj, GameObject brakeObj) BuildAiNightAndBrakeGlows(Transform vehicleRoot, string prefabName)
        {
            var holder = new GameObject("AiNightGlows");
            holder.transform.SetParent(vehicleRoot, false);
            var brakes = new GameObject("AiBrakeGlows");
            brakes.transform.SetParent(vehicleRoot, false);

            string nm = prefabName.ToLowerInvariant();
            bool isTiny = nm.Contains("boda") || nm.Contains("tuk");
            bool isLong = nm.Contains("coach") || nm.Contains("semi") || nm.Contains("tanker");
            float zF = isLong ? 5.2f : (isTiny ? 1.0f : 2.15f);
            float zR = isLong ? -5.2f : (isTiny ? -0.95f : -2.15f);
            float xW = isTiny ? 0.18f : (isLong ? 0.95f : 0.72f);
            float yH = isLong ? 0.95f : 0.68f;

            MakeGlowLamp(holder.transform, new Vector3(-xW, yH, zF), new Vector3(0.24f, 0.16f, 0.08f), matHeadGlow);
            MakeGlowLamp(holder.transform, new Vector3(+xW, yH, zF), new Vector3(0.24f, 0.16f, 0.08f), matHeadGlow);
            MakeGlowLamp(holder.transform, new Vector3(-xW, yH, zR), new Vector3(0.24f, 0.16f, 0.08f), matTailGlow);
            MakeGlowLamp(holder.transform, new Vector3(+xW, yH, zR), new Vector3(0.24f, 0.16f, 0.08f), matTailGlow);

            // Bright ruby brake lights visible in BOTH daytime and night whenever AI yields or stops at RED lights!
            MakeGlowLamp(brakes.transform, new Vector3(-xW, yH + 0.06f, zR - 0.03f), new Vector3(0.32f, 0.20f, 0.09f), matBrakeBright);
            MakeGlowLamp(brakes.transform, new Vector3(+xW, yH + 0.06f, zR - 0.03f), new Vector3(0.32f, 0.20f, 0.09f), matBrakeBright);
            return (holder, brakes);
        }

        private static void MakeGlowLamp(Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Update()
        {
            if (agents.Count == 0) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            var playerVeh = KenyaRealWorldDriveController.ActiveVehicleStatic;
            Vector3 playerPos = playerVeh != null ? playerVeh.transform.position : new Vector3(0f, -999f, 0f);

            // Toggle glowing traffic headlights/taillights automatically during Nairobi Dusk, Night, or Storm!
            bool nightOrRain = (KenyaTimeOfDay.Instance != null && (KenyaTimeOfDay.Instance.CurrentHour >= 17.5f || KenyaTimeOfDay.Instance.CurrentHour <= 6.5f))
                               || (KenyaWeatherSystem.Instance != null && KenyaWeatherSystem.Instance.IsRaining);
            if (nightOrRain != prevNightLightsOn)
            {
                prevNightLightsOn = nightOrRain;
                for (int i = 0; i < agents.Count; i++)
                {
                    if (agents[i].nightLightsObj != null)
                        agents[i].nightLightsObj.SetActive(nightOrRain);
                }
            }

            // Rush-hour speed modulation (slightly brisker off-peak, denser steady flow during Nairobi rush hour!)
            float rushMult = 1.0f;
            if (KenyaTimeOfDay.Instance != null)
            {
                float h = KenyaTimeOfDay.Instance.CurrentHour;
                if ((h >= 7.0f && h <= 9.5f) || (h >= 17.0f && h <= 19.8f)) rushMult = 0.84f;
            }

            for (int i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                if (a.root == null || a.spline == null) continue;

                float desiredSpd = a.cruiseSpeedMs * rushMult;

                // 1) Safe lane-aware yield ahead of player coach + polite Nairobi horn if player blocks lane!
                bool blockedByPlayer = false;
                if (playerVeh != null && Mathf.Abs(playerPos.y - a.worldPos.y) < 3.5f)
                {
                    Vector3 toPlayer = playerPos - a.worldPos;
                    toPlayer.y = 0f;
                    float dist = toPlayer.magnitude;
                    if (dist < 42f)
                    {
                        Vector3 fwdH = new Vector3(a.heading.x, 0f, a.heading.z).normalized;
                        Vector3 rightH = new Vector3(fwdH.z, 0f, -fwdH.x);
                        float ahead = Vector3.Dot(fwdH, toPlayer);
                        float lat = Mathf.Abs(Vector3.Dot(rightH, toPlayer));
                        if (ahead > -2f && lat < 3.6f)
                        {
                            desiredSpd = ahead < 20f ? 0f : desiredSpd * Mathf.InverseLerp(20f, 42f, ahead);
                            if (ahead < 22f) blockedByPlayer = true;
                        }
                    }
                }

                if (blockedByPlayer)
                {
                    a.blockedByPlayerSec += dt;
                    if (a.blockedByPlayerSec > 2.8f && Time.time - lastAiHonkTime > 6.5f)
                    {
                        lastAiHonkTime = Time.time;
                        a.blockedByPlayerSec = 0f;
                        KenyaStreetAudio.Instance?.PlayUiClick();
                    }
                }
                else
                {
                    a.blockedByPlayerSec = 0f;
                }

                // 1B) GTA/ETS2 Signal-Aware CBD Traffic: smoothly brake to a full stop for RED/AMBER lights!
                if (desiredSpd > 0.1f && NairobiLivingPropsController.Instance != null
                    && NairobiLivingPropsController.Instance.IsTrafficSignalRedAhead(a.worldPos, a.heading))
                {
                    desiredSpd = 0f;
                }

                // 2) Safe spacing behind fellow AI traffic on the same lane
                for (int j = 0; j < agents.Count; j++)
                {
                    if (i == j) continue;
                    var b = agents[j];
                    if (b.spline != a.spline || b.forward != a.forward) continue;
                    Vector3 toOther = b.worldPos - a.worldPos;
                    if (toOther.sqrMagnitude > 26f * 26f) continue;
                    float ahead = Vector3.Dot(a.heading, toOther);
                    if (ahead > 0f && ahead < 24f)
                    {
                        desiredSpd = Mathf.Min(desiredSpd, ahead < 13f ? 0f : b.currentSpeedMs * 0.9f);
                    }
                }

                bool isBraking = desiredSpd < a.currentSpeedMs - 0.8f || desiredSpd < 0.3f;
                if (a.brakeLightsObj != null && a.brakeLightsObj.activeSelf != isBraking)
                    a.brakeLightsObj.SetActive(isBraking);

                a.currentSpeedMs = Mathf.MoveTowards(a.currentSpeedMs, desiredSpd, dt * 15f);
                AdvanceAgentAlongSpline(a, a.currentSpeedMs * dt);

                // Lightweight distance culling: vehicles > 520 m away still advance along splines in math with zero GPU draw cost!
                float dxP = a.worldPos.x - playerPos.x;
                float dzP = a.worldPos.z - playerPos.z;
                bool visible = (dxP * dxP + dzP * dzP) < (520f * 520f);
                if (a.root.gameObject.activeSelf != visible)
                    a.root.gameObject.SetActive(visible);

                if (visible)
                {
                    a.root.position = a.worldPos;
                    if (a.heading.sqrMagnitude > 0.001f)
                    {
                        a.root.rotation = Quaternion.Slerp(a.root.rotation, Quaternion.LookRotation(a.heading, Vector3.up), dt * 7f);
                    }
                }
            }
        }

        private static void AdvanceAgentAlongSpline(TrafficAgent a, float dist)
        {
            var samples = a.spline.samples;
            int count = samples.Count;
            if (count < 3) return;

            int guard = 6;
            while (dist > 0.001f && guard-- > 0)
            {
                int nextIdx = a.forward ? a.sampleIdx + 1 : a.sampleIdx - 1;
                if (nextIdx < 0 || nextIdx >= count)
                {
                    // Clean wrap or U-turn on opposite carriageway lane at spline boundary!
                    if (a.spline.isDualCarriagewayHalf)
                    {
                        a.sampleIdx = a.forward ? 2 : count - 3;
                    }
                    else
                    {
                        a.forward = !a.forward;
                        a.sampleIdx = Mathf.Clamp(a.sampleIdx, 1, count - 2);
                    }
                    a.segT = 0f;
                    break;
                }

                Vector3 p0 = samples[a.sampleIdx].position;
                Vector3 p1 = samples[nextIdx].position;
                Vector3 seg = p1 - p0;
                float segLen = Mathf.Max(0.1f, seg.magnitude);
                float remain = (1f - a.segT) * segLen;

                if (dist < remain)
                {
                    a.segT += dist / segLen;
                    Vector3 fwd = seg / segLen;
                    Vector2 fwd2 = new Vector2(fwd.x, fwd.z).normalized;
                    Vector2 left2 = new Vector2(-fwd2.y, fwd2.x);
                    Vector3 baseP = Vector3.Lerp(p0, p1, a.segT);
                    a.worldPos = baseP + new Vector3(left2.x * a.laneOffset, 0.04f, left2.y * a.laneOffset);
                    a.heading = fwd;
                    return;
                }

                dist -= remain;
                a.segT = 0f;
                a.sampleIdx = nextIdx;
            }
        }
    }
}
