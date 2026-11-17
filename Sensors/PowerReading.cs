using System;

namespace ColdStorage.Sensors
{
    public enum PowerSupplyStatus { Available, Outage }

    /// <summary>A validated measurement; supply status is explicit, not inferred from zero consumption.</summary>
    public sealed record PowerReading
    {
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
