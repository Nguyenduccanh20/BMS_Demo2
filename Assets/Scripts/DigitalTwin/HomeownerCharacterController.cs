using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DigitalTwin.VillaCamera
{
    public enum WalkthroughPerspective
    {
        ThirdPerson = 0, // Góc nhìn thứ 3 (nhìn thấy nhân vật Chủ nhà)
        FirstPerson = 1  // Góc nhìn thứ 1 (tầm mắt 1.62m của Chủ nhà)
    }

    /// <summary>
    /// Điều khiển nhân vật Chủ nhà (Homeowner) trong dự án Digital Twin Biệt thự 3 tầng.
    /// - Xuất phát ngoài đường nhựa trước cổng biệt thự (Z = -19.2m), bước lên vỉa hè -> qua cổng trượt -> vào sân -> lên tam cấp -> vào nhà.
    /// - Hỗ trợ chuyển đổi mượt giữa Góc nhìn thứ 3 (TPS - có tránh va chạm tường SphereCast) và Góc nhìn thứ 1 (FPS - tầm mắt 1.62m).
    /// - Tích hợp sẵn cơ chế tương tác phím [E] với IHomeownerInteractable (cổng, cửa chính và các công tắc thiết bị thông minh ở bước sau).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class HomeownerCharacterController : MonoBehaviour
    {
        #region Inspector Settings

        [Header("References")]
        [SerializeField] private HomeownerCharacterAnimator characterAnimator;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform cameraEyeAnchor;
        [SerializeField] private Transform cameraLookTarget;

        [Header("Street Spawn Point (Ngoài đường trước cổng)")]
        [SerializeField] private Vector3 streetSpawnPosition = new Vector3(0f, -0.04f, -19.2f);
        [SerializeField] private float streetSpawnYaw = 0f;

        [Header("Movement Settings")]
        [SerializeField] private float walkSpeed = 3.2f;
        [SerializeField] private float sprintSpeed = 5.4f;
        [SerializeField] private float jumpHeight = 0.95f;
        [SerializeField] private float gravity = -18.5f;
        [SerializeField] private float turnSmoothSpeed = 12f;

        [Header("First-Person Camera (Góc nhìn thứ 1)")]
        [SerializeField] private float eyeHeight = 1.62f;
        [SerializeField] private float lookSensitivity = 0.14f;
        [SerializeField] private float fpsMinPitch = -78f;
        [SerializeField] private float fpsMaxPitch = 78f;

        [Header("Third-Person Camera (Góc nhìn thứ 3)")]
        [SerializeField] private float tpsDefaultDistance = 3.4f;
        [SerializeField] private float tpsMinDistance = 1.6f;
        [SerializeField] private float tpsMaxDistance = 6.2f;
        [SerializeField] private float tpsZoomSpeed = 0.45f;
        [SerializeField] private float tpsShoulderOffsetX = 0.24f;
        [SerializeField] private float tpsTargetHeight = 1.48f;
        [SerializeField] private float tpsMinPitch = -22f;
        [SerializeField] private float tpsMaxPitch = 62f;
        [SerializeField] private float tpsCollisionRadius = 0.22f;
        [SerializeField] private float tpsCameraSmooth = 14f;
        [SerializeField] private LayerMask cameraCollisionMask = ~0;

        [Header("Interaction Settings (Phím E cho cửa & công tắc)")]
        [SerializeField] private float interactRange = 3.2f;

        #endregion

        #region Runtime State & Events

        public event Action<WalkthroughPerspective> OnPerspectiveChanged;
        public event Action<string> OnInteractionPromptChanged;

        public WalkthroughPerspective CurrentPerspective => _currentPerspective;
        public string CurrentInteractionPrompt => _currentPrompt;
        public string CurrentZoneLabel => ComputeCurrentZoneLabel();
        public Vector3 EyeWorldPosition => cameraEyeAnchor != null
            ? cameraEyeAnchor.position
            : new Vector3(transform.position.x, FeetWorldY + eyeHeight, transform.position.z);

        public float FeetWorldY => _cc != null
            ? transform.position.y + _cc.center.y - _cc.height * 0.5f
            : transform.position.y;

        private CharacterController _cc;
        private WalkthroughPerspective _currentPerspective = WalkthroughPerspective.ThirdPerson;
        private bool _isControlActive;

        private float _cameraYaw;
        private float _cameraPitch = 12f;
        private float _tpsDistance;
        private float _tpsTargetDistance;
        private float _verticalVelocity;
        private float _currentHorizontalSpeed;

        private Vector3 _smoothedCamPos;
        private Quaternion _smoothedCamRot;
        private bool _cameraSnapPending = true;

        private IHomeownerInteractable _focusedInteractable;
        private string _currentPrompt = string.Empty;

        // Trạng thái xoay nhân vật hướng vào công tắc khi đang giơ tay ấn nút
        private float _pressFaceTimer;
        private Vector3 _pressFaceTargetPos;

        // Chiếc điều khiển Tivi hiện đang cầm trên tay phải (nếu có)
        private SmartTVRemote _heldRemote;
        private bool _isFiringRemote;

        public SmartTVRemote HeldRemote => _heldRemote;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (characterAnimator == null)
            {
                characterAnimator = GetComponent<HomeownerCharacterAnimator>();
            }

            ConfigureCharacterControllerDefaults();
            _tpsDistance = tpsDefaultDistance;
            _tpsTargetDistance = tpsDefaultDistance;
            _cameraYaw = transform.eulerAngles.y;
            _cameraPitch = 12f;
        }

        private void Update()
        {
            // Khi không điều khiển (đang ở chế độ Toàn cảnh / Cắt tầng), vẫn giữ hoạt ảnh thở nhẹ tự nhiên
            if (!_isControlActive && characterAnimator != null)
            {
                characterAnimator.UpdateProceduralAnimation(0f, walkSpeed, true, 0f, Time.deltaTime);
            }
        }

        #endregion

        #region Public Wiring & Control API

        public void WireReferences(
            HomeownerCharacterAnimator animator,
            Transform visual,
            Transform eyeAnchor,
            Transform lookTarget)
        {
            characterAnimator = animator;
            visualRoot = visual;
            cameraEyeAnchor = eyeAnchor;
            cameraLookTarget = lookTarget;
        }

        public void ConfigureStreetSpawn(Vector3 spawnPos, float yaw)
        {
            streetSpawnPosition = spawnPos;
            streetSpawnYaw = yaw;
        }

        /// <summary>
        /// Đưa nhân vật Chủ nhà về đúng vị trí xuất phát ngoài đường nhựa trước cổng biệt thự.
        /// </summary>
        public void ResetToStreetSpawn()
        {
            DropHeldTVRemote();
            if (_cc == null) _cc = GetComponent<CharacterController>();

            bool wasEnabled = _cc != null && _cc.enabled;
            if (_cc != null) _cc.enabled = false;

            transform.position = streetSpawnPosition;
            transform.rotation = Quaternion.Euler(0f, streetSpawnYaw, 0f);
            if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.identity;
            }

            if (_cc != null) _cc.enabled = wasEnabled;

            _cameraYaw = streetSpawnYaw;
            _cameraPitch = _currentPerspective == WalkthroughPerspective.ThirdPerson ? 12f : 2f;
            _verticalVelocity = 0f;
            _currentHorizontalSpeed = 0f;
            _cameraSnapPending = true;
        }

        /// <summary>
        /// Bật/tắt quyền điều khiển nhân vật từ VillaDigitalTwinCameraController.
        /// </summary>
        public void SetControlActive(bool active, WalkthroughPerspective perspective)
        {
            _isControlActive = active;
            SetPerspective(perspective, snapCamera: true);

            if (!active)
            {
                // Khi thoát ra Toàn cảnh / Cắt tầng, luôn hiện lại mô hình Chủ nhà trong Scene
                if (characterAnimator != null)
                {
                    characterAnimator.SetFirstPersonHidden(false);
                }
                SetPrompt(string.Empty);
                _focusedInteractable = null;
            }
        }

        public void SetPerspective(WalkthroughPerspective perspective, bool snapCamera = false)
        {
            _currentPerspective = perspective;

            if (_currentPerspective == WalkthroughPerspective.FirstPerson)
            {
                _cameraPitch = Mathf.Clamp(_cameraPitch, fpsMinPitch, fpsMaxPitch);
                // Căn hướng thân nhân vật trùng hướng nhìn khi chuyển sang FPS
                if (visualRoot != null)
                {
                    visualRoot.rotation = Quaternion.Euler(0f, _cameraYaw, 0f);
                }
            }
            else
            {
                _cameraPitch = Mathf.Clamp(_cameraPitch, tpsMinPitch, tpsMaxPitch);
                if (_cameraPitch < 2f) _cameraPitch = 10f;
            }

            if (characterAnimator != null)
            {
                bool hideInFps = _isControlActive && _currentPerspective == WalkthroughPerspective.FirstPerson;
                characterAnimator.SetFirstPersonHidden(hideInFps);
            }

            if (snapCamera)
            {
                _cameraSnapPending = true;
            }

            OnPerspectiveChanged?.Invoke(_currentPerspective);
        }

        public void TogglePerspective()
        {
            WalkthroughPerspective next = _currentPerspective == WalkthroughPerspective.ThirdPerson
                ? WalkthroughPerspective.FirstPerson
                : WalkthroughPerspective.ThirdPerson;
            SetPerspective(next, snapCamera: true);
        }

        /// <summary>
        /// Thực hiện động tác nhân vật quay người nhẹ về phía công tắc và giơ tay phải ấn nút.
        /// </summary>
        public void PlayPressSwitchAnimation(Vector3 switchButtonWorldPos, Action onPressImpact, Action onAnimationFinished = null)
        {
            _pressFaceTargetPos = switchButtonWorldPos;
            _pressFaceTimer = 0.68f;

            if (characterAnimator != null)
            {
                characterAnimator.PlayButtonPressAnimation(switchButtonWorldPos, onPressImpact, onAnimationFinished);
            }
            else
            {
                onPressImpact?.Invoke();
                onAnimationFinished?.Invoke();
            }
        }

        /// <summary>
        /// Cầm chiếc điều khiển Tivi lên bàn tay phải (nếu đang cầm chiếc khác thì đặt chiếc cũ về bàn trước).
        /// </summary>
        public void PickupTVRemote(SmartTVRemote remote)
        {
            if (remote == null) return;
            if (_heldRemote != null && _heldRemote != remote)
            {
                DropHeldTVRemote();
            }

            _heldRemote = remote;
            Transform anchor = characterAnimator != null
                ? characterAnimator.GetOrCreateRemoteHoldAnchor()
                : transform;

            _heldRemote.AttachToHand(anchor);
            if (characterAnimator != null)
            {
                characterAnimator.SetHoldingItem(true);
            }
        }

        /// <summary>
        /// Đặt chiếc điều khiển Tivi đang cầm trở lại mặt bàn trà.
        /// </summary>
        public void DropHeldTVRemote()
        {
            if (_heldRemote == null) return;

            _heldRemote.ReturnToTable();
            _heldRemote = null;
            _isFiringRemote = false;

            if (characterAnimator != null)
            {
                characterAnimator.SetHoldingItem(false);
            }
        }

        /// <summary>
        /// Gọi mỗi frame từ VillaDigitalTwinCameraController khi đang ở chế độ nhân vật Chủ nhà.
        /// </summary>
        public void TickControl(Camera cam, bool cursorLocked, bool isPointerOverUI, float deltaTime)
        {
            if (!_isControlActive || cam == null) return;

            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;

            // 1. Đọc xoay chuột & cuộn Zoom (TPS)
            if (mouse != null)
            {
                if (cursorLocked)
                {
                    Vector2 lookDelta = mouse.delta.ReadValue();
                    _cameraYaw += lookDelta.x * lookSensitivity;
                    float minP = _currentPerspective == WalkthroughPerspective.FirstPerson ? fpsMinPitch : tpsMinPitch;
                    float maxP = _currentPerspective == WalkthroughPerspective.FirstPerson ? fpsMaxPitch : tpsMaxPitch;
                    _cameraPitch = Mathf.Clamp(_cameraPitch - lookDelta.y * lookSensitivity, minP, maxP);
                }

                if (_currentPerspective == WalkthroughPerspective.ThirdPerson && !isPointerOverUI)
                {
                    float scrollY = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scrollY) > 0.01f)
                    {
                        _tpsTargetDistance = Mathf.Clamp(
                            _tpsTargetDistance - Mathf.Sign(scrollY) * tpsZoomSpeed,
                            tpsMinDistance,
                            tpsMaxDistance
                        );
                    }
                }
            }

            // 2. Di chuyển WASD + Shift + Space
            Vector2 moveInput = kb != null ? ReadMoveVector(kb) : Vector2.zero;
            bool sprint = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            float targetSpeed = sprint ? sprintSpeed : walkSpeed;

            Quaternion yawRot = Quaternion.Euler(0f, _cameraYaw, 0f);
            Vector3 moveDir = yawRot * Vector3.forward * moveInput.y + yawRot * Vector3.right * moveInput.x;
            if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

            Vector3 horizontalVel = moveDir * targetSpeed;

            if (_cc.isGrounded)
            {
                if (_verticalVelocity < 0f) _verticalVelocity = -2.2f;

                if (kb != null && kb.spaceKey.wasPressedThisFrame)
                {
                    _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                }
            }

            _verticalVelocity += gravity * deltaTime;
            Vector3 totalVelocity = horizontalVel + Vector3.up * _verticalVelocity;
            _cc.Move(totalVelocity * deltaTime);

            // An toàn: không bao giờ rơi xuyên mặt đất
            if (transform.position.y < -3.0f)
            {
                ResetToStreetSpawn();
            }

            _currentHorizontalSpeed = new Vector2(horizontalVel.x, horizontalVel.z).magnitude;

            // 3. Xoay hướng hình nhân vật mượt mà
            UpdateVisualOrientation(moveDir, deltaTime);

            // 4. Cập nhật hoạt ảnh tay/chân/nhún thân
            if (characterAnimator != null)
            {
                characterAnimator.UpdateProceduralAnimation(_currentHorizontalSpeed, walkSpeed, _cc.isGrounded, _cameraPitch, deltaTime);
            }

            // Giữ nearClipPlane đủ nhỏ để cánh tay vươn ra ấn nút ở Góc nhìn thứ 1 hiển thị sắc nét không bị cắt
            if (cam.nearClipPlane > 0.08f)
            {
                cam.nearClipPlane = 0.08f;
            }

            // 5. Cập nhật vị trí & góc quay Camera theo góc nhìn thứ 1 hoặc thứ 3
            UpdateCameraTransform(cam, deltaTime);

            // 6. Quét các đối tượng tương tác (Công tắc cổng, Cửa chính và Công tắc thiết bị sau này) + phím [E]
            UpdateInteractionScan(cam, kb);
        }

        #endregion

        #region Internal Helpers

        private void ConfigureCharacterControllerDefaults()
        {
            if (_cc == null) return;
            _cc.height = 1.76f;
            _cc.radius = 0.28f;
            _cc.center = new Vector3(0f, 0.88f, 0f);
            _cc.stepOffset = 0.38f; // Bước mượt qua vỉa hè, bậc tam cấp và cả 2 cầu thang lên Tầng 2 & Tầng 3
            _cc.slopeLimit = 55f;
            _cc.skinWidth = 0.04f;
        }

        private void UpdateVisualOrientation(Vector3 moveDir, float deltaTime)
        {
            Transform body = visualRoot != null ? visualRoot : transform;

            if (_pressFaceTimer > 0f)
            {
                _pressFaceTimer = Mathf.Max(0f, _pressFaceTimer - deltaTime);
            }

            if (_currentPerspective == WalkthroughPerspective.FirstPerson)
            {
                body.rotation = Quaternion.Euler(0f, _cameraYaw, 0f);
                return;
            }

            // Khi đang giơ tay ấn công tắc ở góc nhìn thứ 3: xoay mượt thân nhân vật hướng thẳng về phía nút công tắc
            if (_pressFaceTimer > 0f)
            {
                Vector3 toSwitch = _pressFaceTargetPos - transform.position;
                toSwitch.y = 0f;
                if (toSwitch.sqrMagnitude > 0.002f)
                {
                    Quaternion faceSwitchRot = Quaternion.LookRotation(toSwitch.normalized, Vector3.up);
                    float tFace = 1f - Mathf.Exp(-14f * deltaTime);
                    body.rotation = Quaternion.Slerp(body.rotation, faceSwitchRot, tFace);
                    return;
                }
            }

            // Ở góc nhìn thứ 3: nhân vật tự xoay mượt theo hướng bước đi (rất tự nhiên khi bước từ ngoài đường vào nhà)
            if (moveDir.sqrMagnitude > 0.002f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                float t = 1f - Mathf.Exp(-turnSmoothSpeed * deltaTime);
                body.rotation = Quaternion.Slerp(body.rotation, targetRot, t);
            }
        }

        private void UpdateCameraTransform(Camera cam, float deltaTime)
        {
            if (_currentPerspective == WalkthroughPerspective.FirstPerson)
            {
                Vector3 desiredPos = EyeWorldPosition;
                Quaternion desiredRot = Quaternion.Euler(_cameraPitch, _cameraYaw, 0f);
                cam.transform.SetPositionAndRotation(desiredPos, desiredRot);
                _smoothedCamPos = desiredPos;
                _smoothedCamRot = desiredRot;
                _cameraSnapPending = false;
                return;
            }

            // --- GÓC NHÌN THỨ 3 (THIRD-PERSON) ---
            float zoomSmooth = 1f - Mathf.Exp(-10f * deltaTime);
            _tpsDistance = Mathf.Lerp(_tpsDistance, _tpsTargetDistance, zoomSmooth);

            Quaternion camRot = Quaternion.Euler(_cameraPitch, _cameraYaw, 0f);
            Vector3 pivotCenter = cameraLookTarget != null
                ? cameraLookTarget.position
                : new Vector3(transform.position.x, FeetWorldY + tpsTargetHeight, transform.position.z);

            Vector3 shoulderOffset = camRot * new Vector3(tpsShoulderOffsetX, 0f, 0f);
            Vector3 lookOrigin = pivotCenter + shoulderOffset;

            // Tránh camera va chạm xuyên tường khi đi qua cửa hoặc vào phòng hẹp
            Vector3 backDir = camRot * Vector3.back;
            float safeDist = ResolveCameraCollisionDistance(pivotCenter, lookOrigin, backDir, _tpsDistance);

            Vector3 desiredTpsPos = lookOrigin + backDir * safeDist;

            if (_cameraSnapPending)
            {
                _smoothedCamPos = desiredTpsPos;
                _smoothedCamRot = camRot;
                _cameraSnapPending = false;
            }
            else
            {
                float smoothT = 1f - Mathf.Exp(-tpsCameraSmooth * deltaTime);
                _smoothedCamPos = Vector3.Lerp(_smoothedCamPos, desiredTpsPos, smoothT);
                _smoothedCamRot = Quaternion.Slerp(_smoothedCamRot, camRot, smoothT);
            }

            cam.transform.SetPositionAndRotation(_smoothedCamPos, _smoothedCamRot);
        }

        private float ResolveCameraCollisionDistance(Vector3 characterPivot, Vector3 shoulderPivot, Vector3 backDir, float desiredDistance)
        {
            // Bước 1: kiểm tra offset vai có chạm tường không
            Vector3 shoulderVec = shoulderPivot - characterPivot;
            float shoulderDist = shoulderVec.magnitude;
            Vector3 castStart = shoulderPivot;

            if (shoulderDist > 0.01f &&
                SphereCastIgnoringSelf(characterPivot, tpsCollisionRadius * 0.75f, shoulderVec / shoulderDist, shoulderDist, out RaycastHit shoulderHit))
            {
                castStart = characterPivot + (shoulderVec / shoulderDist) * Mathf.Max(0f, shoulderHit.distance - 0.05f);
            }

            // Bước 2: kiểm tra phía sau lưng camera (tường, trụ cổng, trần nhà)
            if (SphereCastIgnoringSelf(castStart, tpsCollisionRadius, backDir, desiredDistance, out RaycastHit backHit))
            {
                return Mathf.Clamp(backHit.distance - 0.08f, 0.45f, desiredDistance);
            }

            return desiredDistance;
        }

        private bool SphereCastIgnoringSelf(Vector3 origin, float radius, Vector3 dir, float maxDist, out RaycastHit closestHit)
        {
            closestHit = default;
            RaycastHit[] hits = Physics.SphereCastAll(origin, radius, dir, maxDist, cameraCollisionMask, QueryTriggerInteraction.Ignore);
            float minDist = float.MaxValue;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (col.transform.IsChildOf(transform) || col.transform == transform) continue;
                if (hits[i].distance < minDist)
                {
                    minDist = hits[i].distance;
                    closestHit = hits[i];
                    found = true;
                }
            }

            return found;
        }

        private void UpdateInteractionScan(Camera cam, Keyboard kb)
        {
            // Nếu Chủ nhà đang cầm Điều khiển Tivi trên tay:
            // - Bấm [G]: đặt điều khiển trở lại bàn trà.
            // - Hướng về phía Tivi và bấm [E]: giơ điều khiển chiếu tia IR bật/tắt Tivi!
            if (_heldRemote != null)
            {
                if (kb != null && kb.gKey.wasPressedThisFrame)
                {
                    DropHeldTVRemote();
                    SetPrompt(string.Empty);
                    return;
                }

                bool pointingAtTV = _heldRemote.IsPointingAtTargetTV(cam.transform.position, cam.transform.forward, transform.position);
                if (pointingAtTV)
                {
                    SetPrompt(_heldRemote.GetHeldPrompt(true));
                    if (kb != null && kb.eKey.wasPressedThisFrame && !_isFiringRemote && _heldRemote.TargetTV != null)
                    {
                        _isFiringRemote = true;
                        SmartTVRemote activeRemote = _heldRemote;
                        Vector3 tvPos = activeRemote.TargetTV.ScreenCenterWorldPos;
                        PlayPressSwitchAnimation(
                            tvPos,
                            onPressImpact: () =>
                            {
                                if (activeRemote != null) activeRemote.FireToggleSignalAtTV();
                            },
                            onAnimationFinished: () =>
                            {
                                _isFiringRemote = false;
                            });
                    }
                    return;
                }
            }

            IHomeownerInteractable best = null;
            float bestScore = float.MaxValue;
            Vector3 eyePos = EyeWorldPosition;

            // 1. Ưu tiên cao nhất: tia chiếu từ tâm camera (hoặc con trỏ chuột khi đang mở chuột) bắn trúng đúng hộp Collider của từng công tắc
            Ray aimRay = (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null)
                ? cam.ScreenPointToRay(Mouse.current.position.ReadValue())
                : new Ray(cam.transform.position, cam.transform.forward);

            if (Physics.Raycast(aimRay, out RaycastHit hit, interactRange + _tpsDistance + 1.5f, ~0, QueryTriggerInteraction.Collide))
            {
                IHomeownerInteractable hitInteractable = hit.collider.GetComponentInParent<IHomeownerInteractable>();
                if (hitInteractable != null && hitInteractable.CanInteractFrom(eyePos))
                {
                    float distFromPlayer = Vector3.Distance(eyePos, hitInteractable.InteractionPoint);
                    if (distFromPlayer <= Mathf.Max(interactRange, hitInteractable.InteractionRadius))
                    {
                        best = hitInteractable;
                    }
                }
            }

            // 2. Dự phòng thông minh (đặc biệt tiện ở Góc nhìn thứ 3 khi có nhiều công tắc nằm sát nhau):
            // Chỉ xét các công tắc quay mặt về phía Chủ nhà (không bấm xuyên tường) và chọn nút gần tia nhìn nhất
            if (best == null)
            {
                var candidates = HomeownerInteractableRegistry.All;
                Vector3 playerPos = transform.position;
                Vector3 camPos = cam.transform.position;
                Vector3 camFwd = cam.transform.forward;

                for (int i = 0; i < candidates.Count; i++)
                {
                    IHomeownerInteractable interactable = candidates[i];
                    if (interactable == null) continue;
                    if (!interactable.CanInteractFrom(eyePos)) continue;

                    float distToPlayer = Vector3.Distance(playerPos, interactable.InteractionPoint);
                    if (distToPlayer > interactable.InteractionRadius) continue;

                    Vector3 toItem = interactable.InteractionPoint - camPos;
                    float angleDeg = toItem.sqrMagnitude > 0.0001f
                        ? Vector3.Angle(camFwd, toItem)
                        : 0f;

                    // Ưu tiên góc nhìn hướng thẳng vào công tắc (1° ~ 0.12m), giúp chọn chuẩn từng công tắc trong cụm 3 nút
                    float score = angleDeg * 0.12f + distToPlayer * 0.35f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = interactable;
                    }
                }
            }

            _focusedInteractable = best;
            if (best != null)
            {
                string prompt = _heldRemote != null
                    ? $"{best.InteractionPrompt}   |   [G] Đặt điều khiển lên bàn"
                    : best.InteractionPrompt;
                SetPrompt(prompt);
            }
            else if (_heldRemote != null)
            {
                SetPrompt(_heldRemote.GetHeldPrompt(false));
            }
            else
            {
                SetPrompt(string.Empty);
            }

            if (best != null && kb != null && kb.eKey.wasPressedThisFrame)
            {
                best.Interact(this);
            }
        }

        private void SetPrompt(string prompt)
        {
            if (_currentPrompt == prompt) return;
            _currentPrompt = prompt;
            OnInteractionPromptChanged?.Invoke(_currentPrompt);
        }

        private string ComputeCurrentZoneLabel()
        {
            Vector3 p = transform.position;
            if (p.z < -14.8f) return "Ngoài đường / Vỉa hè trước cổng";
            if (p.z < -8.2f) return "Sân vườn phía trước";
            if (p.z < -5.5f) return "Sảnh hiên tam cấp";
            if (p.y < 4.3f) return "Trong nhà • Tầng 1";
            if (p.y < 8.1f) return "Trong nhà • Tầng 2";
            return "Trong nhà • Tầng 3";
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

        #endregion
    }
}
