using System;
using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// Hoạt ảnh thủ tục (Procedural Animation) mượt mà cho hình nhân vật Chủ nhà đơn giản:
    /// - Đung đưa tay chân đối xứng tự nhiên theo tốc độ di chuyển (đi bộ / đi nhanh).
    /// - Nhún thân nhẹ theo nhịp bước chân và nhịp thở nhẹ khi đứng yên.
    /// - Động tác giơ tay phải vươn tới ấn công tắc vật lý (hiển thị đẹp ở cả Góc nhìn thứ 3 và Góc nhìn thứ 1!).
    /// - Ẩn/hiện lưới nhân vật sạch sẽ khi chuyển đổi giữa FPS và TPS.
    /// </summary>
    public class HomeownerCharacterAnimator : MonoBehaviour
    {
        [Header("Rig Pivots")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform hipsPivot;
        [SerializeField] private Transform torsoPivot;
        [SerializeField] private Transform headPivot;
        [SerializeField] private Transform leftArmPivot;
        [SerializeField] private Transform rightArmPivot;
        [SerializeField] private Transform leftLegPivot;
        [SerializeField] private Transform rightLegPivot;

        [Header("Walk Animation Tuning")]
        [SerializeField] private float strideFrequency = 2.55f;
        [SerializeField] private float maxLegSwingAngle = 34f;
        [SerializeField] private float maxArmSwingAngle = 26f;
        [SerializeField] private float walkBobAmplitude = 0.032f;
        [SerializeField] private float idleBreathAmplitude = 0.008f;
        [SerializeField] private float idleBreathSpeed = 1.9f;
        [SerializeField] private float blendSharpness = 12f;

        [Header("Button Press Gesture Tuning")]
        [SerializeField] private float pressReachDuration = 0.26f;
        [SerializeField] private float pressHoldDuration = 0.14f;
        [SerializeField] private float pressReturnDuration = 0.28f;
        [SerializeField] private float pressShoulderForwardBoost = 0.06f;

        private float _walkPhase;
        private float _blendWeight;
        private Vector3 _hipsBaseLocalPos;
        private bool _hipsBaseCaptured;
        private Vector3 _rightArmBaseLocalPos;
        private bool _rightArmBaseCaptured;

        private Renderer[] _cachedRenderers;
        private Renderer[] _rightArmRenderers;
        private bool _isFirstPersonHidden;

        // Trạng thái động tác giơ tay ấn công tắc / cầm điều khiển
        private bool _isPressingButton;
        private bool _isHoldingItem;
        private float _holdPoseWeight;
        private float _pressElapsed;
        private bool _pressImpactFired;
        private Vector3 _pressTargetWorldPos;
        private Action _onPressImpact;
        private Action _onPressFinished;

        private Transform _remoteHoldAnchor;

        public bool IsPressingButton => _isPressingButton;
        public bool IsHoldingItem => _isHoldingItem;

        /// <summary>
        /// Điểm neo gắn chiếc điều khiển Tivi ngay trong lòng bàn tay phải (đầu IR hướng thẳng theo chiều cánh tay vươn ra).
        /// </summary>
        public Transform GetOrCreateRemoteHoldAnchor()
        {
            if (_remoteHoldAnchor != null) return _remoteHoldAnchor;
            if (rightArmPivot == null) return transform;

            Transform existing = rightArmPivot.Find("RemoteHoldAnchor");
            if (existing != null)
            {
                _remoteHoldAnchor = existing;
                return _remoteHoldAnchor;
            }

            GameObject go = new GameObject("RemoteHoldAnchor");
            go.transform.SetParent(rightArmPivot, false);
            go.transform.localPosition = new Vector3(0f, -0.56f, 0.045f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = Vector3.one;
            _remoteHoldAnchor = go.transform;
            return _remoteHoldAnchor;
        }

        public void SetHoldingItem(bool holding)
        {
            _isHoldingItem = holding;
            CacheRenderers();
            ApplyRendererVisibility();
        }

        public void WireRig(
            Transform visual,
            Transform hips,
            Transform torso,
            Transform head,
            Transform leftArm,
            Transform rightArm,
            Transform leftLeg,
            Transform rightLeg)
        {
            visualRoot = visual;
            hipsPivot = hips;
            torsoPivot = torso;
            headPivot = head;
            leftArmPivot = leftArm;
            rightArmPivot = rightArm;
            leftLegPivot = leftLeg;
            rightLegPivot = rightLeg;

            CaptureBasePositions();
            CacheRenderers();
        }

        private void Awake()
        {
            CaptureBasePositions();
            CacheRenderers();
        }

        /// <summary>
        /// Kích hoạt động tác giơ tay phải vươn tới ấn vào vị trí nút công tắc 3D.
        /// </summary>
        public void PlayButtonPressAnimation(Vector3 targetWorldPos, Action onImpact, Action onFinished = null)
        {
            CaptureBasePositions();
            _isPressingButton = true;
            _pressElapsed = 0f;
            _pressImpactFired = false;
            _pressTargetWorldPos = targetWorldPos;
            _onPressImpact = onImpact;
            _onPressFinished = onFinished;

            // Nếu đang ở Góc nhìn thứ 1 (FPS): tạm hiện riêng cánh tay phải để người chơi thấy tay mình vươn ra ấn nút!
            ApplyRendererVisibility();
        }

        /// <summary>
        /// Cập nhật chuyển động tay, chân, thân, đầu và động tác ấn công tắc.
        /// </summary>
        public void UpdateProceduralAnimation(float horizontalSpeed, float referenceWalkSpeed, bool isGrounded, float headPitchDegrees, float deltaTime)
        {
            if (deltaTime <= 0f) return;

            CaptureBasePositions();

            float normalizedSpeed = referenceWalkSpeed > 0.01f
                ? Mathf.Clamp(horizontalSpeed / referenceWalkSpeed, 0f, 1.65f)
                : 0f;

            float targetBlend = (isGrounded && normalizedSpeed > 0.05f) ? Mathf.Clamp01(normalizedSpeed) : 0f;
            float smooth = 1f - Mathf.Exp(-blendSharpness * deltaTime);
            _blendWeight = Mathf.Lerp(_blendWeight, targetBlend, smooth);

            if (_blendWeight > 0.01f)
            {
                float speedScale = Mathf.Lerp(0.75f, 1.38f, Mathf.Clamp01(normalizedSpeed / 1.4f));
                _walkPhase += deltaTime * strideFrequency * speedScale * Mathf.PI * 2f;
                if (_walkPhase > Mathf.PI * 200f) _walkPhase -= Mathf.PI * 200f;
            }

            float sinCycle = Mathf.Sin(_walkPhase);
            float doubleSin = Mathf.Abs(Mathf.Sin(_walkPhase));

            float legAngle = sinCycle * maxLegSwingAngle * _blendWeight;
            float armAngle = sinCycle * maxArmSwingAngle * _blendWeight;

            // Chân trái / phải đung đưa ngược chiều
            if (leftLegPivot != null)
                leftLegPivot.localRotation = Quaternion.Euler(legAngle, 0f, 0f);
            if (rightLegPivot != null)
                rightLegPivot.localRotation = Quaternion.Euler(-legAngle, 0f, 0f);

            // Tay trái đung đưa bình thường
            if (leftArmPivot != null)
                leftArmPivot.localRotation = Quaternion.Euler(-armAngle, 0f, 5f);

            // Tính trọng số động tác giơ tay phải ấn công tắc
            float pressWeight = 0f;
            float pressPushBoost = 0f;
            if (_isPressingButton)
            {
                _pressElapsed += deltaTime;
                float totalDur = pressReachDuration + pressHoldDuration + pressReturnDuration;

                if (_pressElapsed < pressReachDuration)
                {
                    float u = _pressElapsed / Mathf.Max(0.01f, pressReachDuration);
                    pressWeight = Mathf.SmoothStep(0f, 1f, u);
                }
                else if (_pressElapsed < pressReachDuration + pressHoldDuration)
                {
                    pressWeight = 1f;
                    float holdU = (_pressElapsed - pressReachDuration) / Mathf.Max(0.01f, pressHoldDuration);
                    pressPushBoost = Mathf.Sin(holdU * Mathf.PI);

                    if (!_pressImpactFired)
                    {
                        _pressImpactFired = true;
                        _onPressImpact?.Invoke();
                    }
                }
                else if (_pressElapsed < totalDur)
                {
                    if (!_pressImpactFired)
                    {
                        _pressImpactFired = true;
                        _onPressImpact?.Invoke();
                    }
                    float u = (_pressElapsed - pressReachDuration - pressHoldDuration) / Mathf.Max(0.01f, pressReturnDuration);
                    pressWeight = 1f - Mathf.SmoothStep(0f, 1f, u);
                }
                else
                {
                    if (!_pressImpactFired)
                    {
                        _pressImpactFired = true;
                        _onPressImpact?.Invoke();
                    }
                    _isPressingButton = false;
                    pressWeight = 0f;
                    ApplyRendererVisibility();

                    Action finished = _onPressFinished;
                    _onPressImpact = null;
                    _onPressFinished = null;
                    finished?.Invoke();
                }
            }

            // Nhún hông nhẹ theo nhịp bước chân + nhịp thở khi đứng yên
            if (hipsPivot != null)
            {
                float walkBob = doubleSin * walkBobAmplitude * _blendWeight;
                float idleBreath = Mathf.Sin(Time.time * idleBreathSpeed) * idleBreathAmplitude * (1f - _blendWeight);
                Vector3 pos = _hipsBaseLocalPos;
                pos.y += walkBob + idleBreath;
                hipsPivot.localPosition = pos;
            }

            // Thân trên: nghiêng nhẹ về trước và hơi xoay vai về hướng nút ấn khi giơ tay
            if (torsoPivot != null)
            {
                float leanForward = 4.5f * _blendWeight + 7.5f * pressWeight;
                float twistY = sinCycle * 3.5f * _blendWeight - 10.0f * pressWeight;
                torsoPivot.localRotation = Quaternion.Euler(leanForward, twistY, 0f);
            }

            // Tay phải: hòa trộn mượt giữa tư thế đi bộ, tư thế cầm điều khiển sẵn sàng và động tác giơ tay ấn nút/chiếu điều khiển
            float targetHold = _isHoldingItem ? 1f : 0f;
            _holdPoseWeight = Mathf.Lerp(_holdPoseWeight, targetHold, 1f - Mathf.Exp(-10f * deltaTime));

            if (rightArmPivot != null)
            {
                Quaternion walkArmRot = Quaternion.Euler(armAngle, 0f, -5f);
                Quaternion holdReadyRot = Quaternion.Euler(-66f, -8f, -4f);
                Quaternion baseArmRot = Quaternion.Slerp(walkArmRot, holdReadyRot, _holdPoseWeight);

                if (pressWeight > 0.001f && torsoPivot != null)
                {
                    Vector3 toTarget = torsoPivot.InverseTransformPoint(_pressTargetWorldPos) - _rightArmBaseLocalPos;
                    float horizDist = Mathf.Max(0.18f, Mathf.Sqrt(toTarget.x * toTarget.x + toTarget.z * toTarget.z));
                    float elevDeg = Mathf.Atan2(toTarget.y, horizDist) * Mathf.Rad2Deg;

                    // Tay dựng xuôi theo -Y -> xoay X = -90° đưa tay thẳng ra trước (+Z)
                    float armPitch = Mathf.Clamp(-90f - elevDeg, -132f, -48f);
                    float aimYaw = Mathf.Clamp(Mathf.Atan2(toTarget.x, Mathf.Max(0.20f, toTarget.z)) * Mathf.Rad2Deg, -34f, 24f);

                    Quaternion pressRot = Quaternion.Euler(0f, aimYaw, 0f) * Quaternion.Euler(armPitch, 0f, -3f);
                    rightArmPivot.localRotation = Quaternion.Slerp(baseArmRot, pressRot, pressWeight);

                    // Hơi vươn vai về trước ở khoảnh khắc đầu ngón tay chạm nút / chiếu điều khiển
                    Vector3 armPos = _rightArmBaseLocalPos;
                    armPos.z += pressShoulderForwardBoost * (0.45f * pressWeight + 0.55f * pressPushBoost);
                    rightArmPivot.localPosition = armPos;
                }
                else
                {
                    rightArmPivot.localRotation = baseArmRot;
                    rightArmPivot.localPosition = _rightArmBaseLocalPos;
                }
            }

            // Đầu nhìn nhẹ theo góc ngẩng/cúi của camera
            if (headPivot != null)
            {
                float clampedPitch = Mathf.Clamp(headPitchDegrees * 0.45f, -25f, 25f);
                headPivot.localRotation = Quaternion.Euler(clampedPitch, 0f, 0f);
            }
        }

        /// <summary>
        /// Ở Góc nhìn thứ 1 (FPS): ẩn thân nhân vật khỏi camera (chỉ tạm hiện cánh tay phải khi đang giơ tay ấn nút).
        /// Ở Góc nhìn thứ 3 (TPS) hoặc Toàn cảnh: hiển thị đầy đủ nhân vật Chủ nhà.
        /// </summary>
        public void SetFirstPersonHidden(bool hideForFirstPerson)
        {
            if (_isFirstPersonHidden == hideForFirstPerson && _cachedRenderers != null) return;
            _isFirstPersonHidden = hideForFirstPerson;
            ApplyRendererVisibility();
        }

        private void ApplyRendererVisibility()
        {
            if (_cachedRenderers == null || _cachedRenderers.Length == 0)
            {
                CacheRenderers();
            }

            if (_cachedRenderers == null) return;

            for (int i = 0; i < _cachedRenderers.Length; i++)
            {
                Renderer r = _cachedRenderers[i];
                if (r == null) continue;
                r.enabled = !_isFirstPersonHidden;
            }

            // Khi ở Góc nhìn thứ 1 mà đang giơ tay ấn nút hoặc đang cầm điều khiển TV: hiện riêng cánh tay phải (+ điều khiển)
            if (_isFirstPersonHidden && (_isPressingButton || _isHoldingItem) && _rightArmRenderers != null)
            {
                for (int i = 0; i < _rightArmRenderers.Length; i++)
                {
                    if (_rightArmRenderers[i] != null)
                    {
                        _rightArmRenderers[i].enabled = true;
                    }
                }
            }
        }

        private void CaptureBasePositions()
        {
            if (hipsPivot != null && !_hipsBaseCaptured)
            {
                _hipsBaseLocalPos = hipsPivot.localPosition;
                _hipsBaseCaptured = true;
            }
            if (rightArmPivot != null && !_rightArmBaseCaptured)
            {
                _rightArmBaseLocalPos = rightArmPivot.localPosition;
                _rightArmBaseCaptured = true;
            }
        }

        private void CacheRenderers()
        {
            Transform root = visualRoot != null ? visualRoot : transform;
            _cachedRenderers = root.GetComponentsInChildren<Renderer>(includeInactive: true);
            _rightArmRenderers = rightArmPivot != null
                ? rightArmPivot.GetComponentsInChildren<Renderer>(includeInactive: true)
                : Array.Empty<Renderer>();
        }
    }
}
