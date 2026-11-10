using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdStorage.Sensors
{
    /// <summary>A validated snapshot of a finite sequence loaded by the caller.</summary>
    internal sealed class LoopingReadings
    {
        private readonly double[] _values;
        private int _index;

        internal LoopingReadings(IEnumerable<double> readings, Action<double> validate)
        {
            ArgumentNullException.ThrowIfNull(readings);
            _values = readings.ToArray();
            if (_values.Length == 0)
                throw new ArgumentException("Simulation requires at least one reading.", nameof(readings));
            foreach (double value in _values) validate(value);
        }

        internal double InitialValue => _values[0];

        internal double Next()
        {
            _index = _index == _values.Length - 1 ? 0 : _index + 1;
            return _values[_index];
        }
    }
}
