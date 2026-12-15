using System;
using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// Cửa gỗ 1 cánh có tay cầm đồng thau 2 mặt (dùng cho các Phòng ngủ & 2 cửa ra vào Gara ô tô).
    /// - Không mở tự động: chỉ mở/đóng khi Chủ nhà đứng gần tay cầm và bấm [E].
    /// - Khi bấm [E]: Chủ nhà giơ tay nắm tay cầm phía mình đứng -> tay cầm đồng gạt xuống 35° -> cánh cửa gỗ xoay mở mượt.
    /// - Khi cửa đã mở (> 55%), Collider cánh chuyển sang Trigger để đi qua mượt mà không vướng vai nhưng vẫn bấm [E] đóng lại được.
    /// </summary>
    public class SingleWoodDoor : MonoBehaviour, IHomeownerInteractable
    {
        [Header("Door Metadata")]
        [SerializeField] private string doorLabel = "Cửa gỗ";
        [SerializeField] private float openAngleSigned = -92f;
        [SerializeField] private float openSpeed = 2.0f;
        [SerializeField] private float interactionRadius = 2.45f;

        [Header("Door Leaf & Animated Handles")]
        [SerializeField] private Transform leafPivot;
        [SerializeField] private Transform frontHandlePivot;
        [SerializeField] private Transform backHandlePivot;
        [SerializeField] private float handleTiltSign = 1f;

        public event Action<bool> OnDoorStateChanged;

        public bool IsOpen => _targetOpen;

        private Quaternion _closedRot;
        private bool _rotCaptured;
        private float _openProgress;
        private bool _targetOpen;
        private bool _isBusy;
        private Collider[] _leafColliders;

        private float _handleTurnTimer;
        private const float HandleTurnDuration = 0.34f;
        private const float HandlePressAngle = 35f;

        public string InteractionPrompt => _targetOpen
            ? $"[E] Nắm tay cầm Đóng {doorLabel}"
            : $"[E] Nắm tay cầm Mở {doorLabel}";

        public Vector3 InteractionPoint
        {
            get
            {
                if (frontHandlePivot != null && backHandlePivot != null)
                {
                    return (frontHandlePivot.position + backHandlePivot.position) * 0.5f;
                }
                if (frontHandlePivot != null) return frontHandlePivot.position;
                return transform.position + Vector3.up * 1.05f;
            }
        }

        public float InteractionRadius => interactionRadius;

        private void Awake()
        {
            CaptureClosedRotation();
            CacheLeafColliders();
            UpdateLeafColliderTriggers();
        }

        private void OnEnable()
        {
            HomeownerInteractableRegistry.Register(this);
        }

        private void OnDisable()
        {
            HomeownerInteractableRegistry.Unregister(this);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_handleTurnTimer > 0f)
            {
                _handleTurnTimer = Mathf.Max(0f, _handleTurnTimer - dt);
                float u = 1f - (_handleTurnTimer / HandleTurnDuration);
                float leverAngle = Mathf.Sin(u * Mathf.PI) * HandlePressAngle * handleTiltSign;
                ApplyHandleAngle(leverAngle);
            }

            if (_rotCaptured && leafPivot != null)
            {
                float target = _targetOpen ? 1f : 0f;
                if (!Mathf.Approximately(_openProgress, target))
                {
                    _openProgress = Mathf.MoveTowards(_openProgress, target, openSpeed * dt);
                    float eased = Mathf.SmoothStep(0f, 1f, _openProgress);
                    leafPivot.localRotation = _closedRot * Quaternion.Euler(0f, openAngleSigned * eased, 0f);
                    UpdateLeafColliderTriggers();
                }
            }
        }

        public void WireDoor(
            string label,
            Transform pivot,
            Transform frontHandle,
            Transform backHandle,
            float signedOpenAngle,
            float leverSign = 1f)
        {
            doorLabel = label;
            leafPivot = pivot;
            frontHandlePivot = frontHandle;
            backHandlePivot = backHandle;
            openAngleSigned = signedOpenAngle;
            handleTiltSign = leverSign;
            _rotCaptured = false;
            CaptureClosedRotation();
            CacheLeafColliders();
            UpdateLeafColliderTriggers();
        }

        public bool CanInteractFrom(Vector3 observerPosition)
        {
            float dy = Mathf.Abs(observerPosition.y - InteractionPoint.y);
            return dy <= 1.85f;
        }

        public void Interact(HomeownerCharacterController homeowner)
        {
            if (_isBusy) return;

            Vector3 targetHandlePos = GetClosestHandleWorldPos(homeowner != null ? homeowner.EyeWorldPosition : InteractionPoint);

            if (homeowner != null)
            {
                _isBusy = true;
                homeowner.PlayPressSwitchAnimation(
                    targetHandlePos,
                    onPressImpact: () =>
                    {
                        _handleTurnTimer = HandleTurnDuration;
                        ToggleDoor();
                    },
                    onAnimationFinished: () =>
                    {
                        _isBusy = false;
                    });
            }
            else
            {
                _handleTurnTimer = HandleTurnDuration;
                ToggleDoor();
            }
        }

        public void SetDoorOpen(bool open)
        {
            if (_targetOpen != open)
            {
                _targetOpen = open;
                OnDoorStateChanged?.Invoke(_targetOpen);
            }
        }

        public void ToggleDoor() => SetDoorOpen(!_targetOpen);

        private Vector3 GetClosestHandleWorldPos(Vector3 observerPos)
        {
            if (frontHandlePivot != null && backHandlePivot != null)
            {
                float dF = Vector3.SqrMagnitude(observerPos - frontHandlePivot.position);
                float dB = Vector3.SqrMagnitude(observerPos - backHandlePivot.position);
                return dF <= dB ? frontHandlePivot.position : backHandlePivot.position;
            }
            return InteractionPoint;
        }

        private void ApplyHandleAngle(float angleDeg)
        {
            if (frontHandlePivot != null)
            {
                frontHandlePivot.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            }
            if (backHandlePivot != null)
            {
                backHandlePivot.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            }
        }

        private void CaptureClosedRotation()
        {
            if (!_rotCaptured && leafPivot != null)
            {
                _closedRot = leafPivot.localRotation;
                _rotCaptured = true;
            }
        }

        private void CacheLeafColliders()
        {
            _leafColliders = leafPivot != null
                ? leafPivot.GetComponentsInChildren<Collider>(true)
                : GetComponentsInChildren<Collider>(true);
        }

        private void UpdateLeafColliderTriggers()
        {
            if (_leafColliders == null || _leafColliders.Length == 0) CacheLeafColliders();
            if (_leafColliders == null) return;

            bool passThrough = _openProgress > 0.55f;
            for (int i = 0; i < _leafColliders.Length; i++)
            {
                if (_leafColliders[i] != null && _leafColliders[i].isTrigger != passThrough)
                {
                    _leafColliders[i].isTrigger = passThrough;
                }
            }
        }
    }
}
