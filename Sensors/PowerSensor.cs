using System;
using System.Collections.Generic;
using System.Linq;
using ColdStorage.Framework;
using Scada.Core.Message;

namespace ColdStorage.Sensors
{
    public enum PowerMonitoringStatus { Normal, Warning, Critical }

    public class PowerSensor : global::Sensor, ISensor
    {
        private readonly IMessageBus? _messageBus;
        private readonly PowerReading[]? _playback;
        private int _index;
        private bool _outageAlarmRaised;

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

        /// <summary>The first sample is initial; each Update advances and wraps.</summary>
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

        private PowerMonitoringStatus GetStatus() => SupplyStatus == PowerSupplyStatus.Outage
            ? PowerMonitoringStatus.Critical
            : CurrentValue > PeakPower * 0.9 ? PowerMonitoringStatus.Warning : PowerMonitoringStatus.Normal;

        private void Evaluate()
        {
            PowerMonitoringStatus status = GetStatus();
            bool alarm = SupplyStatus == PowerSupplyStatus.Outage && !_outageAlarmRaised;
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
