using System;
using ColdStorage.Framework;
using Scada.Core.Message;

namespace ColdStorage.Sensors
{
    public enum DoorState { Closed = 0, Open = 1 }
    public enum DoorMonitoringStatus { Normal, Warning, Critical, Offline }

    /// <summary>Door monitoring evaluated on readings and Update calls.</summary>
    public class DoorSensor : global::Sensor, ISensor
    {
        private readonly TimeProvider _clock;
        private readonly IMessageBus? _messageBus;
        private long? _openedAt;
        private bool _alarmRaised;

        public DoorSensor(string id, string name, TimeProvider? clock = null, IMessageBus? messageBus = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            Id = id;
            Name = name;
            _clock = clock ?? TimeProvider.System;
            _messageBus = messageBus;
        }

        public string Id { get; }
        public string Name { get; }
        public DoorState State { get; private set; } = DoorState.Closed;
        /// <summary>0 = Closed, 1 = Open. While offline this is the last known state.</summary>
        public double CurrentValue => (double)State;
        public bool IsConnected { get; private set; } = true;
        public DoorMonitoringStatus MonitoringStatus { get; private set; }
        public string MonitoringColor => MonitoringStatus switch
        {
            DoorMonitoringStatus.Warning => "Yellow",
            DoorMonitoringStatus.Critical => "Red",
            DoorMonitoringStatus.Offline => "Gray",
            _ => "Green"
        };
        /// <summary>Elapsed time since last observed opening, including any offline interval.</summary>
        public TimeSpan OpenDuration => _openedAt is long start
            ? _clock.GetElapsedTime(start) : TimeSpan.Zero;

        public event EventHandler? ReadingChanged;
        public event EventHandler? MonitoringStatusChanged;
        public event EventHandler? AlarmTriggered;

        public void SetReading(DoorState state)
        {
            if (!Enum.IsDefined(state)) throw new ArgumentOutOfRangeException(nameof(state));
            if (!IsConnected) throw new InvalidOperationException("Reconnect the sensor before supplying a reading.");
            bool changed = State != state;
            if (changed)
            {
                State = state;
                _openedAt = state == DoorState.Open ? _clock.GetTimestamp() : null;
                _alarmRaised = false;
            }
            Update();
            if (changed) ReadingChanged?.Invoke(this, EventArgs.Empty);
        }

        public void SetConnected(bool connected)
        {
            if (IsConnected == connected) return;
            IsConnected = connected;
            Update();
            _messageBus?.Publish(connected ? "DoorSensorRecovered" : "DoorSensorOffline", this);
        }

        public void Update()
        {
            TimeSpan duration = OpenDuration;
            DoorMonitoringStatus status = !IsConnected ? DoorMonitoringStatus.Offline
                : duration >= TimeSpan.FromMinutes(5) ? DoorMonitoringStatus.Critical
                : duration >= TimeSpan.FromMinutes(1) ? DoorMonitoringStatus.Warning
                : DoorMonitoringStatus.Normal;
            bool alarm = status == DoorMonitoringStatus.Critical && !_alarmRaised;
            if (alarm) _alarmRaised = true;
            if (MonitoringStatus != status)
            {
                MonitoringStatus = status;
                MonitoringStatusChanged?.Invoke(this, EventArgs.Empty);
                _messageBus?.Publish("DoorMonitoringStatusChanged", this);
            }
            if (alarm)
            {
                // Request control through the existing bus; no door-specific actuator exists.
                _messageBus?.Publish("DoorAlarmTriggered", this);
                _messageBus?.Publish("DoorCloseRequested", this);
                AlarmTriggered?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
