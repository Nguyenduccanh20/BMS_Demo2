using System;
using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    public enum SwitchVisualStyle
    {
        PushButton = 0,  // Nút nhấn tròn (như công tắc trụ cổng)
        RockerOnOff = 1  // Công tắc bập bênh ON / OFF gắn tường (cửa chính, đèn, thiết bị trong nhà)
    }

    /// <summary>
    /// Công tắc 3D gắn tường/trụ (hỗ trợ cả dạng Nút nhấn PushButton và Công tắc bập bênh ON/OFF).
    /// - Khi nhân vật nhấn [E] gần công tắc, nhân vật sẽ giơ tay vươn tới ấn công tắc vật lý.
    /// - Tự động phản hồi hình ảnh: nút thụt vào hoặc cần gạt bập bênh lật ON/OFF, kèm đèn LED báo trạng thái rõ ràng.
    /// </summary>
    public class SmartWallSwitch : MonoBehaviour, IHomeownerInteractable
    {
        [Header("Switch Metadata")]
        [SerializeField] private SwitchVisualStyle visualStyle = SwitchVisualStyle.PushButton;
        [SerializeField] private string deviceLabel = "Cổng 2 cánh";
        [SerializeField] private string openActionVerb = "Mở";
        [SerializeField] private string closeActionVerb = "Đóng";
        [SerializeField] private float interactionRadius = 2.65f;

        [Header("Push Button Visuals")]
        [SerializeField] private Transform buttonCap;
        [SerializeField] private MeshRenderer statusLedRenderer;
        [SerializeField] private MeshRenderer buttonHaloRenderer;

        [Header("ON / OFF Rocker Visuals")]
        [SerializeField] private Transform rockerPivot;
        [SerializeField] private MeshRenderer onLedRenderer;
        [SerializeField] private MeshRenderer offLedRenderer;
        [SerializeField] private float rockerTiltAngle = 14f;
        [SerializeField] private float rockerFlipSpeed = 14f;

        [Header("Button Press Feedback")]
        [SerializeField] private float buttonPressDepth = 0.016f;
        [SerializeField] private float buttonPressDuration = 0.24f;

        private Func<bool> _getIsOn;
        private Action _onToggle;
        private bool _currentIsOn;
        private bool _isBusy;

        private Vector3 _buttonBaseLocalPos;
        private bool _buttonPosCaptured;
        private float _buttonPressTimer;
        private float _currentRockerAngle;

        private Material _ledRuntimeMat;
        private Material _haloRuntimeMat;
        private Material _onLedRuntimeMat;
        private Material _offLedRuntimeMat;

        private static readonly Color LedOffColor = new Color(0.96f, 0.32f, 0.18f, 1f);
        private static readonly Color LedOnColor = new Color(0.10f, 0.88f, 0.48f, 1f);
        private static readonly Color LedDimColor = new Color(0.16f, 0.19f, 0.24f, 1f);

        public string InteractionPrompt
        {
            get
            {
                bool isOn = _getIsOn != null ? _getIsOn() : _currentIsOn;
                if (visualStyle == SwitchVisualStyle.RockerOnOff)
                {
                    return isOn
                        ? $"[E] Gạt công tắc OFF — {closeActionVerb} {deviceLabel}"
                        : $"[E] Gạt công tắc ON — {openActionVerb} {deviceLabel}";
                }

                string verb = isOn ? closeActionVerb : openActionVerb;
                return $"[E] Ấn công tắc {verb} {deviceLabel}";
            }
        }

        public Vector3 InteractionPoint
        {
            get
            {
                if (visualStyle == SwitchVisualStyle.RockerOnOff && rockerPivot != null)
                {
                    return rockerPivot.position;
                }
                return buttonCap != null ? buttonCap.position : transform.position;
            }
        }

        public float InteractionRadius => interactionRadius;

        /// <summary>
        /// Chỉ cho phép tương tác khi Chủ nhà đứng ở mặt trước của công tắc (không bao giờ bấm nhầm công tắc phía bên kia tường).
        /// </summary>
        public bool CanInteractFrom(Vector3 observerPosition)
        {
            Vector3 toObserver = observerPosition - InteractionPoint;
            if (toObserver.sqrMagnitude < 0.0001f) return true;
            return Vector3.Dot(transform.forward, toObserver.normalized) > 0.05f;
        }

        private void Awake()
        {
            CaptureButtonBase();
            PrepareRuntimeIndicatorMaterials();
            _currentRockerAngle = _currentIsOn ? -rockerTiltAngle : rockerTiltAngle;
            ApplyRockerRotationImmediate();
            ApplyIndicatorVisual(_currentIsOn);
        }

        private void OnEnable()
        {
            HomeownerInteractableRegistry.Register(this);
        }

        private void OnDisable()
        {
            HomeownerInteractableRegistry.Unregister(this);
        }

        private void OnDestroy()
        {
            if (_ledRuntimeMat != null) Destroy(_ledRuntimeMat);
            if (_haloRuntimeMat != null) Destroy(_haloRuntimeMat);
            if (_onLedRuntimeMat != null) Destroy(_onLedRuntimeMat);
            if (_offLedRuntimeMat != null) Destroy(_offLedRuntimeMat);
        }

        private void Update()
        {
            if (_buttonPressTimer > 0f && buttonCap != null && _buttonPosCaptured)
            {
                _buttonPressTimer = Mathf.Max(0f, _buttonPressTimer - Time.deltaTime);
                float normalized = 1f - (_buttonPressTimer / Mathf.Max(0.01f, buttonPressDuration));
                float push = Mathf.Sin(normalized * Mathf.PI) * buttonPressDepth;
                buttonCap.localPosition = _buttonBaseLocalPos - Vector3.forward * push;
            }

            if (visualStyle == SwitchVisualStyle.RockerOnOff && rockerPivot != null)
            {
                float targetAngle = _currentIsOn ? -rockerTiltAngle : rockerTiltAngle;
                if (!Mathf.Approximately(_currentRockerAngle, targetAngle))
                {
                    float t = 1f - Mathf.Exp(-rockerFlipSpeed * Time.deltaTime);
                    _currentRockerAngle = Mathf.Lerp(_currentRockerAngle, targetAngle, t);
                    if (Mathf.Abs(_currentRockerAngle - targetAngle) < 0.05f)
                    {
                        _currentRockerAngle = targetAngle;
                    }
                    ApplyRockerRotationImmediate();
                }
            }
        }

        public void WireVisuals(
            string label,
            string openVerb,
            string closeVerb,
            Transform cap,
            MeshRenderer ledRenderer,
            MeshRenderer haloRenderer,
            float radius = 2.65f)
        {
            visualStyle = SwitchVisualStyle.PushButton;
            deviceLabel = label;
            openActionVerb = openVerb;
            closeActionVerb = closeVerb;
            buttonCap = cap;
            statusLedRenderer = ledRenderer;
            buttonHaloRenderer = haloRenderer;
            interactionRadius = radius;
            CaptureButtonBase();
        }

        public void WireRockerOnOffVisuals(
            string label,
            string openVerb,
            string closeVerb,
            Transform rocker,
            MeshRenderer onLed,
            MeshRenderer offLed,
            float radius = 2.55f)
        {
            visualStyle = SwitchVisualStyle.RockerOnOff;
            deviceLabel = label;
            openActionVerb = openVerb;
            closeActionVerb = closeVerb;
            rockerPivot = rocker;
            onLedRenderer = onLed;
            offLedRenderer = offLed;
            interactionRadius = radius;
            _currentRockerAngle = _currentIsOn ? -rockerTiltAngle : rockerTiltAngle;
            ApplyRockerRotationImmediate();
        }

        public void BindDevice(Func<bool> getIsOn, Action onToggle)
        {
            _getIsOn = getIsOn;
            _onToggle = onToggle;
            bool initialOn = _getIsOn != null && _getIsOn();
            RefreshState(initialOn);
            _currentRockerAngle = initialOn ? -rockerTiltAngle : rockerTiltAngle;
            ApplyRockerRotationImmediate();
        }

        public void RefreshState(bool isOn)
        {
            _currentIsOn = isOn;
            ApplyIndicatorVisual(isOn);
        }

        public void Interact(HomeownerCharacterController homeowner)
        {
            if (_isBusy) return;

            Vector3 targetPos = InteractionPoint;
            if (homeowner != null)
            {
                _isBusy = true;
                homeowner.PlayPressSwitchAnimation(
                    targetPos,
                    onPressImpact: () =>
                    {
                        PlayPhysicalFeedback();
                        _onToggle?.Invoke();
                        if (_getIsOn != null)
                        {
                            RefreshState(_getIsOn());
                        }
                    },
                    onAnimationFinished: () =>
                    {
                        _isBusy = false;
                    });
            }
            else
            {
                PlayPhysicalFeedback();
                _onToggle?.Invoke();
                if (_getIsOn != null)
                {
                    RefreshState(_getIsOn());
                }
            }
        }

        private void PlayPhysicalFeedback()
        {
            if (visualStyle == SwitchVisualStyle.PushButton)
            {
                CaptureButtonBase();
                _buttonPressTimer = buttonPressDuration;
            }
        }

        private void ApplyRockerRotationImmediate()
        {
            if (rockerPivot != null)
            {
                rockerPivot.localRotation = Quaternion.Euler(_currentRockerAngle, 0f, 0f);
            }
        }

        private void CaptureButtonBase()
        {
            if (buttonCap != null && !_buttonPosCaptured)
            {
                _buttonBaseLocalPos = buttonCap.localPosition;
                _buttonPosCaptured = true;
            }
        }

        private void PrepareRuntimeIndicatorMaterials()
        {
            if (!Application.isPlaying) return;
            Shader fallbackLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (statusLedRenderer != null && _ledRuntimeMat == null)
            {
                _ledRuntimeMat = statusLedRenderer.sharedMaterial != null
                    ? new Material(statusLedRenderer.sharedMaterial)
                    : new Material(fallbackLit);
                statusLedRenderer.sharedMaterial = _ledRuntimeMat;
            }

            if (buttonHaloRenderer != null && _haloRuntimeMat == null)
            {
                _haloRuntimeMat = buttonHaloRenderer.sharedMaterial != null
                    ? new Material(buttonHaloRenderer.sharedMaterial)
                    : new Material(fallbackLit);
                buttonHaloRenderer.sharedMaterial = _haloRuntimeMat;
            }

            if (onLedRenderer != null && _onLedRuntimeMat == null)
            {
                _onLedRuntimeMat = onLedRenderer.sharedMaterial != null
                    ? new Material(onLedRenderer.sharedMaterial)
                    : new Material(fallbackLit);
                onLedRenderer.sharedMaterial = _onLedRuntimeMat;
            }

            if (offLedRenderer != null && _offLedRuntimeMat == null)
            {
                _offLedRuntimeMat = offLedRenderer.sharedMaterial != null
                    ? new Material(offLedRenderer.sharedMaterial)
                    : new Material(fallbackLit);
                offLedRenderer.sharedMaterial = _offLedRuntimeMat;
            }
        }

        private void ApplyIndicatorVisual(bool isOn)
        {
            if (!Application.isPlaying) return;

            PrepareRuntimeIndicatorMaterials();

            if (visualStyle == SwitchVisualStyle.PushButton)
            {
                Color targetColor = isOn ? LedOnColor : LedOffColor;
                SetEmissiveColor(_ledRuntimeMat, targetColor, 2.8f);
                SetEmissiveColor(_haloRuntimeMat, targetColor, 1.8f);
            }
            else
            {
                // Công tắc ON/OFF: Đèn trên xanh ngọc sáng khi ON, đèn dưới đỏ cam sáng khi OFF
                SetEmissiveColor(_onLedRuntimeMat, isOn ? LedOnColor : LedDimColor, isOn ? 2.8f : 0f);
                SetEmissiveColor(_offLedRuntimeMat, isOn ? LedDimColor : LedOffColor, isOn ? 0f : 2.6f);
            }
        }

        private static void SetEmissiveColor(Material mat, Color col, float emissionIntensity)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            if (emissionIntensity > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", col * emissionIntensity);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            }
        }
    }
}
