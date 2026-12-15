using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// Chiếc điều khiển Tivi 3D dạng ON/OFF đặt trên bàn trà:
    /// - Khi đặt trên bàn: Chủ nhà bấm [E] để giơ tay cầm điều khiển lên tay phải.
    /// - Khi đang cầm trên tay: chiếu về phía Tivi và bấm [E] để phát tín hiệu hồng ngoại bật/tắt Tivi.
    /// - Bấm [G] bất cứ lúc nào để đặt gọn điều khiển trở lại vị trí cũ trên bàn.
    /// </summary>
    public class SmartTVRemote : MonoBehaviour, IHomeownerInteractable
    {
        [Header("Remote Metadata")]
        [SerializeField] private string remoteLabel = "Điều khiển Tivi Phòng khách";
        [SerializeField] private float pickupRadius = 2.65f;
        [SerializeField] private float tvAimMaxDistance = 7.2f;
        [SerializeField] private float tvAimMaxAngleDeg = 46f;

        [Header("Linked TV & Visuals")]
        [SerializeField] private SmartTVController targetTV;
        [SerializeField] private MeshRenderer powerButtonRenderer;
        [SerializeField] private MeshRenderer irTipRenderer;
        [SerializeField] private LineRenderer irBeamLine;

        public SmartTVController TargetTV => targetTV;
        public bool IsHeld => _isHeld;
        public string RemoteLabel => remoteLabel;

        public string InteractionPrompt => _isHeld
            ? string.Empty
            : $"[E] Cầm {remoteLabel}";

        public Vector3 InteractionPoint => transform.position;
        public float InteractionRadius => pickupRadius;

        private bool _isHeld;
        private Transform _originalParent;
        private Vector3 _tableLocalPos;
        private Quaternion _tableLocalRot;
        private Vector3 _tableLocalScale;
        private bool _tablePoseCaptured;
        private Collider[] _colliders;

        private Material _powerBtnRuntimeMat;
        private Material _irTipRuntimeMat;
        private float _irFlashTimer;
        private const float IrFlashDuration = 0.20f;

        private static readonly Color PowerOffColor = new Color(0.94f, 0.24f, 0.20f, 1f);
        private static readonly Color PowerOnColor = new Color(0.10f, 0.88f, 0.48f, 1f);

        private void Awake()
        {
            CaptureTablePose();
            _colliders = GetComponentsInChildren<Collider>(true);
            PrepareRuntimeMaterials();
            if (irBeamLine != null) irBeamLine.enabled = false;
            SyncPowerButtonVisual();
        }

        private void OnEnable()
        {
            HomeownerInteractableRegistry.Register(this);
            if (targetTV != null)
            {
                targetTV.OnPowerChanged += HandleTVPowerChanged;
            }
        }

        private void OnDisable()
        {
            HomeownerInteractableRegistry.Unregister(this);
            if (targetTV != null)
            {
                targetTV.OnPowerChanged -= HandleTVPowerChanged;
            }
        }

        private void OnDestroy()
        {
            if (_powerBtnRuntimeMat != null) Destroy(_powerBtnRuntimeMat);
            if (_irTipRuntimeMat != null) Destroy(_irTipRuntimeMat);
        }

        private void Update()
        {
            if (_irFlashTimer > 0f)
            {
                _irFlashTimer = Mathf.Max(0f, _irFlashTimer - Time.deltaTime);
                bool active = _irFlashTimer > 0f;
                if (irBeamLine != null)
                {
                    irBeamLine.enabled = active;
                    if (active && irTipRenderer != null && targetTV != null)
                    {
                        irBeamLine.SetPosition(0, irTipRenderer.transform.position);
                        irBeamLine.SetPosition(1, targetTV.ScreenCenterWorldPos);
                    }
                }
                UpdateIrTipGlow(active);
            }
        }

        public void WireRemote(
            string label,
            SmartTVController tv,
            MeshRenderer powerBtn,
            MeshRenderer irTip,
            LineRenderer beam)
        {
            remoteLabel = label;
            if (targetTV != null) targetTV.OnPowerChanged -= HandleTVPowerChanged;
            targetTV = tv;
            if (targetTV != null && isActiveAndEnabled) targetTV.OnPowerChanged += HandleTVPowerChanged;

            powerButtonRenderer = powerBtn;
            irTipRenderer = irTip;
            irBeamLine = beam;
            CaptureTablePose();
            SyncPowerButtonVisual();
        }

        public bool CanInteractFrom(Vector3 observerPosition)
        {
            if (_isHeld) return false;
            float dy = Mathf.Abs(observerPosition.y - transform.position.y);
            return dy <= 2.2f;
        }

        public void Interact(HomeownerCharacterController homeowner)
        {
            if (_isHeld || homeowner == null) return;

            homeowner.PlayPressSwitchAnimation(
                transform.position,
                onPressImpact: () => homeowner.PickupTVRemote(this),
                onAnimationFinished: null);
        }

        /// <summary>
        /// Gắn chiếc điều khiển vào bàn tay phải của Chủ nhà.
        /// </summary>
        public void AttachToHand(Transform handHoldAnchor)
        {
            CaptureTablePose();
            _isHeld = true;
            SetCollidersEnabled(false);

            transform.SetParent(handHoldAnchor, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = _tableLocalScale;
        }

        /// <summary>
        /// Đặt chiếc điều khiển trở lại đúng vị trí ban đầu trên bàn trà.
        /// </summary>
        public void ReturnToTable()
        {
            _isHeld = false;
            if (irBeamLine != null) irBeamLine.enabled = false;
            _irFlashTimer = 0f;
            UpdateIrTipGlow(false);

            if (_tablePoseCaptured)
            {
                transform.SetParent(_originalParent, false);
                transform.localPosition = _tableLocalPos;
                transform.localRotation = _tableLocalRot;
                transform.localScale = _tableLocalScale;
            }

            SetCollidersEnabled(true);
        }

        /// <summary>
        /// Kiểm tra nhân vật có đang đứng trong phòng và hướng về phía Tivi gắn với điều khiển này không.
        /// </summary>
        public bool IsPointingAtTargetTV(Vector3 camPos, Vector3 camForward, Vector3 playerPos)
        {
            if (targetTV == null) return false;

            Vector3 tvPos = targetTV.ScreenCenterWorldPos;
            float dist = Vector3.Distance(playerPos, tvPos);
            if (dist > tvAimMaxDistance) return false;
            if (Mathf.Abs(playerPos.y - (tvPos.y - 1.25f)) > 2.2f) return false;

            Vector3 toTV = tvPos - camPos;
            if (toTV.sqrMagnitude < 0.01f) return true;
            float angle = Vector3.Angle(camForward, toTV);
            return angle <= tvAimMaxAngleDeg;
        }

        /// <summary>
        /// Phát xung tín hiệu IR chiếu thẳng từ đầu điều khiển tới Tivi và bật/tắt Tivi.
        /// </summary>
        public void FireToggleSignalAtTV()
        {
            if (targetTV == null) return;

            _irFlashTimer = IrFlashDuration;
            if (irBeamLine != null && irTipRenderer != null)
            {
                irBeamLine.enabled = true;
                irBeamLine.SetPosition(0, irTipRenderer.transform.position);
                irBeamLine.SetPosition(1, targetTV.ScreenCenterWorldPos);
            }
            UpdateIrTipGlow(true);

            targetTV.TogglePower();
            SyncPowerButtonVisual();
        }

        public string GetHeldPrompt(bool pointingAtTV)
        {
            if (targetTV == null) return "[G] Đặt điều khiển lại lên bàn";

            if (pointingAtTV)
            {
                string action = targetTV.IsOn ? "TẮT" : "BẬT";
                return $"[E] Chiếu điều khiển {action} {targetTV.TVDisplayName}   |   [G] Đặt lại lên bàn";
            }

            return $"Đang cầm {remoteLabel}  •  Hướng vào {targetTV.TVDisplayName} bấm [E]   |   [G] Đặt lại lên bàn";
        }

        private void HandleTVPowerChanged(bool _)
        {
            SyncPowerButtonVisual();
        }

        private void CaptureTablePose()
        {
            if (_tablePoseCaptured || _isHeld) return;
            _originalParent = transform.parent;
            _tableLocalPos = transform.localPosition;
            _tableLocalRot = transform.localRotation;
            _tableLocalScale = transform.localScale;
            _tablePoseCaptured = true;
        }

        private void SetCollidersEnabled(bool enabled)
        {
            if (_colliders == null) _colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < _colliders.Length; i++)
            {
                if (_colliders[i] != null) _colliders[i].enabled = enabled;
            }
        }

        private void PrepareRuntimeMaterials()
        {
            if (!Application.isPlaying) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (powerButtonRenderer != null && _powerBtnRuntimeMat == null)
            {
                _powerBtnRuntimeMat = new Material(lit) { name = "Mat_Remote_PowerBtnRT" };
                powerButtonRenderer.sharedMaterial = _powerBtnRuntimeMat;
            }

            if (irTipRenderer != null && _irTipRuntimeMat == null)
            {
                _irTipRuntimeMat = new Material(lit) { name = "Mat_Remote_IrTipRT" };
                irTipRenderer.sharedMaterial = _irTipRuntimeMat;
            }
        }

        private void SyncPowerButtonVisual()
        {
            if (!Application.isPlaying) return;
            PrepareRuntimeMaterials();
            if (_powerBtnRuntimeMat == null) return;

            bool tvOn = targetTV != null && targetTV.IsOn;
            Color c = tvOn ? PowerOnColor : PowerOffColor;
            if (_powerBtnRuntimeMat.HasProperty("_BaseColor")) _powerBtnRuntimeMat.SetColor("_BaseColor", c);
            _powerBtnRuntimeMat.EnableKeyword("_EMISSION");
            if (_powerBtnRuntimeMat.HasProperty("_EmissionColor")) _powerBtnRuntimeMat.SetColor("_EmissionColor", c * 2.2f);
        }

        private void UpdateIrTipGlow(bool flashing)
        {
            if (_irTipRuntimeMat == null) return;
            Color c = flashing ? new Color(0.25f, 0.92f, 1f, 1f) : new Color(0.18f, 0.06f, 0.08f, 1f);
            if (_irTipRuntimeMat.HasProperty("_BaseColor")) _irTipRuntimeMat.SetColor("_BaseColor", c);
            if (flashing)
            {
                _irTipRuntimeMat.EnableKeyword("_EMISSION");
                if (_irTipRuntimeMat.HasProperty("_EmissionColor")) _irTipRuntimeMat.SetColor("_EmissionColor", c * 4.0f);
            }
            else
            {
                _irTipRuntimeMat.DisableKeyword("_EMISSION");
                if (_irTipRuntimeMat.HasProperty("_EmissionColor")) _irTipRuntimeMat.SetColor("_EmissionColor", Color.black);
            }
        }
    }
}
