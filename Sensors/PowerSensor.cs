using System;
using System.Collections.Generic;
using System.Linq;
using ColdStorage.Framework;
using Scada.Core.Message;

namespace ColdStorage.Sensors
{
    /// <summary>Severity derived from supply availability and consumption relative to peak power.</summary>
    public enum PowerMonitoringStatus { Normal, Warning, Critical }

    /// <summary>Monitors power consumption and supply outages using manual readings or looping simulation.</summary>
    /// <remarks>
    /// Consumption above 90 percent of peak power produces a warning. An explicit outage
    /// takes priority and produces critical status, with one alarm per continuous outage.
    /// </remarks>
    public class PowerSensor : global::Sensor, ISensor
    {
        private readonly IMessageBus? _messageBus;
        private readonly PowerReading[]? _playback;
        private int _index;
        private bool _outageAlarmRaised;

        /// <summary>Creates a manual sensor and calculates its initial monitoring status.</summary>
        /// <param name="id">Nonblank sensor identifier.</param>
        /// <param name="name">Nonblank display name.</param>
        /// <param name="peakPower">Finite, positive reference power in watts used for the warning threshold.</param>
        /// <param name="initialReading">Initial validated power and supply measurement.</param>
        /// <param name="messageBus">Optional bus for status changes and outage alarms.</param>
        /// <remarks>Construction emits no events; an initial outage alarm is emitted on evaluation.</remarks>
        public PowerSensor(string id, string name, double peakPower, PowerReading initialReading,
            IMessageBus? messageBus = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            if (!double.IsFinite(peakPower) || peakPower <= 0)
                throw new ArgumentOutOfRangeException(nameof(peakPower), "Peak power must be finite and positive.");
            ArgumentNullException.ThrowIfNull(initialReading);
            Id = id;
            Name = name;
            PeakPower = peakPower;
            CurrentReading = initialReading;
            _messageBus = messageBus;
            MonitoringStatus = GetStatus();
        }

        /// <summary>Copies a nonempty sequence of power readings for looping simulation.</summary>
        /// <remarks>The first sample is initial; each Update evaluates it before advancing and wrapping.</remarks>
        public PowerSensor(string id, string name, double peakPower, IEnumerable<PowerReading> readings,
            IMessageBus? messageBus = null)
            : this(id, name, peakPower, Snapshot(readings), messageBus) { }

        private PowerSensor(string id, string name, double peakPower, PowerReading[] readings, IMessageBus? messageBus)
            : this(id, name, peakPower, readings[0], messageBus)
        {
            _playback = readings;
        }

        public string Id { get; }
        public string Name { get; }
        public double PeakPower { get; }
        public PowerReading CurrentReading { get; private set; }
        /// <summary>Power consumption in watts.</summary>
        public double CurrentValue => CurrentReading.Watts;
        public string Unit => "W";
        public double Voltage => CurrentReading.Voltage;
        public double Current => CurrentReading.Current;
        public PowerSupplyStatus SupplyStatus => CurrentReading.SupplyStatus;
        public PowerMonitoringStatus MonitoringStatus { get; private set; }
        public string MonitoringColor => MonitoringStatus switch
        {
            PowerMonitoringStatus.Warning => "Yellow",
            PowerMonitoringStatus.Critical => "Red",
            _ => "Green"
        };

        public event EventHandler? ReadingChanged;
        public event EventHandler? MonitoringStatusChanged;
        public event EventHandler? AlarmTriggered;

        /// <summary>Evaluates a supplied reading, then emits ReadingChanged if its value changed.</summary>
        /// <remarks>Even an identical reading is evaluated so an unreported initial outage can trigger its alarm.</remarks>
        public void SetReading(PowerReading reading)
        {
            ArgumentNullException.ThrowIfNull(reading);
            bool changed = CurrentReading != reading;
            CurrentReading = reading;
            Evaluate();
            if (changed) ReadingChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Advances playback, or evaluates the retained manual reading.</summary>
        public void Update()
        {
            // Evaluate the initial sample before advancing so an initial outage is not skipped.
            Evaluate();
            if (_playback == null) return;
            _index = _index == _playback.Length - 1 ? 0 : _index + 1;
            SetReading(_playback[_index]);
        }

        // Exactly 90 percent remains normal; only consumption strictly above the threshold warns.
        private PowerMonitoringStatus GetStatus() => SupplyStatus == PowerSupplyStatus.Outage
            ? PowerMonitoringStatus.Critical
            : CurrentValue > PeakPower * 0.9 ? PowerMonitoringStatus.Warning : PowerMonitoringStatus.Normal;

        private void Evaluate()
        {
            PowerMonitoringStatus status = GetStatus();
            bool alarm = SupplyStatus == PowerSupplyStatus.Outage && !_outageAlarmRaised;
            // An available-supply reading rearms the latch for the next outage.
            _outageAlarmRaised = SupplyStatus == PowerSupplyStatus.Outage;
            if (MonitoringStatus != status)
            {
                MonitoringStatus = status;
                MonitoringStatusChanged?.Invoke(this, EventArgs.Empty);
                _messageBus?.Publish("PowerMonitoringStatusChanged", this);
            }
            if (alarm)
            {
                _messageBus?.Publish("PowerAlarmTriggered", this);
                AlarmTriggered?.Invoke(this, EventArgs.Empty);
            }
        }

        // Copy and validate once so playback remains stable if the source collection changes.
        private static PowerReading[] Snapshot(IEnumerable<PowerReading> readings)
        {
            ArgumentNullException.ThrowIfNull(readings);
            PowerReading[] values = readings.ToArray();
            if (values.Length == 0)
                throw new ArgumentException("Simulation requires at least one reading.", nameof(readings));
            foreach (PowerReading reading in values) ArgumentNullException.ThrowIfNull(reading);
            return values;
        }
    }
}
