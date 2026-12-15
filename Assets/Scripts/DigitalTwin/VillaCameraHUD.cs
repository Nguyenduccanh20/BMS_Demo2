using UnityEngine;
using UnityEngine.UI;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// Điều khiển giao diện nút bấm chuyển đổi chế độ Camera Digital Twin & Nhân vật Chủ nhà (Góc nhìn 1 / Góc nhìn 3).
    /// Tự động nạp font hỗ trợ tiếng Việt có dấu sắc nét (Segoe UI / Arial) khi chạy.
    /// </summary>
    public class VillaCameraHUD : MonoBehaviour
    {
        [Header("Controller")]
        [SerializeField] private VillaDigitalTwinCameraController cameraController;

        [Header("Floor Cutaway Buttons")]
        [SerializeField] private Button btnOverview;
        [SerializeField] private Button btnFloor01;
        [SerializeField] private Button btnFloor02;
        [SerializeField] private Button btnFloor03;

        [Header("Homeowner & View Mode Buttons")]
        [SerializeField] private Button btnThirdPerson;
        [SerializeField] private Button btnFirstPerson;
        [SerializeField] private Button btnXRay;

        [Header("Status, Crosshair & Interaction Prompt")]
        [SerializeField] private Text statusText;
        [SerializeField] private GameObject walkthroughCrosshair;
        [SerializeField] private GameObject interactionPromptRoot;
        [SerializeField] private Text interactionPromptText;

        // Bảng màu Digital Twin sang trọng (Dark Slate + Gold + Emerald + Violet + Cyan)
        private static readonly Color ColIdleBg = new Color(0.12f, 0.16f, 0.23f, 0.92f);
        private static readonly Color ColIdleText = new Color(0.92f, 0.94f, 0.97f, 1f);
        private static readonly Color ColFloorActiveBg = new Color(0.83f, 0.65f, 0.28f, 1f);
        private static readonly Color ColFloorActiveText = new Color(0.08f, 0.10f, 0.14f, 1f);
        private static readonly Color ColTpsActiveBg = new Color(0.06f, 0.72f, 0.50f, 1f);
        private static readonly Color ColFpsActiveBg = new Color(0.95f, 0.52f, 0.16f, 1f);
        private static readonly Color ColXRayActiveBg = new Color(0.06f, 0.65f, 0.91f, 1f);

        private float _focusToastTimer;
        private string _focusToastMessage;
        private string _lastZoneLabel;
        private Font _runtimeVietnameseFont;

        private void Awake()
        {
            if (cameraController == null)
            {
                cameraController = FindFirstObjectByType<VillaDigitalTwinCameraController>();
            }

            ApplyVietnameseFont();
            BindButtonListeners();
        }

        private void OnEnable()
        {
            if (cameraController == null) return;
            cameraController.OnFloorModeChanged += HandleFloorModeChanged;
            cameraController.OnWalkthroughChanged += HandleWalkthroughChanged;
            cameraController.OnPerspectiveChanged += HandlePerspectiveChanged;
            cameraController.OnXRayChanged += HandleXRayChanged;
            cameraController.OnObjectFocused += HandleObjectFocused;
            cameraController.OnInteractionPromptChanged += HandleInteractionPromptChanged;
            RefreshVisualState();
        }

        private void OnDisable()
        {
            if (cameraController == null) return;
            cameraController.OnFloorModeChanged -= HandleFloorModeChanged;
            cameraController.OnWalkthroughChanged -= HandleWalkthroughChanged;
            cameraController.OnPerspectiveChanged -= HandlePerspectiveChanged;
            cameraController.OnXRayChanged -= HandleXRayChanged;
            cameraController.OnObjectFocused -= HandleObjectFocused;
            cameraController.OnInteractionPromptChanged -= HandleInteractionPromptChanged;
        }

        private void Update()
        {
            if (_focusToastTimer > 0f)
            {
                _focusToastTimer -= Time.unscaledDeltaTime;
                if (_focusToastTimer <= 0f)
                {
                    _focusToastMessage = null;
                    UpdateStatusBanner();
                }
            }

            // Tự động cập nhật tên khu vực (Ngoài đường / Sân vườn / Sảnh hiên / Tầng 1...) khi chủ nhà di chuyển
            if (cameraController != null && cameraController.IsWalkthroughActive && cameraController.Homeowner != null)
            {
                string zone = cameraController.Homeowner.CurrentZoneLabel;
                if (zone != _lastZoneLabel)
                {
                    _lastZoneLabel = zone;
                    UpdateStatusBanner();
                }
            }
        }

        public void WireReferences(
            VillaDigitalTwinCameraController controller,
            Button overview,
            Button floor1,
            Button floor2,
            Button floor3,
            Button thirdPerson,
            Button firstPerson,
            Button xray,
            Text status,
            GameObject crosshair,
            GameObject promptRoot,
            Text promptText)
        {
            cameraController = controller;
            btnOverview = overview;
            btnFloor01 = floor1;
            btnFloor02 = floor2;
            btnFloor03 = floor3;
            btnThirdPerson = thirdPerson;
            btnFirstPerson = firstPerson;
            btnXRay = xray;
            statusText = status;
            walkthroughCrosshair = crosshair;
            interactionPromptRoot = promptRoot;
            interactionPromptText = promptText;
        }

        private void BindButtonListeners()
        {
            if (btnOverview != null) btnOverview.onClick.AddListener(() => cameraController?.SetFloorMode(FloorCutawayMode.Overview));
            if (btnFloor01 != null) btnFloor01.onClick.AddListener(() => cameraController?.SetFloorMode(FloorCutawayMode.Floor01));
            if (btnFloor02 != null) btnFloor02.onClick.AddListener(() => cameraController?.SetFloorMode(FloorCutawayMode.Floor02));
            if (btnFloor03 != null) btnFloor03.onClick.AddListener(() => cameraController?.SetFloorMode(FloorCutawayMode.Floor03));
            if (btnThirdPerson != null) btnThirdPerson.onClick.AddListener(() => cameraController?.EnterWalkthrough(WalkthroughPerspective.ThirdPerson, lockCursorImmediately: false));
            if (btnFirstPerson != null) btnFirstPerson.onClick.AddListener(() => cameraController?.EnterWalkthrough(WalkthroughPerspective.FirstPerson, lockCursorImmediately: false));
            if (btnXRay != null) btnXRay.onClick.AddListener(() => cameraController?.ToggleXRayMode());
        }

        private void ApplyVietnameseFont()
        {
            _runtimeVietnameseFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Segoe UI Semibold", "Segoe UI", "Arial", "Tahoma" }, 20);

            if (_runtimeVietnameseFont == null) return;

            Text[] allTexts = GetComponentsInChildren<Text>(true);
            for (int i = 0; i < allTexts.Length; i++)
            {
                allTexts[i].font = _runtimeVietnameseFont;
            }
        }

        private void HandleFloorModeChanged(FloorCutawayMode _) => RefreshVisualState();
        private void HandleWalkthroughChanged(bool _) => RefreshVisualState();
        private void HandlePerspectiveChanged(WalkthroughPerspective _) => RefreshVisualState();
        private void HandleXRayChanged(bool _) => RefreshVisualState();

        private void HandleInteractionPromptChanged(string prompt)
        {
            bool show = cameraController != null && cameraController.IsWalkthroughActive && !string.IsNullOrEmpty(prompt);
            if (interactionPromptRoot != null)
            {
                interactionPromptRoot.SetActive(show);
            }
            if (interactionPromptText != null && show)
            {
                interactionPromptText.text = prompt;
            }
        }

        private void HandleObjectFocused(string objectName)
        {
            _focusToastMessage = $"Đang cận cảnh (2m): {objectName}   •   Kéo chuột để xoay quanh vật thể";
            _focusToastTimer = 4.0f;
            UpdateStatusBanner();
        }

        private void RefreshVisualState()
        {
            if (cameraController == null) return;

            bool inWalk = cameraController.IsWalkthroughActive;
            FloorCutawayMode mode = cameraController.CurrentFloorMode;
            WalkthroughPerspective persp = cameraController.CurrentPerspective;

            StyleButton(btnOverview, !inWalk && mode == FloorCutawayMode.Overview, ColFloorActiveBg, ColFloorActiveText);
            StyleButton(btnFloor01, !inWalk && mode == FloorCutawayMode.Floor01, ColFloorActiveBg, ColFloorActiveText);
            StyleButton(btnFloor02, !inWalk && mode == FloorCutawayMode.Floor02, ColFloorActiveBg, ColFloorActiveText);
            StyleButton(btnFloor03, !inWalk && mode == FloorCutawayMode.Floor03, ColFloorActiveBg, ColFloorActiveText);

            StyleButton(btnThirdPerson, inWalk && persp == WalkthroughPerspective.ThirdPerson, ColTpsActiveBg, ColFloorActiveText);
            StyleButton(btnFirstPerson, inWalk && persp == WalkthroughPerspective.FirstPerson, ColFpsActiveBg, ColFloorActiveText);
            StyleButton(btnXRay, cameraController.IsXRayActive, ColXRayActiveBg, ColFloorActiveText);

            if (walkthroughCrosshair != null)
            {
                // Tâm ngắm giữa màn hình hiển thị ở Góc nhìn thứ 1 (sẵn sàng cho bấm công tắc thiết bị)
                walkthroughCrosshair.SetActive(inWalk && persp == WalkthroughPerspective.FirstPerson);
            }

            HandleInteractionPromptChanged(cameraController.CurrentInteractionPrompt);
            UpdateStatusBanner();
        }

        private void UpdateStatusBanner()
        {
            if (statusText == null || cameraController == null) return;

            if (!string.IsNullOrEmpty(_focusToastMessage))
            {
                statusText.text = _focusToastMessage;
                return;
            }

            if (cameraController.IsWalkthroughActive)
            {
                string viewName = cameraController.CurrentPerspective == WalkthroughPerspective.ThirdPerson
                    ? "Chủ nhà (Góc nhìn thứ 3)"
                    : "Chủ nhà (Góc nhìn thứ 1 • 1.62m)";
                string zone = cameraController.Homeowner != null ? cameraController.Homeowner.CurrentZoneLabel : "";
                string zonePart = string.IsNullOrEmpty(zone) ? "" : $" [{zone}]";

                statusText.text = $"{viewName}{zonePart}  •  WASD: Đi  |  Chuột: Xoay  |  V: Đổi góc nhìn 1/3  |  E: Mở cổng/cửa  |  R: Về ngoài đường";
                return;
            }

            string floorLabel = cameraController.CurrentFloorMode switch
            {
                FloorCutawayMode.Overview => "Toàn cảnh",
                FloorCutawayMode.Floor01 => "Cắt lớp Tầng 1 (45°)",
                FloorCutawayMode.Floor02 => "Cắt lớp Tầng 2 (45°)",
                FloorCutawayMode.Floor03 => "Cắt lớp Tầng 3 (45°)",
                _ => "Toàn cảnh"
            };

            string xraySuffix = cameraController.IsXRayActive ? "  [X-Ray: BẬT]" : "";
            statusText.text = $"{floorLabel}{xraySuffix}  •  Kéo chuột: Xoay 360°  |  Cuộn: Zoom  |  Click đúp: Cận cảnh 2m  |  V/Tab: Điều khiển Chủ nhà";
        }

        private static void StyleButton(Button btn, bool active, Color activeBg, Color activeText)
        {
            if (btn == null) return;

            Image img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.color = active ? activeBg : ColIdleBg;
            }

            Text txt = btn.GetComponentInChildren<Text>();
            if (txt != null)
            {
                txt.color = active ? activeText : ColIdleText;
                txt.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
            }
        }
    }
}
