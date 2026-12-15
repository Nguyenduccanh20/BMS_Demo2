using System;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// Chế độ vận hành của cửa:
    /// - LocalSimulation: Giả lập cục bộ trong Unity (mặc định cho demo offline, bấm [E] mở ngay).
    /// - DigitalTwin: Đồng bộ 2 chiều với phần cứng thật (MQTT/WebSocket/PLC/BMS), cảm biến thật là nguồn chân lý duy nhất.
    /// </summary>
    public enum DoorOperationMode
    {
        LocalSimulation = 0,
        DigitalTwin = 1
    }

    /// <summary>
    /// Máy trạng thái đầy đủ của cửa trong hệ thống Digital Twin / BMS.
    /// </summary>
    public enum DoorDeviceState
    {
        Closed = 0,
        Opening = 1,
        Open = 2,
        Closing = 3,
        PartiallyOpen = 4,
        PendingCommand = 5,
        ManualOverride = 6,
        Fault = 7,
        Offline = 8
    }

    /// <summary>
    /// Nguồn gốc phát sinh thao tác đóng/mở cửa (dùng để phân xử xung đột và ghi nhật ký).
    /// </summary>
    public enum DoorControlSource
    {
        Unknown = 0,
        LocalSimulation = 1,
        DigitalTwinApp = 2,
        RemoteApp = 3,
        PhysicalManual = 4,
        AutomationRule = 5,
        SafetyFailSafe = 6
    }

    /// <summary>
    /// Lý do từ chối hoặc hủy lệnh điều khiển trong chế độ Digital Twin.
    /// </summary>
    public enum DoorCommandRejectReason
    {
        None = 0,
        DeviceOffline = 1,
        NoTransportBound = 2,
        CommandInFlight = 3,
        ManualOverrideLocked = 4,
        PreemptedByPhysicalManual = 5,
        CommandTimeout = 6,
        MotorTravelTimeout = 7,
        HardwareFault = 8,
        ObstacleDetected = 9,
        RejectedByController = 10
    }

    /// <summary>
    /// Gói lệnh điều khiển gửi từ Digital Twin (Unity) xuống bộ điều khiển phần cứng (Gateway/PLC/ESP32).
    /// </summary>
    [Serializable]
    public struct DoorCommandRequest
    {
        public string DeviceId;
        public string CommandId;
        public bool DesiredOpen;
        public float TargetAngleDegrees;
        public DoorControlSource Source;
        public long SequenceNumber;
        public long TimestampUtcMs;
    }

    /// <summary>
    /// Phản hồi xác nhận (ACK/NACK) từ bộ điều khiển phần cứng đối với một lệnh cụ thể.
    /// </summary>
    [Serializable]
    public struct DoorCommandAck
    {
        public string DeviceId;
        public string CommandId;
        public bool Accepted;
        public DoorCommandRejectReason RejectReason;
        public string Message;
        public long TimestampUtcMs;
    }

    /// <summary>
    /// Bản tin trạng thái thực tế (Telemetry) gửi từ cảm biến phần cứng lên Unity Digital Twin.
    /// Hỗ trợ cả encoder đo góc liên tục lẫn cảm biến hành trình 2 trạng thái (Đóng/Mở).
    /// </summary>
    [Serializable]
    public struct DoorTelemetrySnapshot
    {
        public string DeviceId;
        public long SequenceNumber;

        /// <summary>True nếu phần cứng có encoder đo góc mở liên tục (0°..openAngle); False nếu chỉ có cảm biến từ Đóng/Mở.</summary>
        public bool HasAngleSensor;
        public float ReportedAngleDegrees;
        public bool IsPhysicallyOpen;

        public DoorDeviceState HardwareState;
        public DoorControlSource Source;

        public bool IsOnline;
        public bool ManualOverrideActive;
        public bool HasFault;
        public string FaultMessage;

        /// <summary>True khi đây là bản tin đồng bộ toàn bộ trạng thái sau khi khôi phục điện/mạng (bỏ qua kiểm tra sequence cũ).</summary>
        public bool IsResyncSnapshot;
        public long TimestampUtcMs;
    }

    /// <summary>
    /// Giao diện cầu nối truyền thông giữa cửa 3D trong Unity và hạ tầng IoT/BMS thật (MQTT, WebSocket, SignalR, Modbus...).
    /// </summary>
    public interface IDoorDigitalTwinTransport
    {
        void SendDoorCommand(DoorCommandRequest request);
        void RequestStateSnapshot(string deviceId);
    }
}
