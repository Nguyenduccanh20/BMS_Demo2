using System;
using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// Cửa 2 cánh mở đẩy RA NGOÀI (OUTWARD -Z), có tay cầm đồng thau ở cả 2 mặt (trong phòng & ngoài).
    /// Hỗ trợ 2 chế độ vận hành:
    /// 1. LocalSimulation (mặc định): Giả lập cục bộ, bấm [E] để gạt tay cầm và đóng/mở trực tiếp trong Unity.
    /// 2. DigitalTwin: Đồng bộ 2 chiều với phần cứng thật (MQTT/WebSocket/PLC/BMS) theo mô hình Device Shadow:
    ///    - Tách biệt Desired State (lệnh gửi đi) và Reported State (góc/trạng thái thật từ cảm biến).
    ///    - Xử lý đầy đủ: Chống lệch trạng thái (Command -> ACK -> Telemetry -> Timeout/Fault),
    ///      độ trễ mạng (Sequence chống gói cũ, khóa chống spam), mở tay vật lý ngoài đời,
    ///      mất điện/mất mạng (Heartbeat Watchdog + Resync Snapshot), và xung đột điều khiển (Ưu tiên vật lý tại chỗ).
    /// </summary>
    public class BalconyFrenchDoor : MonoBehaviour, IHomeownerInteractable
    {
        [Header("Door Metadata")]
        [SerializeField] private string doorLabel = "Cửa ban công";
        [SerializeField] private float openAngle = 92f;
        [SerializeField] private float openSpeed = 1.95f;
        [SerializeField] private float interactionRadius = 2.65f;

        [Header("Door Leaf Pivots (Xoay mở RA NGOÀI: Left +angle, Right -angle)")]
        [SerializeField] private Transform leftLeafPivot;
        [SerializeField] private Transform rightLeafPivot;

        [Header("Animated Lever Handles (Tay cầm gạt mặt trong & mặt ngoài)")]
        [SerializeField] private Transform innerHandlePivot;
        [SerializeField] private Transform outerHandlePivot;
        [SerializeField] private bool animateLeverTilt = true;

        [Header("Digital Twin Settings")]
        [SerializeField] private DoorOperationMode operationMode = DoorOperationMode.LocalSimulation;
        [SerializeField] private string deviceId = string.Empty;
        [SerializeField] private float commandAckTimeoutSeconds = 5.0f;
        [SerializeField] private float motorTravelTimeoutSeconds = 12.0f;
        [SerializeField] private bool enableHeartbeatWatchdog = true;
        [SerializeField] private float heartbeatTimeoutSeconds = 15.0f;
        [SerializeField] private float manualOverrideLockSeconds = 4.0f;
        [SerializeField] private float telemetryVisualSmoothTime = 0.14f;
        [SerializeField] private float telemetryVisualMaxSpeed = 2.6f;

        // Sự kiện tương thích ngược & các sự kiện mở rộng cho HUD / BMS Dashboard
        public event Action<bool> OnDoorStateChanged;
        public event Action<DoorDeviceState> OnDeviceStateChanged;
        public event Action<DoorTelemetrySnapshot> OnTelemetryApplied;
        public event Action<DoorCommandRequest> OnCommandDispatched;
        public event Action<DoorCommandRejectReason, string> OnCommandRejected;
        public event Action<string> OnFaultOccurred;
        public event Action<bool> OnConnectionStateChanged;

        // Trạng thái công khai (Single Source of Truth: Local dùng Desired, DigitalTwin dùng Reported từ cảm biến)
        public DoorOperationMode OperationMode => operationMode;
        public string DeviceId => string.IsNullOrWhiteSpace(deviceId) ? gameObject.name : deviceId;
        public DoorDeviceState CurrentState => _currentState;
        public bool IsOnline => operationMode == DoorOperationMode.LocalSimulation || _isOnline;
        public bool DesiredOpen => _desiredOpen;
        public float ReportedNormalizedOpen => _reportedNormalizedOpen;
        public float ReportedAngleDegrees => _reportedNormalizedOpen * openAngle;
        public float VisualOpenProgress => _visualOpenProgress;
        public DoorControlSource LastControlSource => _lastControlSource;
        public long LastTelemetrySequence => _lastTelemetrySequence;
        public long LastTelemetryUtcMs => _lastTelemetryUtcMs;
        public string LastErrorMessage => _lastErrorMessage;
        public bool HasPendingCommand => _hasPendingCommand;
        public bool IsManualOverrideLocked =>
            operationMode == DoorOperationMode.DigitalTwin &&
            (_hardwareManualOverrideActive || _manualOverrideLockTimer > 0f);

        public bool IsOpen => operationMode == DoorOperationMode.LocalSimulation
            ? _desiredOpen
            : _reportedNormalizedOpen > OpenThresholdNormalized;

        private const float HandleTurnDuration = 0.34f;
        private const float HandlePressAngle = 36f;
        private const float OpenThresholdNormalized = 0.15f;
        private const float FullyOpenThresholdNormalized = 0.94f;
        private const float FullyClosedThresholdNormalized = 0.06f;

        private Quaternion _leftClosedRot;
        private Quaternion _rightClosedRot;
        private bool _rotCaptured;
        private Collider[] _leafColliders;

        // Trạng thái hiển thị 3D & hoạt ảnh tay cầm
        private float _visualOpenProgress;
        private float _visualFollowVelocity;
        private bool _isHandAnimBusy;
        private float _handleTurnTimer;

        // Device Shadow: Desired vs Reported
        private bool _desiredOpen;
        private float _reportedNormalizedOpen;
        private bool _lastNotifiedIsOpen;
        private DoorDeviceState _currentState = DoorDeviceState.Closed;
        private DoorControlSource _lastControlSource = DoorControlSource.LocalSimulation;

        // Trạng thái kết nối, lệnh đang chờ & chống xung đột (Digital Twin)
        private IDoorDigitalTwinTransport _transport;
        private bool _isOnline = true;
        private float _lastHeartbeatUnscaledTime;
        private long _lastTelemetrySequence = -1;
        private long _lastTelemetryUtcMs;
        private long _outgoingCommandSequence;

        private bool _hasPendingCommand;
        private bool _pendingCommandAcked;
        private bool _pendingDesiredOpen;
        private string _pendingCommandId;
        private float _commandTimeoutTimer;

        private bool _hardwareManualOverrideActive;
        private float _manualOverrideLockTimer;
        private string _lastErrorMessage = string.Empty;

        public string InteractionPrompt
        {
            get
            {
                if (operationMode == DoorOperationMode.LocalSimulation)
                {
                    return _desiredOpen
                        ? $"[E] Nắm tay cầm Đóng {doorLabel}"
                        : $"[E] Nắm tay cầm Mở {doorLabel}";
                }

                if (!_isOnline || _currentState == DoorDeviceState.Offline)
                {
                    return $"[Ngoại tuyến] {doorLabel} mất kết nối phần cứng";
                }

                if (IsManualOverrideLocked || _currentState == DoorDeviceState.ManualOverride)
                {
                    return $"[Ưu tiên tại chỗ] {doorLabel} đang được thao tác vật lý";
                }

                if (_hasPendingCommand || _currentState == DoorDeviceState.PendingCommand)
                {
                    string actionLabel = _pendingDesiredOpen ? "Mở" : "Đóng";
                    return $"Đang gửi lệnh {actionLabel} {doorLabel}...";
                }

                if (_currentState == DoorDeviceState.Fault)
                {
                    string reason = string.IsNullOrEmpty(_lastErrorMessage) ? "Lỗi phần cứng" : _lastErrorMessage;
                    return $"[E] Thử lại {doorLabel} ({reason})";
                }

                if (_currentState == DoorDeviceState.Opening || _currentState == DoorDeviceState.Closing)
                {
                    string movingLabel = _currentState == DoorDeviceState.Opening ? "mở" : "đóng";
                    return $"{doorLabel} đang {movingLabel} ({Mathf.RoundToInt(ReportedAngleDegrees)}°)";
                }

                if (_currentState == DoorDeviceState.PartiallyOpen)
                {
                    return IsOpen
                        ? $"[E] Gửi lệnh Đóng {doorLabel} (Đang hé {Mathf.RoundToInt(ReportedAngleDegrees)}°)"
                        : $"[E] Gửi lệnh Mở {doorLabel} (Đang hé {Mathf.RoundToInt(ReportedAngleDegrees)}°)";
                }

                return IsOpen
                    ? $"[E] Gửi lệnh Đóng {doorLabel}"
                    : $"[E] Gửi lệnh Mở {doorLabel}";
            }
        }

        public Vector3 InteractionPoint
        {
            get
            {
                if (innerHandlePivot != null && outerHandlePivot != null)
                {
                    return (innerHandlePivot.position + outerHandlePivot.position) * 0.5f;
                }
                if (innerHandlePivot != null) return innerHandlePivot.position;
                return transform.position + Vector3.up * 1.05f;
            }
        }

        public float InteractionRadius => interactionRadius;

        private void Awake()
        {
            if (string.IsNullOrWhiteSpace(deviceId))
            {
                deviceId = gameObject.name;
            }

            _lastHeartbeatUnscaledTime = Time.unscaledTime;
            CaptureClosedRotations();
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
            float unscaledDt = Time.unscaledDeltaTime;

            UpdateLeverHandleAnimation(dt);

            if (operationMode == DoorOperationMode.DigitalTwin)
            {
                UpdateDigitalTwinWatchdogs(unscaledDt);
                UpdateDigitalTwinDoorVisual(dt);
            }
            else
            {
                UpdateLocalSimulationDoorVisual(dt);
            }
        }

        #region Setup & Configuration

        public void WireDoor(
            string label,
            Transform leftLeaf,
            Transform rightLeaf,
            Transform innerHandle,
            Transform outerHandle,
            float angle = 92f,
            bool tiltHandleLever = true,
            string hardwareDeviceId = null)
        {
            doorLabel = label;
            leftLeafPivot = leftLeaf;
            rightLeafPivot = rightLeaf;
            innerHandlePivot = innerHandle;
            outerHandlePivot = outerHandle;
            openAngle = angle;
            animateLeverTilt = tiltHandleLever;

            if (!string.IsNullOrWhiteSpace(hardwareDeviceId))
            {
                deviceId = hardwareDeviceId;
            }
            else if (string.IsNullOrWhiteSpace(deviceId))
            {
                deviceId = gameObject.name;
            }

            _rotCaptured = false;
            CaptureClosedRotations();
            CacheLeafColliders();
            UpdateLeafColliderTriggers();
        }

        /// <summary>
        /// Gắn cầu nối phần cứng (MQTT/WebSocket/Modbus...) và kích hoạt chế độ Digital Twin.
        /// Ngay sau khi gắn, cửa sẽ chủ động yêu cầu Snapshot trạng thái thật từ phần cứng.
        /// </summary>
        public void ConfigureDigitalTwin(
            string hardwareDeviceId,
            IDoorDigitalTwinTransport transport,
            bool switchToDigitalTwinMode = true)
        {
            if (!string.IsNullOrWhiteSpace(hardwareDeviceId))
            {
                deviceId = hardwareDeviceId;
            }

            _transport = transport;

            if (switchToDigitalTwinMode)
            {
                SetOperationMode(DoorOperationMode.DigitalTwin);
            }
            else if (operationMode == DoorOperationMode.DigitalTwin && _transport != null)
            {
                _transport.RequestStateSnapshot(DeviceId);
            }
        }

        public void SetOperationMode(DoorOperationMode mode)
        {
            if (operationMode == mode) return;

            operationMode = mode;
            ClearPendingCommandState();
            _hardwareManualOverrideActive = false;
            _manualOverrideLockTimer = 0f;
            _lastErrorMessage = string.Empty;
            _visualFollowVelocity = 0f;

            if (mode == DoorOperationMode.LocalSimulation)
            {
                _isOnline = true;
                _desiredOpen = _visualOpenProgress > OpenThresholdNormalized;
                _reportedNormalizedOpen = _visualOpenProgress;
                _lastControlSource = DoorControlSource.LocalSimulation;
                SetDeviceState(_desiredOpen ? DoorDeviceState.Open : DoorDeviceState.Closed);
                NotifyOpenStateIfChanged();
            }
            else
            {
                _lastHeartbeatUnscaledTime = Time.unscaledTime;
                _isOnline = _transport != null;
                SetDeviceState(_isOnline ? DeriveSteadyStateFromReported() : DoorDeviceState.Offline);
                NotifyOpenStateIfChanged();

                if (_transport != null)
                {
                    _transport.RequestStateSnapshot(DeviceId);
                }
            }
        }

        #endregion

        #region IHomeownerInteractable & Control API

        /// <summary>
        /// Cho phép tương tác từ cả bên trong phòng lẫn bên ngoài ban công (miễn cùng tầng với cửa).
        /// Ở chế độ Digital Twin, vẫn trả về true khi cùng tầng để HUD hiển thị rõ trạng thái Ngoại tuyến / Ưu tiên tại chỗ / Lỗi.
        /// </summary>
        public bool CanInteractFrom(Vector3 observerPosition)
        {
            float dy = Mathf.Abs(observerPosition.y - InteractionPoint.y);
            return dy <= 1.85f;
        }

        public void Interact(HomeownerCharacterController homeowner)
        {
            if (_isHandAnimBusy) return;

            if (operationMode == DoorOperationMode.DigitalTwin)
            {
                if (!CanAcceptRemoteCommand(out DoorCommandRejectReason rejectReason, out string rejectMsg))
                {
                    OnCommandRejected?.Invoke(rejectReason, rejectMsg);
                    return;
                }
            }

            Vector3 targetHandlePos = GetClosestHandleWorldPos(homeowner != null ? homeowner.EyeWorldPosition : InteractionPoint);

            if (homeowner != null)
            {
                _isHandAnimBusy = true;
                homeowner.PlayPressSwitchAnimation(
                    targetHandlePos,
                    onPressImpact: () =>
                    {
                        _handleTurnTimer = HandleTurnDuration;
                        if (operationMode == DoorOperationMode.LocalSimulation)
                        {
                            ToggleDoor();
                        }
                        else
                        {
                            RequestDoorOpen(!IsOpen, DoorControlSource.DigitalTwinApp);
                        }
                    },
                    onAnimationFinished: () =>
                    {
                        _isHandAnimBusy = false;
                    });
            }
            else
            {
                _handleTurnTimer = HandleTurnDuration;
                if (operationMode == DoorOperationMode.LocalSimulation)
                {
                    ToggleDoor();
                }
                else
                {
                    RequestDoorOpen(!IsOpen, DoorControlSource.DigitalTwinApp);
                }
            }
        }

        /// <summary>
        /// API tương thích ngược: ở LocalSimulation sẽ đóng/mở ngay; ở DigitalTwin sẽ gửi lệnh xuống phần cứng.
        /// </summary>
        public void SetDoorOpen(bool open)
        {
            if (operationMode == DoorOperationMode.LocalSimulation)
            {
                if (_desiredOpen != open)
                {
                    _desiredOpen = open;
                    _lastControlSource = DoorControlSource.LocalSimulation;
                    SetDeviceState(open ? DoorDeviceState.Opening : DoorDeviceState.Closing);
                    NotifyOpenStateIfChanged();
                }
                return;
            }

            RequestDoorOpen(open, DoorControlSource.DigitalTwinApp);
        }

        public void ToggleDoor()
        {
            SetDoorOpen(!IsOpen);
        }

        /// <summary>
        /// Gửi lệnh mở/đóng cửa xuống phần cứng trong chế độ Digital Twin (không tự xoay cửa 3D trước khi cảm biến xác nhận).
        /// </summary>
        public bool RequestDoorOpen(bool open, DoorControlSource source = DoorControlSource.DigitalTwinApp)
        {
            if (operationMode == DoorOperationMode.LocalSimulation)
            {
                SetDoorOpen(open);
                return true;
            }

            if (!CanAcceptRemoteCommand(out DoorCommandRejectReason rejectReason, out string rejectMsg))
            {
                OnCommandRejected?.Invoke(rejectReason, rejectMsg);
                return false;
            }

            // Nếu cửa đang ở trạng thái Fault và người dùng chủ động thử lại, xóa lỗi cũ trước khi gửi lệnh mới
            if (_currentState == DoorDeviceState.Fault)
            {
                _lastErrorMessage = string.Empty;
            }

            _desiredOpen = open;
            _outgoingCommandSequence++;

            string commandId = $"{DeviceId}-{_outgoingCommandSequence}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
            DoorCommandRequest request = new DoorCommandRequest
            {
                DeviceId = DeviceId,
                CommandId = commandId,
                DesiredOpen = open,
                TargetAngleDegrees = open ? openAngle : 0f,
                Source = source,
                SequenceNumber = _outgoingCommandSequence,
                TimestampUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };

            _hasPendingCommand = true;
            _pendingCommandAcked = false;
            _pendingDesiredOpen = open;
            _pendingCommandId = commandId;
            _commandTimeoutTimer = Mathf.Max(0.5f, commandAckTimeoutSeconds);

            SetDeviceState(DoorDeviceState.PendingCommand);
            OnCommandDispatched?.Invoke(request);
            _transport.SendDoorCommand(request);
            return true;
        }

        public void ClearFault()
        {
            if (_currentState != DoorDeviceState.Fault) return;

            _lastErrorMessage = string.Empty;
            SetDeviceState(_isOnline ? DeriveSteadyStateFromReported() : DoorDeviceState.Offline);
        }

        #endregion

        #region Digital Twin Hardware Feedback API (ACK, Telemetry, Heartbeat, Connection)

        /// <summary>
        /// Nhận phản hồi ACK/NACK từ bộ điều khiển cửa (Gateway/PLC/ESP32) sau khi gửi lệnh.
        /// </summary>
        public void ReceiveCommandAck(DoorCommandAck ack)
        {
            if (operationMode != DoorOperationMode.DigitalTwin) return;
            if (!IsMatchingDevice(ack.DeviceId)) return;

            NotifyHeartbeat(ack.TimestampUtcMs);

            // Bỏ qua ACK cũ hoặc không khớp với lệnh hiện tại đang chờ
            if (!_hasPendingCommand || !string.Equals(ack.CommandId, _pendingCommandId, StringComparison.Ordinal))
            {
                return;
            }

            if (ack.Accepted)
            {
                _pendingCommandAcked = true;
                _commandTimeoutTimer = Mathf.Max(1f, motorTravelTimeoutSeconds);
                SetDeviceState(_pendingDesiredOpen ? DoorDeviceState.Opening : DoorDeviceState.Closing);
            }
            else
            {
                ClearPendingCommandState();
                DoorCommandRejectReason reason = ack.RejectReason != DoorCommandRejectReason.None
                    ? ack.RejectReason
                    : DoorCommandRejectReason.RejectedByController;
                string message = string.IsNullOrEmpty(ack.Message)
                    ? "Bộ điều khiển phần cứng từ chối lệnh."
                    : ack.Message;

                if (reason == DoorCommandRejectReason.ManualOverrideLocked)
                {
                    _manualOverrideLockTimer = Mathf.Max(_manualOverrideLockTimer, manualOverrideLockSeconds);
                    SetDeviceState(DoorDeviceState.ManualOverride);
                }
                else if (reason == DoorCommandRejectReason.HardwareFault || reason == DoorCommandRejectReason.ObstacleDetected)
                {
                    TriggerFault(message);
                }
                else
                {
                    SetDeviceState(DeriveSteadyStateFromReported());
                }

                OnCommandRejected?.Invoke(reason, message);
            }
        }

        /// <summary>
        /// Cập nhật trạng thái thực tế từ cảm biến phần cứng (Nguồn chân lý duy nhất cho chế độ Digital Twin).
        /// Xử lý đồng bộ mở tay ngoài đời, chống gói đến trễ, lỗi phần cứng, xung đột điều khiển và Resync sau mất điện/mạng.
        /// </summary>
        public void ApplyHardwareTelemetry(DoorTelemetrySnapshot snapshot)
        {
            if (operationMode != DoorOperationMode.DigitalTwin) return;
            if (!IsMatchingDevice(snapshot.DeviceId)) return;

            // 1. Chống gói tin đến trễ (out-of-order) trừ khi đây là bản tin Resync sau khi kết nối lại
            if (!snapshot.IsResyncSnapshot && snapshot.SequenceNumber <= _lastTelemetrySequence)
            {
                return;
            }

            _lastTelemetrySequence = snapshot.SequenceNumber;
            _lastTelemetryUtcMs = snapshot.TimestampUtcMs > 0
                ? snapshot.TimestampUtcMs
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            // 2. Xử lý mất kết nối / mất điện được báo trực tiếp từ Broker (ví dụ MQTT LWT)
            if (!snapshot.IsOnline)
            {
                SetConnectionState(false, "Thiết bị báo ngoại tuyến.");
                OnTelemetryApplied?.Invoke(snapshot);
                return;
            }

            bool wasOffline = !_isOnline;
            _isOnline = true;
            _lastHeartbeatUnscaledTime = Time.unscaledTime;
            if (wasOffline)
            {
                OnConnectionStateChanged?.Invoke(true);
            }

            // 3. Quy đổi giá trị cảm biến thật (encoder góc liên tục hoặc cảm biến từ 2 trạng thái) về [0..1]
            float previousReported = _reportedNormalizedOpen;
            float nextReported = snapshot.HasAngleSensor
                ? Mathf.Clamp01(openAngle > 0.01f ? snapshot.ReportedAngleDegrees / openAngle : 0f)
                : (snapshot.IsPhysicallyOpen ? 1f : 0f);

            _reportedNormalizedOpen = nextReported;
            _lastControlSource = snapshot.Source;

            // Nếu cửa vừa được đẩy mở bằng tay ngoài đời từ trạng thái đóng, gạt nhẹ tay cầm để đồng bộ trực quan
            if (snapshot.Source == DoorControlSource.PhysicalManual &&
                previousReported <= FullyClosedThresholdNormalized &&
                nextReported > FullyClosedThresholdNormalized)
            {
                _handleTurnTimer = HandleTurnDuration;
            }

            // 4. Xử lý lỗi phần cứng (kẹt cánh, quá dòng motor, cảm biến hỏng)
            if (snapshot.HasFault || snapshot.HardwareState == DoorDeviceState.Fault)
            {
                if (_hasPendingCommand)
                {
                    ClearPendingCommandState();
                    OnCommandRejected?.Invoke(
                        DoorCommandRejectReason.HardwareFault,
                        string.IsNullOrEmpty(snapshot.FaultMessage) ? "Lỗi phần cứng khi đang vận hành." : snapshot.FaultMessage);
                }

                TriggerFault(string.IsNullOrEmpty(snapshot.FaultMessage) ? "Lỗi phần cứng từ cảm biến." : snapshot.FaultMessage);
                NotifyOpenStateIfChanged();
                OnTelemetryApplied?.Invoke(snapshot);
                return;
            }

            // 5. Xử lý xung đột điều khiển: Ưu tiên tuyệt đối thao tác vật lý tại chỗ (Local > Remote)
            bool isPhysicalIntervention = snapshot.ManualOverrideActive || snapshot.Source == DoorControlSource.PhysicalManual;
            _hardwareManualOverrideActive = snapshot.ManualOverrideActive;

            if (isPhysicalIntervention)
            {
                _manualOverrideLockTimer = Mathf.Max(_manualOverrideLockTimer, manualOverrideLockSeconds);

                if (_hasPendingCommand)
                {
                    ClearPendingCommandState();
                    OnCommandRejected?.Invoke(
                        DoorCommandRejectReason.PreemptedByPhysicalManual,
                        "Lệnh từ xa đã bị hủy vì có người đang thao tác cửa trực tiếp tại nhà.");
                }

                _desiredOpen = _reportedNormalizedOpen > OpenThresholdNormalized;
                _lastErrorMessage = string.Empty;
                SetDeviceState(DoorDeviceState.ManualOverride);
                NotifyOpenStateIfChanged();
                OnTelemetryApplied?.Invoke(snapshot);
                return;
            }

            // 6. Nếu bộ điều khiển phần cứng đã cho phép chạy motor từ nguồn khác, giải phóng khóa manual phía client để đồng bộ
            if (snapshot.HardwareState == DoorDeviceState.Opening || snapshot.HardwareState == DoorDeviceState.Closing)
            {
                _manualOverrideLockTimer = 0f;
            }

            // 7. Kiểm tra hoàn tất lệnh từ xa đang chờ (nếu có)
            if (_hasPendingCommand)
            {
                bool reachedTarget = _pendingDesiredOpen
                    ? (_reportedNormalizedOpen >= FullyOpenThresholdNormalized || snapshot.HardwareState == DoorDeviceState.Open)
                    : (_reportedNormalizedOpen <= FullyClosedThresholdNormalized || snapshot.HardwareState == DoorDeviceState.Closed);

                if (reachedTarget)
                {
                    ClearPendingCommandState();
                }
                else if (snapshot.HardwareState == DoorDeviceState.Opening || snapshot.HardwareState == DoorDeviceState.Closing)
                {
                    // Telemetry đã xác nhận motor đang chạy (ngay cả khi Telemetry tới trước ACK)
                    _pendingCommandAcked = true;
                }
            }

            // 8. Đồng bộ trạng thái ổn định cuối cùng từ phần cứng
            _lastErrorMessage = string.Empty;
            if (snapshot.IsResyncSnapshot)
            {
                ClearPendingCommandState();
                _desiredOpen = _reportedNormalizedOpen > OpenThresholdNormalized;
            }

            DoorDeviceState resolvedState = ResolveStateFromHardwareSnapshot(snapshot);
            SetDeviceState(resolvedState);
            NotifyOpenStateIfChanged();
            OnTelemetryApplied?.Invoke(snapshot);
        }

        /// <summary>
        /// Ghi nhận tín hiệu sống (Heartbeat/Ping) từ thiết bị để giữ kết nối Online.
        /// </summary>
        public void NotifyHeartbeat(long timestampUtcMs = 0)
        {
            if (operationMode != DoorOperationMode.DigitalTwin) return;

            _lastHeartbeatUnscaledTime = Time.unscaledTime;
            if (timestampUtcMs > 0)
            {
                _lastTelemetryUtcMs = timestampUtcMs;
            }

            if (!_isOnline)
            {
                SetConnectionState(true);
            }
        }

        /// <summary>
        /// Cập nhật trạng thái kết nối mạng/nguồn (ví dụ gọi từ MQTT LWT hoặc sự kiện Reconnect).
        /// Khi có mạng/điện trở lại sẽ tự động yêu cầu Snapshot trạng thái thật mới nhất.
        /// </summary>
        public void SetConnectionState(bool online, string reason = null)
        {
            if (operationMode != DoorOperationMode.DigitalTwin) return;

            if (!online)
            {
                bool changed = _isOnline;
                _isOnline = false;
                _hardwareManualOverrideActive = false;
                _manualOverrideLockTimer = 0f;

                if (_hasPendingCommand)
                {
                    ClearPendingCommandState();
                    OnCommandRejected?.Invoke(
                        DoorCommandRejectReason.DeviceOffline,
                        string.IsNullOrEmpty(reason) ? "Mất kết nối trong lúc đang gửi lệnh." : reason);
                }

                if (!string.IsNullOrEmpty(reason))
                {
                    _lastErrorMessage = reason;
                }

                SetDeviceState(DoorDeviceState.Offline);
                if (changed)
                {
                    OnConnectionStateChanged?.Invoke(false);
                }
            }
            else
            {
                bool changed = !_isOnline;
                _isOnline = true;
                _lastHeartbeatUnscaledTime = Time.unscaledTime;

                if (_currentState == DoorDeviceState.Offline)
                {
                    SetDeviceState(DeriveSteadyStateFromReported());
                }

                if (changed)
                {
                    OnConnectionStateChanged?.Invoke(true);
                    _transport?.RequestStateSnapshot(DeviceId);
                }
            }
        }

        #endregion

        #region Internal Watchdogs & Visual Animation

        private void UpdateDigitalTwinWatchdogs(float unscaledDt)
        {
            // 1. Giảm dần thời gian khóa ưu tiên thao tác vật lý khi phần cứng báo người dùng đã thả tay
            if (!_hardwareManualOverrideActive && _manualOverrideLockTimer > 0f)
            {
                _manualOverrideLockTimer = Mathf.Max(0f, _manualOverrideLockTimer - unscaledDt);
                if (_manualOverrideLockTimer <= 0f && _currentState == DoorDeviceState.ManualOverride)
                {
                    SetDeviceState(_isOnline ? DeriveSteadyStateFromReported() : DoorDeviceState.Offline);
                }
            }

            // 2. Theo dõi Timeout của lệnh gửi đi (ACK Timeout hoặc Motor Travel Timeout)
            if (_hasPendingCommand)
            {
                _commandTimeoutTimer -= unscaledDt;
                if (_commandTimeoutTimer <= 0f)
                {
                    bool timedOutWaitingAck = !_pendingCommandAcked;
                    ClearPendingCommandState();

                    DoorCommandRejectReason reason = timedOutWaitingAck
                        ? DoorCommandRejectReason.CommandTimeout
                        : DoorCommandRejectReason.MotorTravelTimeout;

                    string errorText = timedOutWaitingAck
                        ? "Quá thời gian chờ xác nhận (ACK) từ phần cứng."
                        : "Động cơ cửa không đạt vị trí đích đúng hạn (nghi kẹt cửa).";

                    OnCommandRejected?.Invoke(reason, errorText);
                    TriggerFault(errorText);
                }
            }

            // 3. Heartbeat Watchdog phát hiện mất điện / rớt mạng ngầm
            if (enableHeartbeatWatchdog && _isOnline && heartbeatTimeoutSeconds > 0f)
            {
                if (Time.unscaledTime - _lastHeartbeatUnscaledTime > heartbeatTimeoutSeconds)
                {
                    SetConnectionState(false, "Mất tín hiệu Heartbeat từ phần cứng.");
                }
            }
        }

        private void UpdateLocalSimulationDoorVisual(float dt)
        {
            if (!_rotCaptured || leftLeafPivot == null || rightLeafPivot == null) return;

            float target = _desiredOpen ? 1f : 0f;
            if (!Mathf.Approximately(_visualOpenProgress, target))
            {
                _visualOpenProgress = Mathf.MoveTowards(_visualOpenProgress, target, openSpeed * dt);
                float eased = Mathf.SmoothStep(0f, 1f, _visualOpenProgress);
                ApplyDoorLeafAngle(openAngle * eased);
                UpdateLeafColliderTriggers();

                if (Mathf.Approximately(_visualOpenProgress, target))
                {
                    _reportedNormalizedOpen = target;
                    SetDeviceState(_desiredOpen ? DoorDeviceState.Open : DoorDeviceState.Closed);
                }
            }
        }

        private void UpdateDigitalTwinDoorVisual(float dt)
        {
            if (!_rotCaptured || leftLeafPivot == null || rightLeafPivot == null) return;

            // Nội suy mượt trực tiếp tới _reportedNormalizedOpen (không dùng SmoothStep để bảo toàn chính xác góc trung gian từ encoder)
            if (!Mathf.Approximately(_visualOpenProgress, _reportedNormalizedOpen))
            {
                _visualOpenProgress = Mathf.SmoothDamp(
                    _visualOpenProgress,
                    _reportedNormalizedOpen,
                    ref _visualFollowVelocity,
                    Mathf.Max(0.01f, telemetryVisualSmoothTime),
                    Mathf.Max(0.2f, telemetryVisualMaxSpeed),
                    dt);

                if (Mathf.Abs(_visualOpenProgress - _reportedNormalizedOpen) < 0.0005f)
                {
                    _visualOpenProgress = _reportedNormalizedOpen;
                    _visualFollowVelocity = 0f;
                }

                ApplyDoorLeafAngle(openAngle * _visualOpenProgress);
                UpdateLeafColliderTriggers();
            }
        }

        private void UpdateLeverHandleAnimation(float dt)
        {
            if (_handleTurnTimer > 0f)
            {
                _handleTurnTimer = Mathf.Max(0f, _handleTurnTimer - dt);
                float u = 1f - (_handleTurnTimer / HandleTurnDuration);
                float leverAngle = Mathf.Sin(u * Mathf.PI) * HandlePressAngle;
                ApplyHandleAngle(leverAngle);
            }
        }

        private void ApplyDoorLeafAngle(float angle)
        {
            // Cánh trái (+X) xoay +angle quanh Y -> đẩy ra ngoài (-Z); cánh phải (-X) xoay -angle -> đẩy ra ngoài (-Z)
            leftLeafPivot.localRotation = _leftClosedRot * Quaternion.Euler(0f, angle, 0f);
            rightLeafPivot.localRotation = _rightClosedRot * Quaternion.Euler(0f, -angle, 0f);
        }

        #endregion

        #region Internal Helpers

        private bool CanAcceptRemoteCommand(out DoorCommandRejectReason reason, out string message)
        {
            if (!_isOnline || _currentState == DoorDeviceState.Offline)
            {
                reason = DoorCommandRejectReason.DeviceOffline;
                message = "Thiết bị đang ngoại tuyến (mất điện hoặc mất mạng).";
                return false;
            }

            if (_transport == null)
            {
                reason = DoorCommandRejectReason.NoTransportBound;
                message = "Chưa gắn lớp truyền thông IDoorDigitalTwinTransport cho cửa.";
                return false;
            }

            if (IsManualOverrideLocked || _currentState == DoorDeviceState.ManualOverride)
            {
                reason = DoorCommandRejectReason.ManualOverrideLocked;
                message = "Cửa đang được thao tác vật lý tại nhà (ưu tiên tại chỗ).";
                return false;
            }

            if (_hasPendingCommand || _currentState == DoorDeviceState.PendingCommand)
            {
                reason = DoorCommandRejectReason.CommandInFlight;
                message = "Đang có lệnh điều khiển trước đó chờ phản hồi từ phần cứng.";
                return false;
            }

            reason = DoorCommandRejectReason.None;
            message = string.Empty;
            return true;
        }

        private DoorDeviceState ResolveStateFromHardwareSnapshot(DoorTelemetrySnapshot snapshot)
        {
            if (snapshot.HardwareState == DoorDeviceState.Opening ||
                snapshot.HardwareState == DoorDeviceState.Closing)
            {
                return snapshot.HardwareState;
            }

            if (_hasPendingCommand)
            {
                return _pendingCommandAcked
                    ? (_pendingDesiredOpen ? DoorDeviceState.Opening : DoorDeviceState.Closing)
                    : DoorDeviceState.PendingCommand;
            }

            return DeriveSteadyStateFromReported();
        }

        private DoorDeviceState DeriveSteadyStateFromReported()
        {
            if (_reportedNormalizedOpen <= FullyClosedThresholdNormalized) return DoorDeviceState.Closed;
            if (_reportedNormalizedOpen >= FullyOpenThresholdNormalized) return DoorDeviceState.Open;
            return DoorDeviceState.PartiallyOpen;
        }

        private void TriggerFault(string message)
        {
            _lastErrorMessage = message;
            SetDeviceState(DoorDeviceState.Fault);
            OnFaultOccurred?.Invoke(message);
        }

        private void ClearPendingCommandState()
        {
            _hasPendingCommand = false;
            _pendingCommandAcked = false;
            _pendingCommandId = null;
            _commandTimeoutTimer = 0f;
        }

        private void SetDeviceState(DoorDeviceState newState)
        {
            if (_currentState == newState) return;
            _currentState = newState;
            OnDeviceStateChanged?.Invoke(_currentState);
        }

        private void NotifyOpenStateIfChanged()
        {
            bool currentOpen = IsOpen;
            if (_lastNotifiedIsOpen != currentOpen)
            {
                _lastNotifiedIsOpen = currentOpen;
                OnDoorStateChanged?.Invoke(currentOpen);
            }
        }

        private bool IsMatchingDevice(string incomingDeviceId)
        {
            return string.IsNullOrWhiteSpace(incomingDeviceId) ||
                   string.Equals(incomingDeviceId, DeviceId, StringComparison.OrdinalIgnoreCase);
        }

        private Vector3 GetClosestHandleWorldPos(Vector3 observerPos)
        {
            if (innerHandlePivot != null && outerHandlePivot != null)
            {
                float dIn = Vector3.SqrMagnitude(observerPos - innerHandlePivot.position);
                float dOut = Vector3.SqrMagnitude(observerPos - outerHandlePivot.position);
                return dIn <= dOut ? innerHandlePivot.position : outerHandlePivot.position;
            }
            return InteractionPoint;
        }

        private void ApplyHandleAngle(float angleDeg)
        {
            if (!animateLeverTilt) return;
            if (innerHandlePivot != null)
            {
                innerHandlePivot.localRotation = Quaternion.Euler(0f, 0f, -angleDeg);
            }
            if (outerHandlePivot != null)
            {
                outerHandlePivot.localRotation = Quaternion.Euler(0f, 0f, -angleDeg);
            }
        }

        private void CaptureClosedRotations()
        {
            if (!_rotCaptured && leftLeafPivot != null && rightLeafPivot != null)
            {
                _leftClosedRot = leftLeafPivot.localRotation;
                _rightClosedRot = rightLeafPivot.localRotation;
                _rotCaptured = true;
            }
        }

        private void CacheLeafColliders()
        {
            _leafColliders = GetComponentsInChildren<Collider>(true);
        }

        /// <summary>
        /// Khi cửa đã mở ra ngoài (> 55%), chuyển Collider cánh cửa sang Trigger để nhân vật bước qua khe vòm mượt mà
        /// không bao giờ vướng mép cánh, nhưng vẫn giữ Raycast chọn được cửa để đóng lại bằng phím [E].
        /// </summary>
        private void UpdateLeafColliderTriggers()
        {
            if (_leafColliders == null || _leafColliders.Length == 0) CacheLeafColliders();
            if (_leafColliders == null) return;

            bool passThrough = _visualOpenProgress > 0.55f;
            for (int i = 0; i < _leafColliders.Length; i++)
            {
                if (_leafColliders[i] != null && _leafColliders[i].isTrigger != passThrough)
                {
                    _leafColliders[i].isTrigger = passThrough;
                }
            }
        }

        #endregion
    }
}
