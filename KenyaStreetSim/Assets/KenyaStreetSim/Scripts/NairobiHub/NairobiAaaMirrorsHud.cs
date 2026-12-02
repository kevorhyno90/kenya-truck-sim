using KenyaStreetSim.RealWorld;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Pillar 3B (ETS2 Virtual Real-Time Left & Right Rear-View Side Mirrors — [F2] Toggle!):
    /// - Press [F2] anytime (or automatically shown in [1] ETS2 Cockpit View!) to display crisp
    ///   real-time Left & Right coach side-mirror feeds framed in sleek ETS2 bezels.
    /// - Throttled alternating-frame rendering (256x384 RenderTextures, farClip 220 m, no post-processing)
    ///   gives authentic overtaking & curb-clearance visibility with virtually zero GPU frame cost!
    /// </summary>
    public sealed class NairobiAaaMirrorsHud : MonoBehaviour
    {
        public static NairobiAaaMirrorsHud Instance { get; private set; }

        public bool MirrorsEnabled { get; private set; }
        private bool userToggledManually;

        private Canvas mirrorCanvas;
        private GameObject mirrorGroup;
        private Camera camLeft;
        private Camera camRight;
        private RenderTexture rtLeft;
        private RenderTexture rtRight;
        private int renderFrameTick;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (rtLeft != null) { rtLeft.Release(); Destroy(rtLeft); }
            if (rtRight != null) { rtRight.Release(); Destroy(rtRight); }
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            BuildMirrorsRigAndUi();
            SetMirrorsActive(false);
        }

        private void BuildMirrorsRigAndUi()
        {
            rtLeft = new RenderTexture(256, 384, 16, RenderTextureFormat.Default) { name = "ETS2_MirrorLeftRT" };
            rtRight = new RenderTexture(256, 384, 16, RenderTextureFormat.Default) { name = "ETS2_MirrorRightRT" };

            camLeft = CreateMirrorCam("ETS2_MirrorCam_Left", rtLeft);
            camRight = CreateMirrorCam("ETS2_MirrorCam_Right", rtRight);

            var cGo = new GameObject("ETS2_MirrorsCanvas");
            cGo.transform.SetParent(transform, false);
            mirrorCanvas = cGo.AddComponent<Canvas>();
            mirrorCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            mirrorCanvas.sortingOrder = 18;
            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            mirrorGroup = new GameObject("MirrorsContainer");
            mirrorGroup.transform.SetParent(cGo.transform, false);
            var grt = mirrorGroup.AddComponent<RectTransform>();
            grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one;
            grt.offsetMin = Vector2.zero; grt.offsetMax = Vector2.zero;

            // Left Mirror (Left-Mid Edge cleanly below Wallet card!)
            CreateMirrorBezel(mirrorGroup.transform, "LeftMirror", new Vector2(0f, 1f), new Vector2(16f, -150f), new Vector2(0f, 1f), rtLeft, "L-MIRROR [F2]");
            // Right Mirror (Right-Mid Edge cleanly below Top Telemetry!)
            CreateMirrorBezel(mirrorGroup.transform, "RightMirror", new Vector2(1f, 1f), new Vector2(-16f, -150f), new Vector2(1f, 1f), rtRight, "R-MIRROR [F2]");
        }

        private Camera CreateMirrorCam(string camName, RenderTexture rt)
        {
            var go = new GameObject(camName);
            go.transform.SetParent(transform, false);
            var c = go.AddComponent<Camera>();
            c.targetTexture = rt;
            c.fieldOfView = 52f;
            c.nearClipPlane = 0.35f;
            c.farClipPlane = 210f;
            c.allowHDR = false;
            c.allowMSAA = false;
            c.depth = -5f;
            c.enabled = false; // Manual alternating-frame Render() for rock-solid FPS!
            return c;
        }

        private static void CreateMirrorBezel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 pivot, RenderTexture rt, string title)
        {
            var frame = new GameObject(name);
            frame.transform.SetParent(parent, false);
            var rtF = frame.AddComponent<RectTransform>();
            rtF.anchorMin = anchor; rtF.anchorMax = anchor; rtF.pivot = pivot;
            rtF.anchoredPosition = pos;
            rtF.sizeDelta = new Vector2(174f, 260f);
            var bg = frame.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.09f, 0.14f, 0.94f);

            var rawGo = new GameObject("MirrorFeed");
            rawGo.transform.SetParent(frame.transform, false);
            var rtRaw = rawGo.AddComponent<RectTransform>();
            rtRaw.anchorMin = Vector2.zero; rtRaw.anchorMax = Vector2.one;
            rtRaw.offsetMin = new Vector2(5f, 24f); rtRaw.offsetMax = new Vector2(-5f, -5f);
            var raw = rawGo.AddComponent<RawImage>();
            raw.texture = rt;
            // Flip U horizontally like a real rear-view mirror!
            raw.uvRect = new Rect(1f, 0f, -1f, 1f);

            var lblGo = new GameObject("Lbl");
            lblGo.transform.SetParent(frame.transform, false);
            var rtL = lblGo.AddComponent<RectTransform>();
            rtL.anchorMin = new Vector2(0f, 0f); rtL.anchorMax = new Vector2(1f, 0f);
            rtL.pivot = new Vector2(0.5f, 0f);
            rtL.anchoredPosition = new Vector2(0f, 3f);
            rtL.sizeDelta = new Vector2(0f, 18f);
            var tmp = lblGo.AddComponent<TextMeshProUGUI>();
            tmp.text = title;
            tmp.fontSize = 11f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = new Color(0.45f, 0.88f, 1f);
            tmp.alignment = TextAlignmentOptions.Center;
        }

        public void ToggleMirrors()
        {
            userToggledManually = true;
            SetMirrorsActive(!MirrorsEnabled);
            KenyaStreetAudio.Instance?.PlayUiClick();
            KenyaRealWorldDriveController.ShowGlobalToast(
                MirrorsEnabled ? "ETS2 VIRTUAL SIDE MIRRORS [F2]: ON" : "ETS2 VIRTUAL SIDE MIRRORS [F2]: OFF");
        }

        public void SetMirrorsActive(bool on)
        {
            MirrorsEnabled = on;
            if (mirrorGroup != null) mirrorGroup.SetActive(on);
        }

        private void LateUpdate()
        {
            if (WasF2Pressed()) ToggleMirrors();

            // Auto-hide mirrors cleanly while full-screen overlays (Garage / Full Map / Sacco HQ) are open!
            bool overlayOpen = (NairobiHubController.Instance != null && NairobiHubController.Instance.IsFullMapOpen)
                            || (KenyaBussidGarageUI.Instance != null && KenyaBussidGarageUI.Instance.IsGarageOpen)
                            || (NairobiSaccoCareerManager.Instance != null && NairobiSaccoCareerManager.Instance.IsOpen);

            var streetCam = NairobiHubController.Instance?.streetCamera;
            if (!userToggledManually && streetCam != null)
            {
                // Auto-enable virtual ETS2 mirrors whenever the player enters Cockpit View!
                bool wantAuto = streetCam.CurrentMode == KenyaStreetCamera.CameraMode.CockpitRHD;
                if (MirrorsEnabled != wantAuto) SetMirrorsActive(wantAuto);
            }

            if (mirrorGroup != null) mirrorGroup.SetActive(MirrorsEnabled && !overlayOpen);
            if (!MirrorsEnabled || overlayOpen) return;

            var veh = KenyaRealWorldDriveController.ActiveVehicleStatic;
            if (veh == null) return;

            Transform vt = veh.transform;
            float zOff = veh.isCoach ? 5.15f : 2.35f;
            float xOff = veh.isCoach ? 1.56f : 1.18f;
            float yOff = veh.isCoach ? 2.48f : 1.85f;

            // Alternate Left/Right mirror camera renders across frames (~30 Hz each, zero FPS drop!)
            renderFrameTick++;
            if ((renderFrameTick & 1) == 0 && camLeft != null)
            {
                camLeft.transform.position = vt.TransformPoint(new Vector3(-xOff, yOff, zOff));
                camLeft.transform.rotation = Quaternion.LookRotation(-vt.forward * 0.96f - vt.right * 0.24f - vt.up * 0.08f, Vector3.up);
                camLeft.Render();
            }
            else if (camRight != null)
            {
                camRight.transform.position = vt.TransformPoint(new Vector3(+xOff, yOff, zOff));
                camRight.transform.rotation = Quaternion.LookRotation(-vt.forward * 0.96f + vt.right * 0.24f - vt.up * 0.08f, Vector3.up);
                camRight.Render();
            }
        }

        private static bool WasF2Pressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.f2Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F2);
#endif
        }
    }
}
