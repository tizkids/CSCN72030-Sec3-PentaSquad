using System;
using ColdStorage.Framework;
using Scada.Core.Message;

namespace ColdStorage.Sensors
{
    /// <summary>The physical door state reported by a connected sensor.</summary>
    public enum DoorState { Closed = 0, Open = 1 }
    /// <summary>Severity based on connection state and how long the door has remained open.</summary>
    public enum DoorMonitoringStatus { Normal, Warning, Critical, Offline }

    /// <summary>Tracks door state and raises an alarm when the door remains open for five minutes.</summary>
    /// <remarks>
    /// A door open for at least one minute produces a warning. Call Update periodically
    /// to evaluate elapsed time even when no new reading arrives; this class has no background timer.
    /// </remarks>
    public class DoorSensor : global::Sensor, ISensor
    {
        private readonly TimeProvider _clock;
        private readonly IMessageBus? _messageBus;
        // Use a monotonic timestamp so elapsed time does not depend on wall-clock adjustments.
        private long? _openedAt;
        private bool _alarmRaised;

        /// <summary>Creates a connected sensor whose initial door state is closed.</summary>
        /// <param name="id">Nonblank sensor identifier.</param>
        /// <param name="name">Nonblank display name.</param>
        /// <param name="clock">Clock used to measure open duration; defaults to the system clock.</param>
        /// <param name="messageBus">Optional bus for status, connectivity, alarm, and close-request notifications.</param>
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

        /// <summary>Accepts a valid door state while connected and immediately reevaluates monitoring.</summary>
        /// <remarks>Repeated open readings preserve the original opening time. A state change resets the alarm latch.</remarks>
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

        /// <summary>Changes connectivity and publishes a recovery or offline notification.</summary>
        /// <remarks>The last door state and opening timestamp are retained while offline.</remarks>
        public void SetConnected(bool connected)
        {
            if (IsConnected == connected) return;
            IsConnected = connected;
            Update();
            _messageBus?.Publish(connected ? "DoorSensorRecovered" : "DoorSensorOffline", this);
        }

        /// <summary>Reevaluates severity and raises at most one alarm per observed opening.</summary>
        /// <remarks>Offline status takes priority. Reconnection includes offline time in the open duration.</remarks>
        public void Update()
        {
            TimeSpan duration = OpenDuration;
            DoorMonitoringStatus status = !IsConnected ? DoorMonitoringStatus.Offline
                : duration >= TimeSpan.FromMinutes(5) ? DoorMonitoringStatus.Critical
                : duration >= TimeSpan.FromMinutes(1) ? DoorMonitoringStatus.Warning
                : DoorMonitoringStatus.Normal;
            // Latch the alarm before notifying subscribers to prevent repeated close requests.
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
