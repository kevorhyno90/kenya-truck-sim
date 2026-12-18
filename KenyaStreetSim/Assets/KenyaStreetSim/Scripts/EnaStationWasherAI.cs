using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Animated 3D ENA Coach Station Bus Washer at major/flagship Kenyan terminals.
    /// Starts ONLY when the player explicitly requests a wash (WASH button or [E] on foot).
    /// Walks strictly around the exterior perimeter of the parked coach using bus-local corner
    /// waypoints plus hard OBB avoidance (never clips through any vehicle!), yields and steps
    /// safely aside if a coach starts moving, sprays soft circular foam soap bubbles, restores
    /// cleanliness to 100%, and walks politely back to his bucket.
    /// </summary>
    public sealed class EnaStationWasherAI : MonoBehaviour
    {
        public static readonly List<EnaStationWasherAI> All = new(32);

        public KenyaPedestrianAI pedAi;
        public ParticleSystem soapParticles;
        public Vector3 homeLocalPos;
        public Quaternion homeLocalRot;

        private enum State { Idle, WalkToSpot, Scrubbing, YieldStepAside, WalkHome }
        private State state = State.Idle;
        public bool IsWashing => state == State.Scrubbing;
        public bool IsBusy => state != State.Idle;
        public string DebugState => state.ToString();

        public static bool IsAnyScrubbingPlayer
        {
            get
            {
                for (int i = 0; i < All.Count; i++)
                {
                    var w = All[i];
                    if (w != null && w.state == State.Scrubbing) return true;
                }
                return false;
            }
        }

        private Transform targetBus;
        private Vector3 washStartBusPos;
        private int spotIdx;
        private float spotTimer;
        private float scrubPhase;
        private float yieldTimer;
        private float yieldSideSign = 1f;
        private bool chargeFeeOnFinish;
        private bool homeSaved;
        private Transform brushPivot;

        // Safe exterior waypoint queue (zero-GC fixed array of bus-local XZ coordinates)
        private readonly Vector3[] routeQueue = new Vector3[6];
        private int routeCount;
        private int routeCursor;

        private static Material sharedPoleMat;
        private static Material sharedHeadMat;
        private static Material sharedSoapMat;
        private static Texture2D sharedSoapTex;

        // Coach body bounds are X[-1.41..+1.18], Z[-7.28..+6.78] (center X = -0.115).
        // Keep generous exterior clearance so the washer & brush NEVER touch/clip through the hull or mirrors!
        private const float ObsMinX = -2.05f;
        private const float ObsMaxX =  1.88f;
        private const float ObsMinZ = -7.90f;
        private const float ObsMaxZ =  7.65f;
        private const float SafeFrontZ = 8.40f;
        private const float SafeRightX = 2.28f;
        private const float SafeLeftX  = -1.25f;
        private const float HumanWalkSpeed = 1.28f;

        private static readonly Vector3[] BusWashLocalOffsets =
        {
            new(SafeRightX, 0f,  4.45f), // Front-right cab panel & wheel arch (clear of mirror/window!)
            new(SafeRightX, 0f,  0.85f), // Mid-right flank & ENA logo
            new(SafeRightX, 0f, -3.35f), // Rear-right flank & chrome wheels
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            sharedPoleMat = null;
            sharedHeadMat = null;
            sharedSoapMat = null;
            sharedSoapTex = null;
        }

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        private void Start()
        {
            if (pedAi == null) pedAi = GetComponent<KenyaPedestrianAI>();
            // Non-solid trigger so the washer never physically bumps or nudges a parked 14.5t coach
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
            SaveHome();
            AttachBrushProp();
            EnsureSoapParticles();
            UpdateBrushPose(scrubbing: false, walking: false);
        }

        private void SaveHome()
        {
            if (homeSaved) return;
            homeSaved = true;
            homeLocalPos = transform.localPosition;
            homeLocalRot = transform.localRotation;
        }

        private void AttachBrushProp()
        {
            var existing = transform.Find("WashBrushProp");
            if (existing != null) { brushPivot = existing; return; }
            // Parent 1:1 to washer root (not a 0.01-scaled glTF bone) so the brush is realistic human scale!
            brushPivot = new GameObject("WashBrushProp").transform;
            brushPivot.SetParent(transform, false);
            if (sharedPoleMat == null || sharedHeadMat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
                sharedPoleMat = new Material(lit) { name = "ENA_WashPole" };
                sharedPoleMat.SetColor("_BaseColor", new Color(0.14f, 0.56f, 0.88f));
                sharedPoleMat.SetFloat("_Smoothness", 0.5f);
                sharedHeadMat = new Material(lit) { name = "ENA_WashHead" };
                sharedHeadMat.SetColor("_BaseColor", new Color(0.96f, 0.82f, 0.14f));
                sharedHeadMat.SetFloat("_Smoothness", 0.15f);
            }
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(pole.GetComponent<Collider>());
            pole.transform.SetParent(brushPivot, false);
            pole.transform.localScale = new Vector3(0.034f, 0.68f, 0.034f);
            pole.transform.localPosition = new Vector3(0f, 0.44f, 0f);
            var pr = pole.GetComponent<Renderer>(); pr.sharedMaterial = sharedPoleMat; pr.shadowCastingMode = ShadowCastingMode.Off;

            var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(brushPivot, false);
            head.transform.localScale = new Vector3(0.36f, 0.11f, 0.11f);
            head.transform.localPosition = new Vector3(0f, 1.12f, 0f);
            var hr = head.GetComponent<Renderer>(); hr.sharedMaterial = sharedHeadMat; hr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void UpdateBrushPose(bool scrubbing, bool walking)
        {
            if (brushPivot == null) return;
            if (scrubbing)
            {
                float u = Mathf.Sin(scrubPhase);
                float s = Mathf.Cos(scrubPhase * 0.65f);
                brushPivot.localPosition = new Vector3(0.24f + s * 0.14f, 0.96f + u * 0.16f, 0.36f);
                brushPivot.localRotation = Quaternion.Euler(34f - u * 12f, s * 12f, s * 8f);
            }
            else if (walking)
            {
                float sw = Mathf.Sin(Time.time * 5.2f) * 6f;
                brushPivot.localPosition = new Vector3(0.32f, 0.62f, 0.20f);
                brushPivot.localRotation = Quaternion.Euler(66f + sw, 0f, -10f);
            }
            else
            {
                // Rest pole butt near tarmac beside right leg so yellow brush head sits at natural chest height (NOT above his hat!)
                brushPivot.localPosition = new Vector3(0.34f, 0.28f, 0.18f);
                brushPivot.localRotation = Quaternion.Euler(8f, 0f, -8f);
            }
        }

        private static Texture2D GenerateSoftFoamBubbleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "ENA_SoapBubbleTex" };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Pow(Mathf.Clamp01(1f - r), 1.85f);
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.72f) * 4.5f) * 0.35f;
                    float spec = Mathf.Clamp01(1f - Mathf.Sqrt((dx + 0.28f) * (dx + 0.28f) + (dy - 0.28f) * (dy - 0.28f)) * 2.8f) * 0.45f;
                    float a = Mathf.Clamp01((core * 0.88f + rim + spec) * Mathf.Clamp01((1f - r) * 4.5f));
                    tex.SetPixel(x, y, new Color(0.95f, 0.99f, 1.0f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private void EnsureSoapParticles()
        {
            if (soapParticles != null) return;
            var psGo = new GameObject("SoapSudsSpray");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0.14f, 1.48f, 0.52f);
            soapParticles = psGo.AddComponent<ParticleSystem>();
            var main = soapParticles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.78f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.19f);
            main.gravityModifier = 0.55f;
            main.startColor = new Color(0.96f, 0.99f, 1.0f, 0.85f);
            main.maxParticles = 36;
            var em = soapParticles.emission;
            em.rateOverTime = 34f;
            var shape = soapParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.14f;
            var colOver = soapParticles.colorOverLifetime;
            colOver.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.18f), new GradientAlphaKey(0f, 1f) });
            colOver.color = grad;

            var pr = psGo.GetComponent<ParticleSystemRenderer>();
            if (sharedSoapMat == null)
            {
                if (sharedSoapTex == null) sharedSoapTex = GenerateSoftFoamBubbleTexture(64);
                Shader pSh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                sharedSoapMat = new Material(pSh) { name = "ENA_SoapSuds" };
                sharedSoapMat.SetTexture("_BaseMap", sharedSoapTex);
                sharedSoapMat.mainTexture = sharedSoapTex;
                sharedSoapMat.SetColor("_BaseColor", new Color(0.95f, 0.99f, 1.0f, 0.85f));
                sharedSoapMat.SetFloat("_Surface", 1f);
                sharedSoapMat.SetFloat("_Blend", 0f);
                sharedSoapMat.SetFloat("_AlphaClip", 0f);
                sharedSoapMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                sharedSoapMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                sharedSoapMat.SetInt("_ZWrite", 0);
                sharedSoapMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                sharedSoapMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                sharedSoapMat.SetOverrideTag("RenderType", "Transparent");
                sharedSoapMat.renderQueue = (int)RenderQueue.Transparent;
            }
            pr.sharedMaterial = sharedSoapMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            soapParticles.Stop();
        }

        /// <summary>Starts an explicit player-requested coach wash (only while bus is completely stopped!).</summary>
        public bool BeginWash(Transform busTr, bool force = false, bool chargeFee = false)
        {
            if (busTr == null) return false;
            var ctrl = busTr.GetComponent<MarcopoloBusController>();
            var rig = busTr.GetComponent<EnaCoachG7RigController>();
            if (ctrl != null && ctrl.CurrentSpeedKmh >= 1.0f)
            {
                rig?.ShowHudToast("STOP BUS COMPLETELY BEFORE WASHING!", 2.4f);
                return false;
            }
            if (!force && state != State.Idle) return false;
            SaveHome();
            ctrl?.SetParkingBrake(true); // Hold coach safely parked while washer works beside it
            targetBus = busTr;
            washStartBusPos = busTr.position;
            spotIdx = 0;
            spotTimer = 0f;
            scrubPhase = 0f;
            chargeFeeOnFinish = chargeFee;
            BuildPerimeterRouteToBusLocal(BusWashLocalOffsets[0]);
            state = State.WalkToSpot;
            return true;
        }

        /// <summary>Polite cancellation: stops soap immediately and walks back around the bus perimeter.</summary>
        public bool CancelWash()
        {
            if (state == State.Idle) return false;
            StopSoap();
            if (targetBus != null)
            {
                Vector3 homeW = GetHomeWorldPos();
                Vector3 homeBusLoc = targetBus.InverseTransformPoint(homeW);
                BuildPerimeterRouteToBusLocal(new Vector3(homeBusLoc.x, 0f, homeBusLoc.z));
            }
            else
            {
                routeCount = 0;
                routeCursor = 0;
            }
            state = State.WalkHome;
            return true;
        }

        public static EnaStationWasherAI FindNearest(Vector3 worldPos, float maxDist)
        {
            var actStage = BusStageZone.ActiveInsideStage;
            if (actStage != null && actStage.busWasher != null) return actStage.busWasher;
            EnaStationWasherAI best = null;
            float bestSq = maxDist * maxDist;
            for (int i = 0; i < All.Count; i++)
            {
                var w = All[i];
                if (w == null || !w.gameObject.activeInHierarchy) continue;
                Vector3 d = w.transform.position - worldPos;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq <= bestSq) { bestSq = sq; best = w; }
            }
            return best;
        }

        /// <summary>Builds a strictly exterior bus-local waypoint path routing around the front nose (never slicing across the hull!).</summary>
        private void BuildPerimeterRouteToBusLocal(Vector3 destBusLoc)
        {
            routeCount = 0;
            routeCursor = 0;
            if (targetBus == null) return;
            Vector3 cur = targetBus.InverseTransformPoint(transform.position);
            cur.y = 0f;
            destBusLoc.y = 0f;

            void Add(float x, float z)
            {
                if (routeCount < routeQueue.Length)
                    routeQueue[routeCount++] = new Vector3(x, 0f, z);
            }

            // Going from left/front side to the right flank: always walk clear across SafeFrontZ first, then SafeRightX!
            bool curOnRight = cur.x >= ObsMaxX - 0.05f;
            bool destOnRight = destBusLoc.x >= ObsMaxX - 0.05f;
            bool curInFront = cur.z >= ObsMaxZ - 0.05f;
            bool destInFront = destBusLoc.z >= ObsMaxZ - 0.05f;

            if (curOnRight && destOnRight)
            {
                // Already walking along the safe exterior right flank
                Add(SafeRightX, destBusLoc.z);
            }
            else if (curInFront && destOnRight)
            {
                if (cur.x < SafeRightX - 0.35f) Add(SafeRightX, SafeFrontZ);
                Add(SafeRightX, destBusLoc.z);
            }
            else if (curOnRight && (destInFront || destBusLoc.x < ObsMaxX))
            {
                if (cur.z < SafeFrontZ - 0.35f) Add(SafeRightX, SafeFrontZ);
                if (destBusLoc.x < SafeRightX - 0.35f) Add(Mathf.Min(SafeLeftX, destBusLoc.x), SafeFrontZ);
                Add(destBusLoc.x, destBusLoc.z);
            }
            else
            {
                // General safe perimeter detour around the front nose corners
                if (cur.z < SafeFrontZ - 0.35f) Add(cur.x >= 0f ? SafeRightX : -2.25f, SafeFrontZ);
                if (destBusLoc.x >= 0f) Add(SafeRightX, SafeFrontZ);
                else Add(SafeLeftX, SafeFrontZ);
                Add(destBusLoc.x, destBusLoc.z);
            }
        }

        private Vector3 GetHomeWorldPos() => transform.parent != null ? transform.parent.TransformPoint(homeLocalPos) : homeLocalPos;

        private void SnapToStationGroundY()
        {
            if (transform.parent == null) return;
            Vector3 lp = transform.localPosition;
            lp.y = homeLocalPos.y;
            transform.localPosition = lp;
        }

        private void Update()
        {
            var bridge = EnaCoachKenyaMapBridge.Instance;
            Transform playerBus = (bridge != null && bridge.bus != null) ? bridge.bus.transform : null;
            if (playerBus == null) return;

            Vector3 d = playerBus.position - transform.position;
            d.y = 0f;
            if (state == State.Idle && d.sqrMagnitude > 110f * 110f) return;

            // Even when IDLE: strictly respect a moving coach approaching or pulling past him!
            float busSpd = bridge.bus.CurrentSpeedKmh;
            if (state == State.Idle)
            {
                EnforceOutsideVehicleObb(playerBus);
                if (busSpd > 1.5f && d.sqrMagnitude < 16f * 16f)
                {
                    Vector3 loc = playerBus.InverseTransformPoint(transform.position);
                    if (loc.z > ObsMaxZ - 0.5f && loc.z < 14.5f && loc.x > ObsMinX - 0.4f && loc.x < ObsMaxX + 0.4f)
                    {
                        targetBus = playerBus;
                        yieldSideSign = loc.x >= -0.115f ? 1f : -1f;
                        yieldTimer = 1.6f;
                        state = State.YieldStepAside;
                    }
                }
                return; // NEVER auto-start washing! Player must press WASH button or [E] on foot.
            }

            // If player drives away or teleports while washing: immediately stop soap & step safely back!
            if (state == State.WalkToSpot || state == State.Scrubbing)
            {
                bool busMoved = targetBus == null || busSpd > 1.2f || (targetBus.position - washStartBusPos).sqrMagnitude > 0.45f * 0.45f;
                if (busMoved)
                {
                    StopSoap();
                    if (d.sqrMagnitude > 45f * 45f)
                    {
                        // Teleported to another town -> snap cleanly back to bucket
                        transform.localPosition = homeLocalPos;
                        transform.localRotation = homeLocalRot;
                        pedAi?.SetWasherState(false, false, false, 0f);
                        UpdateBrushPose(false, false);
                        state = State.Idle;
                        return;
                    }
                    bridge.rig?.ShowHudToast("BUS MOVED — WASH STOPPED, WASHER STEPPING ASIDE!", 2.4f);
                    Vector3 loc = playerBus.InverseTransformPoint(transform.position);
                    yieldSideSign = loc.x >= -0.115f ? 1f : -1f;
                    yieldTimer = 2.0f;
                    targetBus = playerBus;
                    state = State.YieldStepAside;
                }
            }

            float dt = Time.deltaTime;
            if (state == State.YieldStepAside)
            {
                // Step strictly outward away from the vehicle's flank/lane and wait calmly for it to pass
                Vector3 loc = playerBus.InverseTransformPoint(transform.position);
                float safeX = yieldSideSign > 0f ? 2.95f : -2.95f;
                Vector3 goalW = playerBus.TransformPoint(new Vector3(safeX, 0f, Mathf.Clamp(loc.z, ObsMinZ - 1f, ObsMaxZ + 2.5f)));
                bool clear = MoveTowardWorld(goalW, HumanWalkSpeed * 1.15f, dt, playerBus);
                if (clear)
                {
                    Vector3 faceBus = playerBus.position - transform.position;
                    faceBus.y = 0f;
                    if (faceBus.sqrMagnitude > 0.05f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(faceBus.normalized, Vector3.up), dt * 6f);
                    pedAi?.SetWasherState(true, false, false, 0f);
                    UpdateBrushPose(false, false);
                    if (busSpd < 1.2f || d.sqrMagnitude > 14f * 14f) yieldTimer -= dt;
                    if (yieldTimer <= 0f)
                    {
                        Vector3 homeW = GetHomeWorldPos();
                        Vector3 homeLoc = playerBus.InverseTransformPoint(homeW);
                        BuildPerimeterRouteToBusLocal(new Vector3(homeLoc.x, 0f, homeLoc.z));
                        state = State.WalkHome;
                    }
                }
                else
                {
                    pedAi?.SetWasherState(true, true, false, 0f);
                    UpdateBrushPose(false, true);
                }
            }
            else if (state == State.WalkToSpot)
            {
                if (FollowRouteQueue(HumanWalkSpeed, dt, playerBus))
                {
                    state = State.Scrubbing;
                    spotTimer = 3.2f;
                    if (soapParticles != null && !soapParticles.isPlaying) soapParticles.Play();
                }
                else
                {
                    pedAi?.SetWasherState(true, true, false, 0f);
                    UpdateBrushPose(false, true);
                }
            }
            else if (state == State.Scrubbing)
            {
                Vector3 lookW = -targetBus.right;
                lookW.y = 0f;
                if (lookW.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookW.normalized, Vector3.up), dt * 8f);
                scrubPhase += dt * 7.2f;
                spotTimer -= dt;
                pedAi?.SetWasherState(true, false, true, scrubPhase);
                UpdateBrushPose(true, false);
                bridge.bus.WashBus(dt * 12f);

                if (spotTimer <= 0f)
                {
                    spotIdx++;
                    if (spotIdx < BusWashLocalOffsets.Length)
                    {
                        StopSoap();
                        BuildPerimeterRouteToBusLocal(BusWashLocalOffsets[spotIdx]);
                        state = State.WalkToSpot;
                    }
                    else
                    {
                        StopSoap();
                        bridge.bus.WashBus(100f);
                        string note = "COMPLIMENTARY ENA CREW WASH";
                        if (chargeFeeOnFinish && StreetGameLoop.Instance != null && StreetGameLoop.Instance.TrySpendKes(200))
                            note = "-KES 200";
                        bridge.rig?.ShowHudToast($"BUS WASHED & SHINING! (100% CLEAN • {note})", 3.2f);
                        Vector3 homeW = GetHomeWorldPos();
                        Vector3 homeLoc = targetBus.InverseTransformPoint(homeW);
                        BuildPerimeterRouteToBusLocal(new Vector3(homeLoc.x, 0f, homeLoc.z));
                        state = State.WalkHome;
                    }
                }
            }
            else if (state == State.WalkHome)
            {
                // Pause politely if a moving bus crosses directly in front of him on his walk back
                if (busSpd > 1.5f && d.sqrMagnitude < 14f * 14f)
                {
                    Vector3 loc = playerBus.InverseTransformPoint(transform.position);
                    if (loc.x > ObsMinX - 0.6f && loc.x < ObsMaxX + 0.6f && loc.z > ObsMinZ && loc.z < ObsMaxZ + 5.5f)
                    {
                        pedAi?.SetWasherState(true, false, false, 0f);
                        UpdateBrushPose(false, false);
                        EnforceOutsideVehicleObb(playerBus);
                        return;
                    }
                }

                bool reachedQueue = FollowRouteQueue(HumanWalkSpeed, dt, playerBus);
                bool reachedHome = reachedQueue && MoveTowardWorld(GetHomeWorldPos(), HumanWalkSpeed, dt, playerBus);
                if (reachedHome)
                {
                    transform.localPosition = homeLocalPos;
                    transform.localRotation = homeLocalRot;
                    pedAi?.SetWasherState(false, false, false, 0f);
                    UpdateBrushPose(false, false);
                    state = State.Idle;
                }
                else
                {
                    pedAi?.SetWasherState(true, true, false, 0f);
                    UpdateBrushPose(false, true);
                }
            }

            EnforceOutsideVehicleObb(playerBus);
            // Also keep clear of any live arriving/departing terminal shuttle
            for (int i = 0; i < EnaTerminalBusShuttle.All.Count; i++)
            {
                var sh = EnaTerminalBusShuttle.All[i];
                if (sh != null && (sh.transform.position - transform.position).sqrMagnitude < 18f * 18f)
                    EnforceOutsideVehicleObb(sh.transform);
            }
            SnapToStationGroundY();
        }

        private bool FollowRouteQueue(float speed, float dt, Transform avoidBus)
        {
            while (routeCursor < routeCount && targetBus != null)
            {
                Vector3 wpW = targetBus.TransformPoint(routeQueue[routeCursor]);
                wpW.y = transform.position.y;
                if (MoveTowardWorld(wpW, speed, dt, avoidBus))
                {
                    routeCursor++;
                }
                else
                {
                    return false;
                }
            }
            return true;
        }

        private void EnforceOutsideVehicleObb(Transform veh)
        {
            if (veh == null) return;
            Vector3 loc = veh.InverseTransformPoint(transform.position);
            if (loc.x > ObsMinX && loc.x < ObsMaxX && loc.z > ObsMinZ && loc.z < ObsMaxZ)
            {
                float dL = loc.x - ObsMinX;
                float dR = ObsMaxX - loc.x;
                float dB = loc.z - ObsMinZ;
                float dF = ObsMaxZ - loc.z;
                float min = Mathf.Min(Mathf.Min(dL, dR), Mathf.Min(dB, dF));
                if (min == dR) loc.x = ObsMaxX + 0.08f;
                else if (min == dL) loc.x = ObsMinX - 0.08f;
                else if (min == dF) loc.z = ObsMaxZ + 0.08f;
                else loc.z = ObsMinZ - 0.08f;
                Vector3 pushed = veh.TransformPoint(loc);
                pushed.y = transform.position.y;
                transform.position = pushed;
            }
        }

        private void StopSoap()
        {
            if (soapParticles != null && soapParticles.isPlaying) soapParticles.Stop();
        }

        private bool MoveTowardWorld(Vector3 goalW, float speed, float dt, Transform avoidBus)
        {
            Vector3 to = goalW - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.24f) return true;
            Vector3 dir = to / dist;
            transform.position += dir * Mathf.Min(dist, speed * dt);
            if (avoidBus != null) EnforceOutsideVehicleObb(avoidBus);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), dt * 7.5f);
            return false;
        }
    }
}
