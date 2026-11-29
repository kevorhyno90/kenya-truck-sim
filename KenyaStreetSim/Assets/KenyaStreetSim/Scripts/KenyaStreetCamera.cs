using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim
{
    /// <summary>
    /// BUSSID + ETS2 Pro Camera Rig:
    /// 1) 360° Free-Orbit Chase Camera (Left or Right mouse drag orbits freely at ALL angles without snapping back + scroll zoom!)
    /// 2) Automatic Door-Open Boarding Camera (when you press Door Open [O] while stopped, smoothly angles outside the open door &
    ///    luggage bay so you watch passengers get down, board & station helper load bags — switches right back when you close the door!)
    /// 3) Real ETS2 Driver Cockpit View (looking over the sculpted backlit 3D Scania/MAN dashboard, live needles & wheel!)
    /// 4) Passenger Cabin View, Front Showcase Cam, Highway Dashcam, and Wheel/Suspension Spring View!
    /// </summary>
    public class KenyaStreetCamera : MonoBehaviour
    {
        public enum CameraMode { ChaseOrbit, CockpitRHD, PassengerCabin, FrontShowcase, DashcamBumper, AxleStreet }

        [Header("Chase Rig")]
        public float chaseDistance = 14.2f;
        public float chaseHeight = 4.05f;
        public float chaseLookHeight = 2.05f;
        public float positionSmooth = 8.5f;
        public float rotationSmooth = 9.5f;

        [Header("Title Backdrop Orbit")]
        public float titleOrbitRadius = 14.5f;
        public float titleOrbitHeight = 3.9f;
        public float titleOrbitSpeedDeg = 4.2f;

        public CameraMode CurrentMode { get; private set; } = CameraMode.ChaseOrbit;
        public bool IsInDoorBoardingView { get; private set; }

        private Camera cam;
        private KenyaStreetVehicle targetVehicle;
        private float orbitYawOffset;
        private float orbitPitchOffset = 8f;
        private float cockpitLookYaw;
        private float cockpitLookPitch;
        private float smoothedChaseYaw;
        private float chaseYawVel;
        private bool hasChaseYaw;
        private float titleAnglePhase;
        private float shakeMagnitude;
        private float shakeTimer;
        private bool userManuallyOrbitingDuringDoor;
        private float reverseCamBlend;

        private void Awake()
        {
            cam = GetComponent<Camera>();
        }

        public void SetTarget(KenyaStreetVehicle vehicle)
        {
            targetVehicle = vehicle;
            if (vehicle != null)
            {
                if (vehicle.isCoach)
                {
                    chaseDistance = 14.2f;
                    chaseHeight = 4.05f;
                    chaseLookHeight = 2.05f;
                }
                else
                {
                    chaseDistance = 11.2f;
                    chaseHeight = 3.45f;
                    chaseLookHeight = 1.80f;
                }
            }
        }

        public void CycleMode()
        {
            CurrentMode = (CameraMode)(((int)CurrentMode + 1) % 6);
            orbitYawOffset = 0f;
            orbitPitchOffset = 8f;
            cockpitLookYaw = 0f;
            cockpitLookPitch = 0f;
            KenyaStreetAudio.Instance?.PlayUiClick();
            if (StreetGameLoop.Instance != null && StreetGameLoop.Instance.hud != null)
            {
                string label = CurrentMode switch
                {
                    CameraMode.ChaseOrbit => "360° Free Orbit Camera (Drag Mouse to Admire Any Angle, Scroll Zoom, [Home] Reset)",
                    CameraMode.CockpitRHD => "ETS2 Driver Cockpit (Real 3D Dashboard & Live Gauges)",
                    CameraMode.PassengerCabin => "BUSSID Passenger Cabin View (See Seated Pax!)",
                    CameraMode.FrontShowcase => "Bus Front Moving Showcase Cam",
                    CameraMode.DashcamBumper => "Highway Dashcam View",
                    _ => "Wheel & Air-Ride Suspension Spring View"
                };
                StreetGameLoop.Instance.hud.ShowToast($"Camera: {label}");
            }
        }

        public void SetMode(CameraMode mode)
        {
            CurrentMode = mode;
            orbitYawOffset = 0f;
            orbitPitchOffset = 8f;
        }

        public void RecenterOrbit()
        {
            orbitYawOffset = 0f;
            orbitPitchOffset = 8f;
            userManuallyOrbitingDuringDoor = false;
        }

        public void SnapToTarget()
        {
            if (targetVehicle == null && StreetGameLoop.Instance != null)
                targetVehicle = StreetGameLoop.Instance.ActiveVehicle;
            if (targetVehicle == null) return;

            orbitYawOffset = 0f;
            orbitPitchOffset = 8f;
            IsInDoorBoardingView = false;
            switch (CurrentMode)
            {
                case CameraMode.ChaseOrbit:
                    Transform t = targetVehicle.transform;
                    smoothedChaseYaw = t.eulerAngles.y;
                    chaseYawVel = 0f;
                    hasChaseYaw = true;
                    Quaternion orbitRot = Quaternion.Euler(orbitPitchOffset, smoothedChaseYaw, 0f);
                    Vector3 desiredPos = t.position + Vector3.up * chaseHeight - (orbitRot * Vector3.forward) * chaseDistance;
                    float groundH = KenyaNetworkData.GetElevationAt(desiredPos.x, desiredPos.z);
                    desiredPos.y = Mathf.Max(groundH + 1.4f, desiredPos.y);
                    transform.position = desiredPos;
                    Vector3 lookTarget = t.position + Vector3.up * chaseLookHeight + t.forward * 4.5f;
                    transform.rotation = Quaternion.LookRotation(lookTarget - transform.position, Vector3.up);
                    if (cam != null) cam.fieldOfView = 55f;
                    break;
                case CameraMode.CockpitRHD:
                    UpdateAnchorCamera(targetVehicle.cockpitCameraAnchor, 68f, allowFreeLook: true);
                    break;
                case CameraMode.PassengerCabin:
                    UpdatePassengerCabinCamera();
                    break;
                case CameraMode.FrontShowcase:
                    UpdateFrontShowcaseCamera(instant: true);
                    break;
                case CameraMode.DashcamBumper:
                    UpdateAnchorCamera(targetVehicle.bumperCameraAnchor, 64f);
                    break;
                case CameraMode.AxleStreet:
                    UpdateAnchorCamera(targetVehicle.axleCameraAnchor, 56f);
                    break;
            }
        }

        public void TriggerImpactShake(float intensity)
        {
            shakeMagnitude = Mathf.Max(shakeMagnitude, Mathf.Clamp(intensity * 0.45f, 0.12f, 0.55f));
            shakeTimer = 0.28f;
        }

        private void LateUpdate()
        {
            // Yield cleanly when 3D BUSSID Garage Showroom or Walk-Around Driver Mode owns the camera!
            if ((KenyaBussidGarageUI.Instance != null && KenyaBussidGarageUI.Instance.IsGarageOpen) ||
                (KenyaDriverWalkAround.Instance != null && KenyaDriverWalkAround.Instance.IsWalkingOutside))
            {
                return;
            }

            if (targetVehicle == null && StreetGameLoop.Instance != null)
                targetVehicle = StreetGameLoop.Instance.ActiveVehicle;
            if (targetVehicle == null) return;

            var state = StreetGameLoop.Instance != null
                ? StreetGameLoop.Instance.State
                : StreetGameLoop.RunState.Running;

            if (state == StreetGameLoop.RunState.Ready)
            {
                UpdateTitleOrbit();
                return;
            }

            if (state == StreetGameLoop.RunState.Running)
            {
                HandleCameraHotkeysAndOrbit();
            }

            // AUTOMATIC DOOR-OPEN BOARDING CAMERA:
            // When player opens passenger door [O] while stopped, smoothly angle outside the open left door & luggage bay
            // so you watch passengers stepping down/in & station helper loading suitcases — switches back when you close door!
            var dw = targetVehicle.GetComponent<KenyaVehicleDoorAndWipers>();
            bool doorOpenStopped = state == StreetGameLoop.RunState.Running && dw != null && dw.DoorOpen && targetVehicle.SpeedKmh < 5.5f;
            if (!doorOpenStopped)
            {
                userManuallyOrbitingDuringDoor = false;
            }
            IsInDoorBoardingView = doorOpenStopped && !userManuallyOrbitingDuringDoor && CurrentMode != CameraMode.CockpitRHD;

            if (IsInDoorBoardingView)
            {
                UpdateDoorBoardingCamera();
                ApplyShake();
                return;
            }

            switch (CurrentMode)
            {
                case CameraMode.ChaseOrbit:
                    UpdateChaseCamera();
                    break;
                case CameraMode.CockpitRHD:
                    UpdateAnchorCamera(targetVehicle.cockpitCameraAnchor, 68f, allowFreeLook: true);
                    break;
                case CameraMode.PassengerCabin:
                    UpdatePassengerCabinCamera();
                    break;
                case CameraMode.FrontShowcase:
                    UpdateFrontShowcaseCamera(instant: false);
                    break;
                case CameraMode.DashcamBumper:
                    UpdateAnchorCamera(targetVehicle.bumperCameraAnchor, 64f);
                    break;
                case CameraMode.AxleStreet:
                    UpdateAnchorCamera(targetVehicle.axleCameraAnchor, 56f);
                    break;
            }

            ApplyShake();
        }

        private void UpdateDoorBoardingCamera()
        {
            Transform t = targetVehicle.transform;
            // Clean pillar-free concourse angle right beside the OPEN PASSENGER DOOR, OPEN LUGGAGE BAY,
            // waiting/alighting passengers & Station Luggage Helper!
            Vector3 desiredPos = t.position - t.right * 4.85f + t.forward * 6.35f + Vector3.up * 2.38f;
            float groundH = KenyaNetworkData.GetElevationAt(desiredPos.x, desiredPos.z);
            desiredPos.y = Mathf.Max(groundH + 1.4f, desiredPos.y);

            Vector3 lookTarget = t.position - t.right * 1.15f + t.forward * 1.15f + Vector3.up * 1.42f;
            Quaternion desiredRot = Quaternion.LookRotation(lookTarget - desiredPos, Vector3.up);

            float alpha = 1f - Mathf.Exp(-6.5f * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desiredPos, alpha);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, alpha);
            if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 52f, Time.deltaTime * 5f);
        }

        private void UpdateTitleOrbit()
        {
            titleAnglePhase += (titleOrbitSpeedDeg * Mathf.Deg2Rad) * Time.unscaledDeltaTime;
            float yawDeg = 152f + Mathf.Sin(titleAnglePhase) * 20f;
            float rad = yawDeg * Mathf.Deg2Rad;
            Vector3 pivot = targetVehicle.transform.position + Vector3.up * 2.1f + targetVehicle.transform.forward * 2.4f;
            Vector3 offset = new Vector3(Mathf.Sin(rad) * titleOrbitRadius, titleOrbitHeight, Mathf.Cos(rad) * titleOrbitRadius);
            transform.position = pivot + offset;
            transform.LookAt(targetVehicle.transform.position + new Vector3(1.8f, 2.6f, 28f));
            if (cam != null) cam.fieldOfView = 52f;
        }

        private void HandleCameraHotkeysAndOrbit()
        {
            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.cKey.wasPressedThisFrame) CycleMode();
                if (kb.homeKey.wasPressedThisFrame) RecenterOrbit();
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                bool dragging = mouse.rightButton.isPressed || (mouse.leftButton.isPressed && !pointerOverUi);
                if (CurrentMode == CameraMode.ChaseOrbit)
                {
                    if (dragging)
                    {
                        Vector2 delta = mouse.delta.ReadValue();
                        if (delta.sqrMagnitude > 0.01f)
                        {
                            orbitYawOffset = Mathf.Repeat(orbitYawOffset + delta.x * 0.34f + 180f, 360f) - 180f;
                            orbitPitchOffset = Mathf.Clamp(orbitPitchOffset - delta.y * 0.22f, -6f, 46f);
                            if (IsInDoorBoardingView) userManuallyOrbitingDuringDoor = true;
                        }
                    }
                    // Free 360° orbit STAYS at the angle you picked so you can admire the bus moving from any side!
                    // Tap [Home] or cycle [C] anytime to snap straight behind the bus again!
                    float scroll = mouse.scroll.ReadValue().y;
                    if (!pointerOverUi && Mathf.Abs(scroll) > 0.01f)
                    {
                        chaseDistance = Mathf.Clamp(chaseDistance - scroll * 0.018f, 7.2f, 26f);
                    }
                }
                else if (CurrentMode == CameraMode.CockpitRHD || CurrentMode == CameraMode.PassengerCabin)
                {
                    if (dragging)
                    {
                        Vector2 delta = mouse.delta.ReadValue();
                        cockpitLookYaw = Mathf.Clamp(cockpitLookYaw + delta.x * 0.28f, -155f, 155f);
                        cockpitLookPitch = Mathf.Clamp(cockpitLookPitch - delta.y * 0.20f, -24f, 34f);
                    }
                }
            }
#else
            if (Input.GetKeyDown(KeyCode.C)) CycleMode();
            if (Input.GetKeyDown(KeyCode.Home)) RecenterOrbit();
            bool dragging = Input.GetMouseButton(1) || (Input.GetMouseButton(0) && !pointerOverUi);
            if (CurrentMode == CameraMode.ChaseOrbit && dragging)
            {
                orbitYawOffset = Mathf.Repeat(orbitYawOffset + Input.GetAxis("Mouse X") * 3.4f + 180f, 360f) - 180f;
                orbitPitchOffset = Mathf.Clamp(orbitPitchOffset - Input.GetAxis("Mouse Y") * 2.2f, -6f, 46f);
            }
#endif
        }

        private void UpdateChaseCamera()
        {
            Transform t = targetVehicle.transform;
            Vector3 flatFwd = new Vector3(t.forward.x, 0f, t.forward.z);
            float targetYaw = flatFwd.sqrMagnitude > 0.001f
                ? Mathf.Atan2(flatFwd.x, flatFwd.z) * Mathf.Rad2Deg
                : t.eulerAngles.y;

            if (!hasChaseYaw)
            {
                smoothedChaseYaw = targetYaw;
                chaseYawVel = 0f;
                hasChaseYaw = true;
            }
            else
            {
                float smoothTime = Mathf.Lerp(0.24f, 0.14f, Mathf.Clamp01(targetVehicle.SpeedKmh / 75f));
                smoothedChaseYaw = Mathf.SmoothDampAngle(smoothedChaseYaw, targetYaw, ref chaseYawVel, smoothTime);
            }

            // Automatic BUSSID/ETS2 Rear-View Reverse Chase Blend:
            // When reversing without manual mouse orbit, smoothly swing camera to look cleanly over the rear bumper & behind the bus!
            bool autoReverseAngle = targetVehicle.IsReversingActive && Mathf.Abs(orbitYawOffset) < 12f;
            reverseCamBlend = Mathf.MoveTowards(reverseCamBlend, autoReverseAngle ? 1f : 0f, Time.deltaTime * 2.6f);

            float baseYaw = smoothedChaseYaw + orbitYawOffset;
            Quaternion orbitRot = Quaternion.Euler(orbitPitchOffset, baseYaw, 0f);
            // Pivot right around center of bus so 360° orbiting frames every side, front, roof, and wheels symmetrically!
            Vector3 busCenter = t.position + Vector3.up * chaseLookHeight;
            Vector3 normalPos = busCenter - (orbitRot * Vector3.forward) * chaseDistance + Vector3.up * 1.15f;
            Vector3 reversePos = t.position + t.forward * 7.8f + t.right * 2.4f + Vector3.up * 5.35f;
            Vector3 desiredPos = Vector3.Lerp(normalPos, reversePos, reverseCamBlend);
            float groundH = KenyaNetworkData.GetElevationAt(desiredPos.x, desiredPos.z);
            desiredPos.y = Mathf.Max(groundH + 1.25f, desiredPos.y);

            float posAlpha = 1f - Mathf.Exp(-Mathf.Max(10.5f, positionSmooth) * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desiredPos, posAlpha);

            // When centered behind bus look slightly ahead down the road; when reversing look clearly behind the rear bumper!
            float orbitFrac = Mathf.Clamp01(Mathf.Abs(orbitYawOffset) / 35f);
            Vector3 normalLook = busCenter + t.forward * Mathf.Lerp(4.2f, 0.3f, orbitFrac);
            Vector3 reverseLook = t.position - t.forward * 11.5f + Vector3.up * 1.15f;
            Vector3 lookTarget = Vector3.Lerp(normalLook, reverseLook, reverseCamBlend);
            Quaternion desiredLook = Quaternion.LookRotation(lookTarget - transform.position, Vector3.up);
            float rotAlpha = 1f - Mathf.Exp(-Mathf.Max(11.5f, rotationSmooth) * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredLook, rotAlpha);

            if (cam != null)
            {
                float targetFov = Mathf.Lerp(54f, 64f, Mathf.Clamp01(targetVehicle.SpeedKmh / 95f));
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Time.deltaTime * 4.5f);
            }
        }

        private void UpdateFrontShowcaseCamera(bool instant)
        {
            Transform t = targetVehicle.transform;
            float fwdDist = targetVehicle.isCoach ? 12.2f : 8.6f;
            float sideOff = targetVehicle.isCoach ? -2.35f : -1.85f;
            float height = targetVehicle.isCoach ? 2.28f : 1.85f;
            Vector3 desiredPos = t.position + t.forward * fwdDist + t.right * sideOff + Vector3.up * height;
            float groundH = KenyaNetworkData.GetElevationAt(desiredPos.x, desiredPos.z);
            desiredPos.y = Mathf.Max(groundH + 1.3f, desiredPos.y);

            Vector3 lookTarget = t.position + t.forward * (targetVehicle.isCoach ? 2.6f : 1.1f) + Vector3.up * (targetVehicle.isCoach ? 1.85f : 1.25f);
            Quaternion desiredLook = Quaternion.LookRotation(lookTarget - desiredPos, Vector3.up);

            if (instant)
                transform.SetPositionAndRotation(desiredPos, desiredLook);
            else
            {
                transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-positionSmooth * Time.deltaTime));
                transform.rotation = Quaternion.Slerp(transform.rotation, desiredLook, 1f - Mathf.Exp(-rotationSmooth * Time.deltaTime));
            }
            if (cam != null) cam.fieldOfView = 52f;
        }

        private void UpdatePassengerCabinCamera()
        {
            if (targetVehicle == null) return;
            Transform t = targetVehicle.transform;
            Vector3 localEye = targetVehicle.isCoach
                ? new Vector3(0.0f, 2.38f, -0.85f)
                : new Vector3(0.0f, 1.66f, -0.85f);
            transform.position = t.TransformPoint(localEye);
            transform.rotation = t.rotation * Quaternion.Euler(4f + cockpitLookPitch, cockpitLookYaw, 0f);
            if (cam != null) cam.fieldOfView = 72f;
        }

        private void UpdateAnchorCamera(Transform anchor, float fov, bool allowFreeLook = false)
        {
            if (anchor == null)
            {
                UpdateChaseCamera();
                return;
            }
            transform.position = anchor.position;
            transform.rotation = allowFreeLook
                ? anchor.rotation * Quaternion.Euler(cockpitLookPitch, cockpitLookYaw, 0f)
                : anchor.rotation;
            if (cam != null) cam.fieldOfView = fov;
        }

        private void ApplyShake()
        {
            if (shakeTimer <= 0f) return;
            shakeTimer -= Time.unscaledDeltaTime;
            float damp = Mathf.Clamp01(shakeTimer / 0.28f);
            transform.position += Random.insideUnitSphere * (shakeMagnitude * damp);
            if (shakeTimer <= 0f) shakeMagnitude = 0f;
        }
    }
}
