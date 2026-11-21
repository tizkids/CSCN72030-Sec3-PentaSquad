using System;

namespace ColdStorage.Sensors
{
    /// <summary>Explicit supply availability, independent of the measured consumption.</summary>
    public enum PowerSupplyStatus { Available, Outage }

    /// <summary>A validated measurement; supply status is explicit, not inferred from zero consumption.</summary>
    public sealed record PowerReading
    {
        /// <summary>Creates an immutable measurement from independently supplied electrical values.</summary>
        /// <param name="watts">Finite, nonnegative power consumption in watts.</param>
        /// <param name="voltage">Finite, nonnegative voltage in volts.</param>
        /// <param name="current">Finite, nonnegative current in amperes.</param>
        /// <param name="supplyStatus">A defined supply state; zero watts alone does not imply an outage.</param>
        /// <remarks>Values are validated individually; no watts = voltage times current relationship is enforced.</remarks>
        public PowerReading(double watts, double voltage, double current, PowerSupplyStatus supplyStatus)
        {
            Validate(watts, nameof(watts));
            Validate(voltage, nameof(voltage));
            Validate(current, nameof(current));
            if (!Enum.IsDefined(supplyStatus)) throw new ArgumentOutOfRangeException(nameof(supplyStatus));
            Watts = watts;
            Voltage = voltage;
            Current = current;
            SupplyStatus = supplyStatus;
        }

        public double Watts { get; }
        public double Voltage { get; }
        public double Current { get; }
        public PowerSupplyStatus SupplyStatus { get; }

        private static void Validate(double value, string parameter)
        {
            if (!double.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(parameter, "Power measurements must be finite and nonnegative.");
        }
    }
}
