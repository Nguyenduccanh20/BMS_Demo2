using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace DigitalTwin.VillaCamera
{
    public enum FloorCutawayMode
    {
        Overview = 0,
        Floor01 = 1,
        Floor02 = 2,
        Floor03 = 3
    }

    /// <summary>
    /// Hệ thống Camera Digital Twin cho biệt thự NeoclassicalVilla_3Floors (Unity 6 + New Input System).
    /// Hỗ trợ đầy đủ:
    /// 1. Nhân vật Chủ nhà (Homeowner) bước từ ngoài đường -> qua cổng trượt -> vào sân -> lên tam cấp -> vào nhà
    ///    với 2 góc nhìn: Góc nhìn thứ 3 (TPS) & Góc nhìn thứ 1 (FPS - tầm mắt 1.62m), chuyển nhanh bằng phím [V] hoặc nút HUD.
    /// 2. Cắt lớp từng tầng (Toàn cảnh / Tầng 1 / Tầng 2 / Tầng 3) + Orbit 360° & Zoom mượt.
    /// 3. Chế độ Xuyên tường (X-Ray Mode - Alpha 0.15 cho tường bao ngoại thất mà không làm hỏng file Material gốc).
    /// 4. Chế độ Zoom cận cảnh (Double-click bất kỳ vật thể/thiết bị nào ở chế độ Orbit để bay mượt tới khoảng cách 2m).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class VillaDigitalTwinCameraController : MonoBehaviour
    {
        #region Inspector References

        [Header("Villa Hierarchy References")]
        [SerializeField] private Transform villaRoot;
        [SerializeField] private GameObject environmentGarden;
        [SerializeField] private GameObject floor01;
        [SerializeField] private GameObject floor02;
        [SerializeField] private GameObject floor03;
        [SerializeField] private GameObject roofSystem;

        [Header("Homeowner Character References (Góc nhìn 1 & 3)")]
        [SerializeField] private HomeownerCharacterController homeownerCharacter;
        [SerializeField] private VillaAccessEntryController accessEntryController;
        [SerializeField] private bool startInHomeownerMode = true;
        [SerializeField] private WalkthroughPerspective defaultPerspective = WalkthroughPerspective.ThirdPerson;

        [Header("Performance / Lightweight Demo Mode")]
        [Tooltip("Bật để giữ chế độ nhẹ (chỉ bật Tầng 1 + Cổng, ẩn Tầng 2/3/Mái để tránh giật lag khi test 4 thiết bị).")]
        [SerializeField] private bool startInLightweightDemoMode = false;

        [Header("Orbit Camera Settings")]
        [SerializeField] private float orbitRotateSpeed = 0.24f;
        [SerializeField] private float orbitPanSpeed = 0.015f;
        [SerializeField] private float orbitZoomSpeed = 1.6f;
        [SerializeField] private float minOrbitDistance = 1.4f;
        [SerializeField] private float maxOrbitDistance = 48.0f;
        [SerializeField] private float minPitch = 5.0f;
        [SerializeField] private float maxPitch = 85.0f;
        [SerializeField] private float cameraSmoothSpeed = 8.5f;

        [Header("X-Ray Settings")]
        [SerializeField, Range(0.05f, 0.5f)] private float xrayAlpha = 0.15f;
        [SerializeField] private Material xrayTemplateMaterial;

        [Header("Double-Click Focus Settings")]
        [SerializeField] private float doubleClickMaxInterval = 0.34f;
        [SerializeField] private float doubleClickMaxPixelDelta = 14f;
        [SerializeField] private float focusDistance = 2.0f;

        #endregion

        #region Events (Cho HUD cập nhật trạng thái)

        public event Action<FloorCutawayMode> OnFloorModeChanged;
        public event Action<bool> OnWalkthroughChanged;
        public event Action<WalkthroughPerspective> OnPerspectiveChanged;
        public event Action<bool> OnXRayChanged;
        public event Action<string> OnObjectFocused;
        public event Action<string> OnInteractionPromptChanged;

        public FloorCutawayMode CurrentFloorMode => _currentFloorMode;
        public bool IsWalkthroughActive => _isWalkthroughActive;
        public WalkthroughPerspective CurrentPerspective => _currentPerspective;
        public bool IsXRayActive => _isXRayActive;
        public HomeownerCharacterController Homeowner => homeownerCharacter;
        public string CurrentInteractionPrompt => homeownerCharacter != null ? homeownerCharacter.CurrentInteractionPrompt : string.Empty;

        #endregion

        #region Runtime State

        private Camera _cam;

        // Trạng thái Orbit hiện tại và đích (Smooth Damping)
        private Vector3 _orbitPivot;
        private Vector3 _targetOrbitPivot;
        private float _orbitYaw;
        private float _targetOrbitYaw;
        private float _orbitPitch;
        private float _targetOrbitPitch;
        private float _orbitDistance;
        private float _targetOrbitDistance;

        private FloorCutawayMode _currentFloorMode = FloorCutawayMode.Overview;
        private FloorCutawayMode _floorModeBeforeWalkthrough = FloorCutawayMode.Overview;

        // Trạng thái Nhân vật Chủ nhà (TPS / FPS)
        private bool _isWalkthroughActive;
        private WalkthroughPerspective _currentPerspective = WalkthroughPerspective.ThirdPerson;

        // Trạng thái Double-Click
        private float _lastLeftClickTime = -10f;
        private Vector2 _lastLeftClickPos;
        private bool _pointerDownOnUI;

        // Dữ liệu X-Ray (lưu Material gốc và bản sao Transparent runtime để không ảnh hưởng file asset)
        private bool _isXRayActive;
        private bool _xrayCacheInitialized;
        private readonly List<XRayRendererEntry> _xrayEntries = new List<XRayRendererEntry>();
        private readonly Dictionary<Material, Material> _xrayMaterialClones = new Dictionary<Material, Material>();

        private struct XRayRendererEntry
        {
            public MeshRenderer Renderer;
            public Material[] OriginalMaterials;
            public Material[] XRayMaterials;
        }

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            AutoResolveVillaReferences();
            SubscribeHomeownerEvents();
        }

        private void Start()
        {
            // Khởi tạo góc nhìn Toàn cảnh mặt tiền
            _orbitPivot = new Vector3(0f, 5.8f, -1.5f);
            _targetOrbitPivot = _orbitPivot;
            _orbitYaw = 18f;
            _targetOrbitYaw = 18f;
            _orbitPitch = 20f;
            _targetOrbitPitch = 20f;
            _orbitDistance = 28.0f;
            _targetOrbitDistance = 28.0f;

            if (startInHomeownerMode)
            {
                // Khi điều khiển nhân vật Chủ nhà: luôn hiển thị đầy đủ cả 3 tầng + mái + cầu thang để đi lên các tầng trên
                startInLightweightDemoMode = false;
                VillaWalkableHouseHelper.EnsureFullHouseVisible(villaRoot);
                VillaWalkableHouseHelper.EnsureWalkableStairwells(villaRoot);

                _currentFloorMode = FloorCutawayMode.Overview;
                ApplyFloorVisibility(FloorCutawayMode.Overview);
                ApplyOrbitTransformImmediate();

                EnsureHomeownerCharacter();
                EnterWalkthrough(defaultPerspective, lockCursorImmediately: false);
            }
            else
            {
                FloorCutawayMode initialFloor = startInLightweightDemoMode ? FloorCutawayMode.Floor01 : FloorCutawayMode.Overview;
                _currentFloorMode = initialFloor;
                ApplyFloorVisibility(initialFloor);
                ApplyOrbitTransformImmediate();
                NotifyAllHudListeners();
            }
        }

        private void Update()
        {
            HandleGlobalHotkeys();

            if (_isWalkthroughActive)
            {
                UpdateWalkthroughMode();
            }
            else
            {
                UpdateOrbitMode();
            }
        }

        private void OnDestroy()
        {
            UnsubscribeHomeownerEvents();

            if (_isXRayActive)
            {
                SetXRayMode(false);
            }

            foreach (Material clone in _xrayMaterialClones.Values)
            {
                if (clone != null) Destroy(clone);
            }
            _xrayMaterialClones.Clear();

            UnlockCursor();
        }

        #endregion

        #region Public API (Gọi từ UI Buttons & Hotkeys)

        public void SetVillaReferences(Transform root, GameObject garden, GameObject f1, GameObject f2, GameObject f3, GameObject roof, Material xrayTemplate = null)
        {
            villaRoot = root;
            environmentGarden = garden;
            floor01 = f1;
            floor02 = f2;
            floor03 = f3;
            roofSystem = roof;
            if (xrayTemplate != null) xrayTemplateMaterial = xrayTemplate;
        }

        public void SetLightweightDemoMode(bool enabled)
        {
            startInLightweightDemoMode = enabled;
        }

        public void SetHomeownerReferences(HomeownerCharacterController homeowner, VillaAccessEntryController accessEntry = null)
        {
            UnsubscribeHomeownerEvents();
            homeownerCharacter = homeowner;
            if (accessEntry != null) accessEntryController = accessEntry;
            SubscribeHomeownerEvents();
        }

        /// <summary>
        /// Chế độ Cắt lớp từng tầng (Toàn cảnh / Tầng 1 / Tầng 2 / Tầng 3).
        /// </summary>
        public void SetFloorMode(FloorCutawayMode mode)
        {
            if (_isWalkthroughActive)
            {
                ExitWalkthrough(restorePreviousFloor: false);
            }

            _currentFloorMode = mode;
            ApplyFloorVisibility(mode);

            switch (mode)
            {
                case FloorCutawayMode.Overview:
                    _targetOrbitPivot = new Vector3(0f, 5.8f, -1.5f);
                    _targetOrbitPitch = 20f;
                    _targetOrbitYaw = 18f;
                    _targetOrbitDistance = 28.0f;
                    break;

                case FloorCutawayMode.Floor01:
                    _targetOrbitPivot = new Vector3(0f, 1.8f, 0.0f);
                    _targetOrbitPitch = 45f;
                    _targetOrbitDistance = 17.5f;
                    break;

                case FloorCutawayMode.Floor02:
                    _targetOrbitPivot = new Vector3(0f, 5.8f, 0.0f);
                    _targetOrbitPitch = 45f;
                    _targetOrbitDistance = 17.5f;
                    break;

                case FloorCutawayMode.Floor03:
                    _targetOrbitPivot = new Vector3(0f, 9.6f, 0.0f);
                    _targetOrbitPitch = 45f;
                    _targetOrbitDistance = 17.5f;
                    break;
            }

            OnFloorModeChanged?.Invoke(_currentFloorMode);
        }

        /// <summary>
        /// Bật/tắt chế độ điều khiển nhân vật Chủ nhà (Tab).
        /// </summary>
        public void ToggleWalkthroughMode()
        {
            if (_isWalkthroughActive)
            {
                ExitWalkthrough(restorePreviousFloor: true);
            }
            else
            {
                EnterWalkthrough(_currentPerspective, lockCursorImmediately: false);
            }
        }

        /// <summary>
        /// Vào trực tiếp Góc nhìn thứ 1 (FPS) hoặc Góc nhìn thứ 3 (TPS) của nhân vật Chủ nhà.
        /// </summary>
        public void EnterWalkthrough(WalkthroughPerspective perspective, bool lockCursorImmediately = false)
        {
            EnsureHomeownerCharacter();

            if (!_isWalkthroughActive)
            {
                _floorModeBeforeWalkthrough = _currentFloorMode;
                _isWalkthroughActive = true;
                VillaWalkableHouseHelper.EnsureFullHouseVisible(villaRoot);
                VillaWalkableHouseHelper.EnsureWalkableStairwells(villaRoot);
                ApplyFloorVisibility(FloorCutawayMode.Overview);
            }

            _currentPerspective = perspective;
            if (homeownerCharacter != null)
            {
                homeownerCharacter.SetControlActive(true, _currentPerspective);
                homeownerCharacter.TickControl(_cam, false, false, 0f);
            }

            if (lockCursorImmediately)
            {
                LockCursor();
            }
            else
            {
                UnlockCursor();
            }

            OnWalkthroughChanged?.Invoke(true);
            OnPerspectiveChanged?.Invoke(_currentPerspective);
        }

        /// <summary>
        /// Chuyển nhanh giữa Góc nhìn thứ 3 (TPS) và Góc nhìn thứ 1 (FPS) bằng phím [V].
        /// </summary>
        public void ToggleWalkthroughPerspective()
        {
            if (!_isWalkthroughActive)
            {
                EnterWalkthrough(defaultPerspective, lockCursorImmediately: false);
                return;
            }

            WalkthroughPerspective next = _currentPerspective == WalkthroughPerspective.ThirdPerson
                ? WalkthroughPerspective.FirstPerson
                : WalkthroughPerspective.ThirdPerson;

            _currentPerspective = next;
            if (homeownerCharacter != null)
            {
                homeownerCharacter.SetPerspective(next, snapCamera: true);
            }
            OnPerspectiveChanged?.Invoke(_currentPerspective);
        }

        /// <summary>
        /// Đưa nhân vật Chủ nhà quay lại điểm xuất phát ngoài đường nhựa trước cổng biệt thự (phím R).
        /// </summary>
        public void ResetHomeownerToStreet()
        {
            EnsureHomeownerCharacter();
            if (homeownerCharacter != null)
            {
                homeownerCharacter.ResetToStreetSpawn();
            }
            if (accessEntryController != null)
            {
                accessEntryController.ResetAutoSensors();
            }
        }

        /// <summary>
        /// Chế độ Xuyên tường (X-Ray Mode - Alpha = 0.15 cho tường bao ngoại thất).
        /// </summary>
        public void ToggleXRayMode()
        {
            SetXRayMode(!_isXRayActive);
        }

        public void SetXRayMode(bool enabled)
        {
            if (!_xrayCacheInitialized)
            {
                BuildXRayMaterialCache();
            }

            _isXRayActive = enabled;

            for (int i = 0; i < _xrayEntries.Count; i++)
            {
                XRayRendererEntry entry = _xrayEntries[i];
                if (entry.Renderer == null) continue;
                entry.Renderer.sharedMaterials = enabled ? entry.XRayMaterials : entry.OriginalMaterials;
            }

            OnXRayChanged?.Invoke(_isXRayActive);
        }

        #endregion

        #region Global Input & Orbit Mode

        private void HandleGlobalHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            // Phím Tab: Chuyển qua lại giữa chế độ Nhân vật Chủ nhà và Toàn cảnh Orbit
            if (kb.tabKey.wasPressedThisFrame)
            {
                ToggleWalkthroughMode();
                return;
            }

            // Phím V: Chuyển nhanh giữa Góc nhìn thứ 3 (TPS) và Góc nhìn thứ 1 (FPS)
            if (kb.vKey.wasPressedThisFrame)
            {
                ToggleWalkthroughPerspective();
                return;
            }

            // Phím R: Đưa nhân vật về ngoài đường trước cổng để đi lại từ đầu
            if (kb.rKey.wasPressedThisFrame)
            {
                ResetHomeownerToStreet();
                return;
            }

            // Phím 0, 1, 2, 3 cho cắt tầng khi đang ở chế độ Orbit
            if (!_isWalkthroughActive)
            {
                if (kb.digit0Key.wasPressedThisFrame) SetFloorMode(FloorCutawayMode.Overview);
                else if (kb.digit1Key.wasPressedThisFrame) SetFloorMode(FloorCutawayMode.Floor01);
                else if (kb.digit2Key.wasPressedThisFrame) SetFloorMode(FloorCutawayMode.Floor02);
                else if (kb.digit3Key.wasPressedThisFrame) SetFloorMode(FloorCutawayMode.Floor03);
            }

            if (kb.xKey.wasPressedThisFrame)
            {
                ToggleXRayMode();
            }
        }

        private void UpdateOrbitMode()
        {
            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;
            bool isOverUI = IsPointerOverUI();

            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)
                {
                    _pointerDownOnUI = isOverUI;
                }

                if (mouse.leftButton.wasPressedThisFrame && !isOverUI)
                {
                    Vector2 clickPos = mouse.position.ReadValue();
                    float now = Time.unscaledTime;
                    if (now - _lastLeftClickTime <= doubleClickMaxInterval &&
                        Vector2.Distance(clickPos, _lastLeftClickPos) <= doubleClickMaxPixelDelta)
                    {
                        TryDoubleClickFocus(clickPos);
                        _lastLeftClickTime = -10f;
                    }
                    else
                    {
                        _lastLeftClickTime = now;
                        _lastLeftClickPos = clickPos;
                    }
                }

                if (!_pointerDownOnUI)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    bool shiftHeld = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);

                    if ((mouse.leftButton.isPressed || (mouse.rightButton.isPressed && !shiftHeld)) && delta.sqrMagnitude > 0.001f)
                    {
                        _targetOrbitYaw += delta.x * orbitRotateSpeed;
                        _targetOrbitPitch = Mathf.Clamp(_targetOrbitPitch - delta.y * orbitRotateSpeed, minPitch, maxPitch);
                    }

                    if ((mouse.middleButton.isPressed || (mouse.rightButton.isPressed && shiftHeld)) && delta.sqrMagnitude > 0.001f)
                    {
                        PanOrbitTarget(delta);
                    }
                }

                if (!isOverUI)
                {
                    float scrollY = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scrollY) > 0.01f)
                    {
                        float zoomStep = Mathf.Sign(scrollY) * Mathf.Max(0.8f, _targetOrbitDistance * 0.14f) * orbitZoomSpeed * 0.5f;
                        _targetOrbitDistance = Mathf.Clamp(_targetOrbitDistance - zoomStep, minOrbitDistance, maxOrbitDistance);
                    }
                }
            }

            if (kb != null)
            {
                Vector2 move = ReadMoveVector(kb);
                if (move.sqrMagnitude > 0.001f)
                {
                    Vector3 flatForward = Quaternion.Euler(0f, _orbitYaw, 0f) * Vector3.forward;
                    Vector3 flatRight = Quaternion.Euler(0f, _orbitYaw, 0f) * Vector3.right;
                    float panRate = Mathf.Clamp(_orbitDistance * 0.45f, 3.0f, 12.0f);
                    _targetOrbitPivot += (flatForward * move.y + flatRight * move.x) * (panRate * Time.deltaTime);
                    ClampOrbitPivot();
                }
            }

            float t = 1f - Mathf.Exp(-cameraSmoothSpeed * Time.deltaTime);
            _orbitPivot = Vector3.Lerp(_orbitPivot, _targetOrbitPivot, t);
            _orbitYaw = Mathf.LerpAngle(_orbitYaw, _targetOrbitYaw, t);
            _orbitPitch = Mathf.Lerp(_orbitPitch, _targetOrbitPitch, t);
            _orbitDistance = Mathf.Lerp(_orbitDistance, _targetOrbitDistance, t);

            ApplyOrbitTransformImmediate();
        }

        private void PanOrbitTarget(Vector2 mouseDelta)
        {
            float scale = orbitPanSpeed * Mathf.Max(0.35f, _orbitDistance * 0.075f);
            Vector3 right = transform.right;
            Vector3 forwardFlat = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            _targetOrbitPivot -= right * (mouseDelta.x * scale);
            _targetOrbitPivot -= forwardFlat * (mouseDelta.y * scale);
            ClampOrbitPivot();
        }

        private void ClampOrbitPivot()
        {
            _targetOrbitPivot.x = Mathf.Clamp(_targetOrbitPivot.x, -16f, 16f);
            _targetOrbitPivot.y = Mathf.Clamp(_targetOrbitPivot.y, 0.2f, 16f);
            _targetOrbitPivot.z = Mathf.Clamp(_targetOrbitPivot.z, -24f, 12f);
        }

        private void ApplyOrbitTransformImmediate()
        {
            Quaternion rot = Quaternion.Euler(_orbitPitch, _orbitYaw, 0f);
            Vector3 offset = rot * new Vector3(0f, 0f, -_orbitDistance);
            transform.position = _orbitPivot + offset;
            transform.rotation = rot;
        }

        private void TryDoubleClickFocus(Vector2 screenPos)
        {
            if (_cam == null) return;

            Ray ray = _cam.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out RaycastHit hit, 150f)) return;

            Transform focusObj = ResolveMeaningfulDeviceTransform(hit.transform);
            Bounds bounds = CalculateHierarchyBounds(focusObj);

            bool isLargeStructural = bounds.size.magnitude > 7.5f;
            Vector3 targetCenter = isLargeStructural ? hit.point : bounds.center;

            Vector3 approachDir = (_cam.transform.position - targetCenter);
            if (approachDir.sqrMagnitude < 0.01f) approachDir = hit.normal;
            approachDir.Normalize();

            float desiredYaw = Mathf.Atan2(-approachDir.x, -approachDir.z) * Mathf.Rad2Deg;
            float desiredPitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(approachDir.y, -0.95f, 0.95f)) * Mathf.Rad2Deg, 14f, 55f);

            _targetOrbitPivot = targetCenter;
            _targetOrbitYaw = desiredYaw;
            _targetOrbitPitch = desiredPitch;
            _targetOrbitDistance = Mathf.Max(minOrbitDistance, focusDistance);

            OnObjectFocused?.Invoke(focusObj.name);
        }

        private static Transform ResolveMeaningfulDeviceTransform(Transform hitTransform)
        {
            Transform current = hitTransform;
            if (current.parent != null)
            {
                string parentName = current.parent.name;
                bool parentIsContainer =
                    parentName.Contains("Furniture") ||
                    parentName.Contains("Structure") ||
                    parentName.Contains("Walls") ||
                    parentName.Contains("Partitions") ||
                    parentName.Contains("Interactive") ||
                    parentName.Contains("Lighting") ||
                    parentName.Contains("Floor_") ||
                    parentName.Contains("Environment_") ||
                    parentName.Contains("Roof_") ||
                    parentName.Contains("NeoclassicalVilla") ||
                    parentName.Contains("Windows_And_Curtains") ||
                    parentName.Contains("RoomLights") ||
                    parentName.Contains("WallSconces") ||
                    parentName.Contains("LampPosts") ||
                    parentName.Contains("SprinklerSystem");

                if (!parentIsContainer)
                {
                    current = current.parent;
                }
            }
            return current;
        }

        private static Bounds CalculateHierarchyBounds(Transform target)
        {
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    b.Encapsulate(renderers[i].bounds);
                }
                return b;
            }

            Collider col = target.GetComponent<Collider>();
            return col != null ? col.bounds : new Bounds(target.position, Vector3.one);
        }

        #endregion

        #region Homeowner Walkthrough Mode (TPS & FPS)

        private void ExitWalkthrough(bool restorePreviousFloor)
        {
            _isWalkthroughActive = false;
            UnlockCursor();

            if (homeownerCharacter != null)
            {
                homeownerCharacter.SetControlActive(false, _currentPerspective);
            }

            if (restorePreviousFloor)
            {
                _currentFloorMode = _floorModeBeforeWalkthrough;
                ApplyFloorVisibility(_currentFloorMode);
                OnFloorModeChanged?.Invoke(_currentFloorMode);
            }

            OnWalkthroughChanged?.Invoke(false);
        }

        private void UpdateWalkthroughMode()
        {
            EnsureHomeownerCharacter();
            if (homeownerCharacter == null) return;

            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;
            bool isOverUI = IsPointerOverUI();

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                UnlockCursor();
            }

            // Click trái vào khung 3D (không trúng UI) để khóa chuột xoay 360° mượt mà;
            // Hoặc giữ chuột phải để xoay nhanh ngay cả khi chưa khóa chuột!
            bool allowMouseLook = Cursor.lockState == CursorLockMode.Locked;
            if (mouse != null && !allowMouseLook)
            {
                if (mouse.leftButton.wasPressedThisFrame && !isOverUI)
                {
                    LockCursor();
                    allowMouseLook = true;
                }
                else if (mouse.rightButton.isPressed && !isOverUI)
                {
                    allowMouseLook = true;
                }
            }

            homeownerCharacter.TickControl(_cam, allowMouseLook, isOverUI, Time.deltaTime);
        }

        private void EnsureHomeownerCharacter()
        {
            if (homeownerCharacter == null)
            {
                homeownerCharacter = FindFirstObjectByType<HomeownerCharacterController>();
                if (homeownerCharacter == null)
                {
                    // Tự động tạo nhân vật Chủ nhà ngay ngoài đường trước cổng nếu Scene chưa chạy menu Editor
                    homeownerCharacter = HomeownerCharacterFactory.CreateRuntimeHomeowner();
                }
                SubscribeHomeownerEvents();
            }

            if (accessEntryController == null)
            {
                accessEntryController = FindFirstObjectByType<VillaAccessEntryController>();
                if (accessEntryController == null)
                {
                    GameObject host = villaRoot != null ? villaRoot.gameObject : homeownerCharacter.gameObject;
                    accessEntryController = host.AddComponent<VillaAccessEntryController>();
                }
                accessEntryController.SetReferences(villaRoot, homeownerCharacter != null ? homeownerCharacter.transform : null);
            }
        }

        private void SubscribeHomeownerEvents()
        {
            if (homeownerCharacter == null) return;
            homeownerCharacter.OnInteractionPromptChanged -= HandleHomeownerPromptChanged;
            homeownerCharacter.OnInteractionPromptChanged += HandleHomeownerPromptChanged;
        }

        private void UnsubscribeHomeownerEvents()
        {
            if (homeownerCharacter == null) return;
            homeownerCharacter.OnInteractionPromptChanged -= HandleHomeownerPromptChanged;
        }

        private void HandleHomeownerPromptChanged(string prompt)
        {
            OnInteractionPromptChanged?.Invoke(prompt);
        }

        #endregion

        #region Floor Cutaway & X-Ray Implementation

        private void ApplyFloorVisibility(FloorCutawayMode mode)
        {
            if (environmentGarden != null) environmentGarden.SetActive(true);
            if (floor01 != null) floor01.SetActive(true);

            switch (mode)
            {
                case FloorCutawayMode.Overview:
                    if (floor02 != null) floor02.SetActive(true);
                    if (floor03 != null) floor03.SetActive(true);
                    if (roofSystem != null) roofSystem.SetActive(true);
                    break;

                case FloorCutawayMode.Floor01:
                    if (floor02 != null) floor02.SetActive(false);
                    if (floor03 != null) floor03.SetActive(false);
                    if (roofSystem != null) roofSystem.SetActive(false);
                    break;

                case FloorCutawayMode.Floor02:
                    if (floor02 != null) floor02.SetActive(true);
                    if (floor03 != null) floor03.SetActive(false);
                    if (roofSystem != null) roofSystem.SetActive(false);
                    break;

                case FloorCutawayMode.Floor03:
                    if (floor02 != null) floor02.SetActive(true);
                    if (floor03 != null) floor03.SetActive(true);
                    if (roofSystem != null) roofSystem.SetActive(false);
                    break;
            }
        }

        private void BuildXRayMaterialCache()
        {
            _xrayCacheInitialized = true;
            _xrayEntries.Clear();

            if (villaRoot == null) AutoResolveVillaReferences();
            if (villaRoot == null) return;

            MeshRenderer[] allRenderers = villaRoot.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
            for (int i = 0; i < allRenderers.Length; i++)
            {
                MeshRenderer mr = allRenderers[i];
                if (!ShouldBecomeXRay(mr.transform)) continue;

                Material[] origMats = mr.sharedMaterials;
                if (origMats == null || origMats.Length == 0) continue;

                Material[] xrayMats = new Material[origMats.Length];
                bool anyValid = false;

                for (int m = 0; m < origMats.Length; m++)
                {
                    Material src = origMats[m];
                    if (src == null)
                    {
                        xrayMats[m] = null;
                        continue;
                    }

                    string matName = src.name;
                    if (matName.Contains("Light") || matName.Contains("Emissive") || matName.Contains("Glass") || matName.Contains("LED"))
                    {
                        xrayMats[m] = src;
                        continue;
                    }

                    if (!_xrayMaterialClones.TryGetValue(src, out Material clone))
                    {
                        clone = CreateUrpXRayClone(src, xrayAlpha);
                        _xrayMaterialClones[src] = clone;
                    }

                    xrayMats[m] = clone;
                    anyValid = true;
                }

                if (anyValid)
                {
                    _xrayEntries.Add(new XRayRendererEntry
                    {
                        Renderer = mr,
                        OriginalMaterials = origMats,
                        XRayMaterials = xrayMats
                    });
                }
            }
        }

        private static bool ShouldBecomeXRay(Transform t)
        {
            Transform cur = t;
            while (cur != null)
            {
                string n = cur.name;
                if (n == "ExteriorWalls" ||
                    n == "FrontFacade_ThreeArches" ||
                    n == "Roof_System" ||
                    n.StartsWith("Trim_") ||
                    n.StartsWith("Portico_Columns") ||
                    n.StartsWith("PorticoColumn_F3") ||
                    n.StartsWith("PorticoBeam_F3"))
                {
                    if (t.name.Contains("Light") || t.name.Contains("EavesSpot")) return false;
                    return true;
                }

                if (n == "Furniture_And_MEP" ||
                    n == "Interactive_Devices" ||
                    n == "Lighting" ||
                    n == "Environment_Garden")
                {
                    return false;
                }

                cur = cur.parent;
            }

            return false;
        }

        private Material CreateUrpXRayClone(Material source, float alpha)
        {
            Material mat;
            if (xrayTemplateMaterial != null)
            {
                mat = new Material(xrayTemplateMaterial);
            }
            else
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(lit != null ? lit : source.shader);
            }

            mat.name = source.name + "_XRayRuntime";

            Color baseCol = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : source.color;
            baseCol.a = alpha;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseCol);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.05f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            return mat;
        }

        #endregion

        #region Helpers

        private void AutoResolveVillaReferences()
        {
            if (villaRoot == null)
            {
                GameObject found = GameObject.Find("NeoclassicalVilla_3Floors");
                if (found != null) villaRoot = found.transform;
            }

            if (villaRoot != null)
            {
                if (environmentGarden == null) environmentGarden = FindChildGameObject(villaRoot, "Environment_Garden");
                if (floor01 == null) floor01 = FindChildGameObject(villaRoot, "Floor_01");
                if (floor02 == null) floor02 = FindChildGameObject(villaRoot, "Floor_02");
                if (floor03 == null) floor03 = FindChildGameObject(villaRoot, "Floor_03");
                if (roofSystem == null) roofSystem = FindChildGameObject(villaRoot, "Roof_System");
            }

            if (homeownerCharacter == null)
            {
                homeownerCharacter = FindFirstObjectByType<HomeownerCharacterController>();
            }

            if (accessEntryController == null)
            {
                accessEntryController = FindFirstObjectByType<VillaAccessEntryController>();
            }
        }

        private static GameObject FindChildGameObject(Transform root, string childName)
        {
            Transform t = root.Find(childName);
            return t != null ? t.gameObject : null;
        }

        private static Vector2 ReadMoveVector(Keyboard kb)
        {
            float x = 0f;
            float y = 0f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            Vector2 v = new Vector2(x, y);
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private static void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private static void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void NotifyAllHudListeners()
        {
            OnFloorModeChanged?.Invoke(_currentFloorMode);
            OnWalkthroughChanged?.Invoke(_isWalkthroughActive);
            OnPerspectiveChanged?.Invoke(_currentPerspective);
            OnXRayChanged?.Invoke(_isXRayActive);
        }

        #endregion
    }
}
