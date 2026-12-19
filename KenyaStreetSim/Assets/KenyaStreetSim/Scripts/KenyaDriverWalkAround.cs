using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim
{
    /// <summary>
    /// Classic Bus Simulator Indonesia (BUSSID) Driver Exit & Walk-Around Mode ([P] Key)!
    /// - Stop your bus/truck (< 4 km/h) and press [P] to step out onto the Kenyan road as your
    ///   REAL 49-bone rigged 3D Kenyan Coach Captain (loaded from Resources/RealHumans/Kenya_Player_Driver_Rigged).
    /// - Walk around your bus with WASD + Shift (sprint) + Mouse Orbit, inspect liveries/wheels/strobes,
    ///   watch real 3D passengers walk past you through the open bus door, refuel at petrol pumps,
    ///   and press [P] again to climb smoothly back into the driver's seat!
    /// </summary>
    public class KenyaDriverWalkAround : MonoBehaviour
    {
        public static KenyaDriverWalkAround Instance { get; private set; }

        public bool IsWalkingOutside { get; private set; }
        public Transform PlayerTransform => playerRoot;

        private Transform playerRoot;
        private CharacterController charController;
        private float verticalVel;
        private Transform visualModel;
        private Transform torsoBone, headBone;
        private Transform armL, foreL, armR, foreR;
        private Transform legL, shinL, legR, shinR;
        private Quaternion restTorso, restHead, restArmL, restForeL, restArmR, restForeR, restLegL, restShinL, restLegR, restShinR;
        private bool cachedRest;

        private float walkPhase;
        private float camYaw;
        private float camPitch = 14f;
        private float camDist = 3.8f;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void ToggleWalkAround()
        {
            var loop = StreetGameLoop.Instance;
            if (loop == null || loop.State != StreetGameLoop.RunState.Running || loop.ActiveVehicle == null) return;

            if (IsWalkingOutside)
            {
                BoardBackIntoVehicle(loop);
            }
            else
            {
                ExitVehicleToWalk(loop);
            }
        }

        private void ExitVehicleToWalk(StreetGameLoop loop)
        {
            var veh = loop.ActiveVehicle;
            if (veh.SpeedKmh > 5.0f)
            {
                loop.hud?.ShowToast("STOP VEHICLE FIRST (< 5 KM/H) TO STEP OUT [P]");
                return;
            }

            EnsurePlayerDriverModel();
            if (playerRoot == null) return;

            // Open the passenger door automatically as the captain steps out!
            var doorSys = veh.GetComponent<KenyaVehicleDoorAndWipers>();
            Vector3 exitPos;
            if (doorSys != null)
            {
                doorSys.SetDoorOpen(true, silent: false);
                exitPos = doorSys.GetDoorWorldPoint() - veh.transform.right * 1.45f;
            }
            else
            {
                exitPos = veh.transform.position - veh.transform.right * 2.85f + veh.transform.forward * 2.2f;
            }
            exitPos.y = SampleGroundHeight(exitPos) + 0.04f;

            playerRoot.gameObject.SetActive(true);
            if (charController != null) charController.enabled = false;
            playerRoot.position = exitPos;
            verticalVel = 0f;
            Vector3 faceBus = (veh.transform.position - exitPos);
            faceBus.y = 0f;
            if (faceBus.sqrMagnitude > 0.01f)
            {
                playerRoot.rotation = Quaternion.LookRotation(faceBus.normalized, Vector3.up);
                camYaw = playerRoot.eulerAngles.y;
            }
            if (charController != null) charController.enabled = true;

            IsWalkingOutside = true;
            KenyaStreetAudio.Instance?.PlayUiClick();
            loop.hud?.ShowToast("BUSSID WALK-AROUND MODE: WASD Walk • RMB Look • [O] Door • [P] Board Bus");
        }

        public void BoardBackIntoVehicle(StreetGameLoop loop)
        {
            if (!IsWalkingOutside) return;
            IsWalkingOutside = false;
            if (playerRoot != null) playerRoot.gameObject.SetActive(false);

            var veh = loop?.ActiveVehicle;
            var doorSys = veh != null ? veh.GetComponent<KenyaVehicleDoorAndWipers>() : null;
            if (doorSys != null && doorSys.DoorOpen)
            {
                doorSys.SetDoorOpen(false, silent: false);
            }
            KenyaStreetAudio.Instance?.PlayUiClick();
            loop?.hud?.ShowToast("BACK IN DRIVER SEAT — READY TO ROLL!");
        }

        private void Update()
        {
            var loop = StreetGameLoop.Instance;
            if (loop == null || loop.State != StreetGameLoop.RunState.Running)
            {
                if (IsWalkingOutside) BoardBackIntoVehicle(loop);
                return;
            }

            if ((KenyaBussidGarageUI.Instance != null && KenyaBussidGarageUI.Instance.IsGarageOpen) ||
                (KenyaBusCareerManager.Instance != null && KenyaBusCareerManager.Instance.IsOfficeOpen) ||
                (loop.routeMap != null && loop.routeMap.IsFullMapOpen))
            {
                return;
            }

            if (WasWalkTogglePressed())
            {
                ToggleWalkAround();
                return;
            }

            if (!IsWalkingOutside || playerRoot == null) return;

            UpdateWalkMovement();
        }

        private void LateUpdate()
        {
            if (!IsWalkingOutside || playerRoot == null) return;
            var cam = Camera.main;
            if (cam == null) return;

            Quaternion orbit = Quaternion.Euler(camPitch, camYaw, 0f);
            Vector3 pivot = playerRoot.position + Vector3.up * 1.48f;
            Vector3 desired = pivot - (orbit * Vector3.forward) * camDist;
            float gh = SampleGroundHeight(desired);
            desired.y = Mathf.Max(gh + 0.45f, desired.y);

            cam.transform.position = Vector3.Lerp(cam.transform.position, desired, Time.deltaTime * 12f);
            cam.transform.LookAt(pivot + Vector3.up * 0.08f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 58f, Time.deltaTime * 8f);
        }

        private void UpdateWalkMovement()
        {
            float moveX = 0f, moveZ = 0f;
            bool sprint = false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveZ += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveZ -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveX += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveX -= 1f;
                sprint = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed || mouse.leftButton.isPressed)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    camYaw += d.x * 0.25f;
                    camPitch = Mathf.Clamp(camPitch - d.y * 0.18f, -12f, 45f);
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    camDist = Mathf.Clamp(camDist - scroll * 0.008f, 2.2f, 7.0f);
            }
#else
            moveX = Input.GetAxisRaw("Horizontal");
            moveZ = Input.GetAxisRaw("Vertical");
            sprint = Input.GetKey(KeyCode.LeftShift);
            if (Input.GetMouseButton(1))
            {
                camYaw += Input.GetAxis("Mouse X") * 3.0f;
                camPitch = Mathf.Clamp(camPitch - Input.GetAxis("Mouse Y") * 2.0f, -12f, 45f);
            }
#endif

            Vector3 camFwd = Quaternion.Euler(0f, camYaw, 0f) * Vector3.forward;
            Vector3 camRight = Quaternion.Euler(0f, camYaw, 0f) * Vector3.right;
            Vector3 moveDir = (camFwd * moveZ + camRight * moveX);
            bool moving = moveDir.sqrMagnitude > 0.01f;

            // Real solid CharacterController physics: driver CANNOT walk through the bus, buildings, trees, bridges, or traffic!
            if (charController != null && charController.enabled)
            {
                Vector3 horizMotion = Vector3.zero;
                float speed = sprint ? 4.3f : 2.35f;
                if (moving)
                {
                    moveDir.Normalize();
                    horizMotion = moveDir * speed;
                    playerRoot.rotation = Quaternion.Slerp(playerRoot.rotation, Quaternion.LookRotation(moveDir, Vector3.up), Time.deltaTime * 10f);
                }

                if (charController.isGrounded && verticalVel < 0f)
                    verticalVel = -2.2f;
                else
                    verticalVel = Mathf.Max(-18f, verticalVel - 18f * Time.deltaTime);

                Vector3 totalMove = (horizMotion + Vector3.up * verticalVel) * Time.deltaTime;
                charController.Move(totalMove);

                // Safety floor clamp so captain never falls below terrain if stepping near seam
                float minGroundY = KenyaNetworkData.GetElevationAt(playerRoot.position.x, playerRoot.position.z) - 0.10f;
                if (playerRoot.position.y < minGroundY)
                {
                    charController.enabled = false;
                    playerRoot.position = new Vector3(playerRoot.position.x, minGroundY + 0.05f, playerRoot.position.z);
                    charController.enabled = true;
                    verticalVel = 0f;
                }

                if (moving) AnimateSkeletalWalk(speed);
                else AnimateSkeletalIdle();
            }
            else if (moving)
            {
                moveDir.Normalize();
                float speed = sprint ? 4.3f : 2.35f;
                Vector3 nextPos = playerRoot.position + moveDir * (speed * Time.deltaTime);
                nextPos.y = SampleGroundHeight(nextPos);
                playerRoot.position = nextPos;
                playerRoot.rotation = Quaternion.Slerp(playerRoot.rotation, Quaternion.LookRotation(moveDir, Vector3.up), Time.deltaTime * 10f);
                AnimateSkeletalWalk(speed);
            }
            else
            {
                AnimateSkeletalIdle();
            }
        }

        private void EnsurePlayerDriverModel()
        {
            if (playerRoot != null) return;

            var go = new GameObject("BUSSID_WalkAroundDriver");
            playerRoot = go.transform;

            charController = go.AddComponent<CharacterController>();
            charController.radius = 0.34f;
            charController.height = 1.72f;
            charController.center = new Vector3(0f, 0.86f, 0f);
            charController.stepOffset = 0.38f;
            charController.slopeLimit = 50f;
            charController.skinWidth = 0.04f;
            charController.minMoveDistance = 0.001f;

            var prefab = Resources.Load<GameObject>("RealHumans/Kenya_Player_Driver_Rigged");
            if (prefab != null)
            {
                var inst = Instantiate(prefab, playerRoot);
                inst.name = "KenyaCaptainRigged";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                visualModel = inst.transform;

                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                {
                    switch (t.name)
                    {
                        case "Torso": torsoBone = t; break;
                        case "Head": headBone = t; break;
                        case "UpperArm.L": armL = t; break;
                        case "LowerArm.L": foreL = t; break;
                        case "UpperArm.R": armR = t; break;
                        case "LowerArm.R": foreR = t; break;
                        case "UpperLeg.L": legL = t; break;
                        case "LowerLeg.L": shinL = t; break;
                        case "UpperLeg.R": legR = t; break;
                        case "LowerLeg.R": shinR = t; break;
                    }
                }
                CacheRestPose();
                EnaCoachCockpitPropsAndUniform.ApplyEnaCoachUniform(inst, isSeated: false);
                AnimateSkeletalIdle();
            }
            go.SetActive(false);
        }

        private void CacheRestPose()
        {
            if (cachedRest) return;
            cachedRest = true;
            if (torsoBone != null) restTorso = torsoBone.localRotation;
            if (headBone != null) restHead = headBone.localRotation;
            if (armL != null) restArmL = armL.localRotation;
            if (foreL != null) restForeL = foreL.localRotation;
            if (armR != null) restArmR = armR.localRotation;
            if (foreR != null) restForeR = foreR.localRotation;
            if (legL != null) restLegL = legL.localRotation;
            if (shinL != null) restShinL = shinL.localRotation;
            if (legR != null) restLegR = legR.localRotation;
            if (shinR != null) restShinR = shinR.localRotation;
        }

        private void AnimateSkeletalWalk(float speed)
        {
            walkPhase += Time.deltaTime * speed * 4.4f;
            float s = Mathf.Sin(walkPhase);
            float swing = s * 32f;
            float kneeL = Mathf.Max(0f, -s) * 34f;
            float kneeR = Mathf.Max(0f,  s) * 34f;

            ApplyWorldDelta(torsoBone, restTorso, 0f, 3f, s * 4.5f);
            ApplyWorldDelta(headBone, restHead, 0f, 0f, -s * 2.5f);
            ApplyWorldDelta(armL, restArmL,  82f, -swing * 0.72f, 0f);
            ApplyWorldDelta(armR, restArmR, -82f,  swing * 0.72f, 0f);
            ApplyWorldDelta(foreL, restForeL, 0f, -18f - Mathf.Max(0f, -s) * 14f, 0f);
            ApplyWorldDelta(foreR, restForeR, 0f, -18f - Mathf.Max(0f,  s) * 14f, 0f);
            ApplyWorldDelta(legL, restLegL, 0f,  swing, 0f);
            ApplyWorldDelta(legR, restLegR, 0f, -swing, 0f);
            ApplyWorldDelta(shinL, restShinL, 0f, kneeL, 0f);
            ApplyWorldDelta(shinR, restShinR, 0f, kneeR, 0f);
        }

        private void AnimateSkeletalIdle()
        {
            float breathe = Mathf.Sin(Time.time * 2.1f) * 2.0f;
            ApplyWorldDelta(torsoBone, restTorso, 0f, breathe * 0.5f, 0f);
            ApplyWorldDelta(headBone, restHead, 0f, 0f, Mathf.Sin(Time.time * 0.8f) * 8f);
            ApplyWorldDelta(armL, restArmL,  83f, -3f, 0f);
            ApplyWorldDelta(armR, restArmR, -83f, -3f, 0f);
            ApplyWorldDelta(foreL, restForeL, 0f, -12f, 0f);
            ApplyWorldDelta(foreR, restForeR, 0f, -12f, 0f);
            ApplyWorldDelta(legL, restLegL, 0f, 0f, 0f);
            ApplyWorldDelta(legR, restLegR, 0f, 0f, 0f);
            ApplyWorldDelta(shinL, restShinL, 0f, 0f, 0f);
            ApplyWorldDelta(shinR, restShinR, 0f, 0f, 0f);
        }

        private void ApplyWorldDelta(Transform bone, Quaternion restLocal, float rollZ, float pitchX, float yawY)
        {
            if (bone == null || bone.parent == null || playerRoot == null) return;
            Quaternion charDelta = Quaternion.Euler(pitchX, yawY, rollZ);
            Quaternion worldDelta = playerRoot.rotation * charDelta * Quaternion.Inverse(playerRoot.rotation);
            Quaternion parentWorld = bone.parent.rotation;
            bone.localRotation = Quaternion.Inverse(parentWorld) * worldDelta * parentWorld * restLocal;
        }

        private static float SampleGroundHeight(Vector3 pos)
        {
            // RaycastAll so we cleanly ignore the bus roof collider above us and plant feet squarely ON TOP of cabro sidewalks/curbs!
            var hits = Physics.RaycastAll(new Vector3(pos.x, pos.y + 4.0f, pos.z), Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.MinValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null) continue;
                if (h.collider.GetComponentInParent<KenyaStreetVehicle>() != null) continue;
                if (h.collider.GetComponentInParent<KenyaSplineTraffic>() != null) continue;
                if (h.point.y > bestY && h.point.y <= pos.y + 1.4f)
                {
                    bestY = h.point.y;
                }
            }
            if (bestY > float.MinValue + 1f) return bestY + 0.02f;
            return KenyaNetworkData.GetElevationAt(pos.x, pos.z) + 0.05f;
        }

        private static bool WasWalkTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.pKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.P);
#endif
        }
    }
}
