using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Playable On-Foot ENA Coach Driver controller (works in BOTH KenyaTownStreets &amp; 1:1 NairobiHubWorld!).
    /// Press [BACKSPACE] (or [ENTER] when stopped outside a garage, or click WALK on the HUD) to step out
    /// of Door_Driver_Right, walk/jog around the station (WASD + Shift), toggle 3rd/1st-person [C], inspect
    /// the coach, tyres &amp; sister plates, open/close luggage bays [Y] and passenger door [O], talk to the
    /// Station Manager [E], ask the Bus Washer to wash your bus [E], or enter a Garage [E]!
    /// </summary>
    public sealed class EnaDriverWalkController : MonoBehaviour
    {
        public static EnaDriverWalkController Instance { get; private set; }
        public static bool IsOnFootStatic => Instance != null && Instance.IsOnFoot;
        public static Vector3 DriverWorldPosStatic => (Instance != null && Instance.driverRoot != null) ? Instance.driverRoot.transform.position : Vector3.zero;

        public bool IsOnFoot { get; private set; }
        public bool FirstPerson { get; private set; }

        private MarcopoloBusController bus;
        private EnaCoachG7RigController rig;
        private GameObject driverRoot;
        private CharacterController cc;
        private KenyaPedestrianAI driverAnim;
        private float camYaw;
        private float camPitch = 14f;
        private float vertVel;
        private float camDist = 3.2f;
        private bool lmbDragging;
        private string activePrompt = "";
        private System.Action activeInteractAction;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            Instance = this;
            bus = GetComponent<MarcopoloBusController>();
            rig = GetComponent<EnaCoachG7RigController>();
        }

        private void OnDestroy()
        {
            if (driverRoot != null) Destroy(driverRoot);
            if (Instance == this) Instance = null;
        }

        public void ToggleOnFoot()
        {
            if (IsOnFoot) BoardBus();
            else TryExitBus();
        }

        public bool TryExitBus()
        {
            if (IsOnFoot || bus == null) return false;
            if (bus.CurrentSpeedKmh > 3.0f)
            {
                rig?.ShowHudToast("STOP THE BUS BEFORE STEPPING OUT!", 2.0f);
                return false;
            }
            if (!bus.ParkingBrakeOn) bus.ToggleParkingBrake();
            rig?.SetDriverDoorOpen(true);

            // Spawn cleanly outside right driver door (2.45m right) and ignore the bus's own colliders when raycasting tarmac!
            Vector3 spawnW = bus.transform.TransformPoint(new Vector3(2.45f, 0.35f, 5.15f));
            var hits = Physics.RaycastAll(new Vector3(spawnW.x, bus.transform.position.y + 4.0f, spawnW.z), Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.NegativeInfinity;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null || hits[i].collider.transform.IsChildOf(bus.transform)) continue;
                if (hits[i].point.y > bestY) bestY = hits[i].point.y;
            }
            spawnW.y = bestY > -500f ? (bestY + 0.04f) : (bus.transform.position.y + 0.04f);

            EnsureDriverAvatar();
            cc.enabled = false;
            // Face forward-right along the coach flank so the 3rd-person camera sits in open tarmac (never clipped into bus wall!)
            float startYaw = bus.transform.eulerAngles.y + 18f;
            driverRoot.transform.SetPositionAndRotation(spawnW, Quaternion.Euler(0f, startYaw, 0f));
            cc.enabled = true;
            driverRoot.SetActive(true);

            camYaw = startYaw;
            camPitch = 11f;
            vertVel = 0f;
            IsOnFoot = true;
            bus.playerOnFoot = true;
            if (rig != null) rig.playerOnFoot = true;
            rig?.ShowHudToast("ON FOOT • [WASD] WALK • [SHIFT] JOG • [C] 1P/3P • [E] INTERACT • [BACKSPACE] BOARD", 4.0f);
            return true;
        }

        public void BoardBus()
        {
            if (!IsOnFoot) return;
            IsOnFoot = false;
            if (bus != null) bus.playerOnFoot = false;
            if (rig != null)
            {
                rig.playerOnFoot = false;
                rig.SetDriverDoorOpen(false);
                rig.ResetCameraViewAndZoom();
            }
            if (driverRoot != null) driverRoot.SetActive(false);
            rig?.ShowHudToast("BACK IN DRIVER SEAT", 1.8f);
        }

        private void EnsureDriverAvatar()
        {
            if (driverRoot != null) return;
            driverRoot = new GameObject("ENA_PlayerDriver_OnFoot");
            cc = driverRoot.AddComponent<CharacterController>();
            cc.radius = 0.28f;
            cc.height = 1.72f;
            cc.center = new Vector3(0f, 0.86f, 0f);
            cc.stepOffset = 0.45f;
            cc.slopeLimit = 48f;

            var prefab = Resources.Load<GameObject>("RealHumans/Kenya_Player_Driver_Rigged")
                      ?? Resources.Load<GameObject>("RealHumans/Kenya_Conductor_Makanga")
                      ?? Resources.Load<GameObject>("RealHumans/Kenya_Pax_Walking_0");
            if (prefab != null)
            {
                var inst = Instantiate(prefab, driverRoot.transform, false);
                inst.name = "DriverVisual";
                inst.transform.localScale = Vector3.one * 0.96f;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
                foreach (var tr in inst.GetComponentsInChildren<Transform>(true))
                    if (tr.name.IndexOf("Icosphere", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        tr.gameObject.SetActive(false);
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = true;
                    if (r is SkinnedMeshRenderer smr) { smr.quality = SkinQuality.Bone2; smr.updateWhenOffscreen = false; }
                }
                EnaCoachCockpitPropsAndUniform.ApplyEnaCoachUniform(inst, isSeated: false);
            }
            driverAnim = driverRoot.AddComponent<KenyaPedestrianAI>();
            driverAnim.mode = KenyaPedestrianAI.BehaviorMode.BusStageWaiter;
            KenyaPedestrianAI.BindSkeletalBones(driverRoot, driverAnim);
        }

        private void Update()
        {
            if (bus == null) return;
            bool modalOpen = EnaCoachUpgradeAndEconomy.AnyModalOpenStatic || EnaCoachKenyaMapBridge.IsFullMapOpenStatic || (rig != null && rig.IsJobBoardOpen);

            bool backspaceDown = false, enterDown = false, interactDown = false, camDown = false, doorDown = false, lugDown = false;
            bool shiftHeld = false;
            Vector2 move = Vector2.zero;
            Vector2 mouseDelta = Vector2.zero;
            bool rmb = false, lmb = false;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                backspaceDown = kb.backspaceKey.wasPressedThisFrame;
                enterDown = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                interactDown = kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
                camDown = kb.cKey.wasPressedThisFrame;
                doorDown = kb.oKey.wasPressedThisFrame;
                lugDown = kb.yKey.wasPressedThisFrame;
                shiftHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                mouseDelta = mouse.delta.ReadValue();
                rmb = mouse.rightButton.isPressed;
                lmb = mouse.leftButton.isPressed;
                float sc = mouse.scroll.ReadValue().y;
                if (IsOnFoot && !modalOpen && Mathf.Abs(sc) > 0.01f)
                {
                    float ticks = Mathf.Abs(sc) >= 24f ? sc / 120f : sc;
                    camDist = Mathf.Clamp(camDist - ticks * 0.4f, 1.8f, 6.2f);
                }
            }
#else
            backspaceDown = Input.GetKeyDown(KeyCode.Backspace);
            enterDown = Input.GetKeyDown(KeyCode.Return);
            interactDown = Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space);
            camDown = Input.GetKeyDown(KeyCode.C);
            doorDown = Input.GetKeyDown(KeyCode.O);
            lugDown = Input.GetKeyDown(KeyCode.Y);
            shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            mouseDelta = new Vector2(Input.GetAxis("Mouse X") * 12f, Input.GetAxis("Mouse Y") * 12f);
            rmb = Input.GetMouseButton(1);
            lmb = Input.GetMouseButton(0);
#endif

            if (modalOpen) return;

            if (!IsOnFoot)
            {
                // [BACKSPACE] always exits when stopped; [ENTER] exits when stopped and NOT inside a service garage bay
                bool inGarage = KenyaServiceGarageZone.ActivePlayerGarage != null;
                if (backspaceDown || (enterDown && !inGarage && bus.CurrentSpeedKmh < 2.5f))
                    TryExitBus();
                return;
            }

            if (camDown) FirstPerson = !FirstPerson;
            if (doorDown && Vector3.Distance(driverRoot.transform.position, bus.transform.position) < 10.5f)
                bus.ToggleDoor();
            if (lugDown && Vector3.Distance(driverRoot.transform.position, bus.transform.position) < 10.5f)
                bus.ToggleLuggage();

            // Mouse/touchpad look (drag or engaged free-look)
            bool freeLook = rig != null && rig.ets2MouseLook;
            if (lmb && mouseDelta.sqrMagnitude > 2f) lmbDragging = true;
            if (!lmb) lmbDragging = false;
            if ((rmb || lmbDragging || freeLook) && mouseDelta.sqrMagnitude < 4000f)
            {
                float sens = (rmb || lmbDragging) ? 0.30f : 0.16f;
                camYaw += mouseDelta.x * sens;
                camPitch = Mathf.Clamp(camPitch - mouseDelta.y * (sens * 0.7f), FirstPerson ? -55f : -10f, 58f);
            }

            // Camera-relative smooth walk / jog
            float dt = Time.deltaTime;
            if (move.sqrMagnitude > 1f) move.Normalize();
            Quaternion yawQ = Quaternion.Euler(0f, camYaw, 0f);
            Vector3 wishDir = yawQ * new Vector3(move.x, 0f, move.y);
            float spd = shiftHeld ? 5.2f : 2.65f;
            if (cc.isGrounded && vertVel < 0f) vertVel = -1.5f;
            else vertVel -= 18f * dt;

            Vector3 vel = wishDir * spd + Vector3.up * vertVel;
            cc.Move(vel * dt);

            bool moving = move.sqrMagnitude > 0.04f;
            if (moving && wishDir.sqrMagnitude > 0.001f)
                driverRoot.transform.rotation = Quaternion.Slerp(driverRoot.transform.rotation, Quaternion.LookRotation(wishDir, Vector3.up), dt * 11f);
            else if (FirstPerson)
                driverRoot.transform.rotation = Quaternion.Slerp(driverRoot.transform.rotation, yawQ, dt * 14f);

            driverAnim?.SetLoaderState(active: true, walking: moving, carrying: false, raiseHandAllClear: false);

            EvaluateContextualInteractable();
            if (backspaceDown) { BoardBus(); return; }
            if ((enterDown || interactDown) && activeInteractAction != null)
            {
                activeInteractAction.Invoke();
                return;
            }
            if (enterDown) BoardBus();
        }

        private void LateUpdate()
        {
            if (!IsOnFoot || driverRoot == null) return;
            var cam = Camera.main;
            if (cam == null) return;

            var vis = driverRoot.transform.Find("DriverVisual");
            if (vis != null && vis.gameObject.activeSelf == FirstPerson)
                vis.gameObject.SetActive(!FirstPerson);

            Vector3 eye = driverRoot.transform.position + Vector3.up * 1.56f;
            Quaternion q = Quaternion.Euler(camPitch, camYaw, 0f);
            if (FirstPerson)
            {
                cam.transform.SetPositionAndRotation(eye, q);
                cam.fieldOfView = 70f;
            }
            else
            {
                Vector3 pivot = driverRoot.transform.position + Vector3.up * 1.48f + (Quaternion.Euler(0f, camYaw, 0f) * Vector3.right) * 0.34f;
                Vector3 desired = pivot - (q * Vector3.forward) * camDist;
                if (Physics.Linecast(pivot, desired, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
                    desired = hit.point + hit.normal * 0.22f;
                cam.transform.position = desired;
                cam.transform.LookAt(pivot + (q * Vector3.forward) * 4f);
                cam.fieldOfView = 60f;
            }
        }

        private void EvaluateContextualInteractable()
        {
            activePrompt = "";
            activeInteractAction = null;
            Vector3 p = driverRoot.transform.position;

            // 1. Station Manager
            for (int i = 0; i < EnaStationManagerTag.All.Count; i++)
            {
                var mgr = EnaStationManagerTag.All[i];
                if (mgr == null || !mgr.gameObject.activeInHierarchy) continue;
                if ((mgr.transform.position - p).sqrMagnitude <= 4.2f * 4.2f)
                {
                    activePrompt = "[E] TALK TO STATION MANAGER (PARCELS & DISPATCH)";
                    activeInteractAction = () => EnaCoachUpgradeAndEconomy.Instance?.OpenStationManager(mgr.stage);
                    return;
                }
            }
            // 2. Bus Washer
            for (int i = 0; i < EnaStationWasherAI.All.Count; i++)
            {
                var w = EnaStationWasherAI.All[i];
                if (w == null || !w.gameObject.activeInHierarchy) continue;
                if ((w.transform.position - p).sqrMagnitude <= 4.2f * 4.2f)
                {
                    activePrompt = "[E] ASK WASHER TO CLEAN BUS (KES 200)";
                    activeInteractAction = () =>
                    {
                        w.BeginWash(bus.transform, force: true, chargeFee: true);
                        rig?.ShowHudToast("WASHER CLEANING YOUR ENA COACH!", 2.2f);
                    };
                    return;
                }
            }
            // 3. Service Garage
            for (int i = 0; i < KenyaServiceGarageZone.All.Count; i++)
            {
                var g = KenyaServiceGarageZone.All[i];
                if (g == null) continue;
                Vector3 bay = g.transform.TransformPoint(g.bayLocalCenter);
                if ((bay - p).sqrMagnitude <= 12.5f * 12.5f)
                {
                    activePrompt = $"[E] OPEN {g.garageName}";
                    activeInteractAction = () => EnaCoachUpgradeAndEconomy.Instance?.OpenGarage(g);
                    return;
                }
            }
            // 4. Coach Driver or Passenger Door
            Vector3 drvDoor = bus.transform.TransformPoint(new Vector3(1.45f, 0.8f, 5.25f));
            Vector3 paxDoor = bus.transform.TransformPoint(new Vector3(-1.45f, 0.8f, 5.25f));
            if ((drvDoor - p).sqrMagnitude <= 4.0f * 4.0f || (paxDoor - p).sqrMagnitude <= 4.0f * 4.0f)
            {
                activePrompt = "[ENTER / E] BOARD ENA COACH  •  [O] DOOR  •  [Y] LUGGAGE BAY";
                activeInteractAction = BoardBus;
            }
        }

        public void DrawOnFootHud(GUIStyle panel, GUIStyle btnAmber, GUIStyle btnOff)
        {
            if (!IsOnFoot || EnaCoachUpgradeAndEconomy.AnyModalOpenStatic) return;
            if (!string.IsNullOrEmpty(activePrompt))
            {
                float w = 440f;
                GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height - 104f, w, 30f),
                    $"<size=12><color=#42FF7A><b>{activePrompt}</b></color></size>", panel);
            }
            float bx = (Screen.width - 280f) * 0.5f;
            if (GUI.Button(new Rect(bx, Screen.height - 68f, 136f, 28f), "BOARD BUS [BKSP]", btnAmber)) BoardBus();
            if (GUI.Button(new Rect(bx + 144f, Screen.height - 68f, 136f, 28f), FirstPerson ? "VIEW: 1ST [C]" : "VIEW: 3RD [C]", btnOff)) FirstPerson = !FirstPerson;
        }
    }
}
