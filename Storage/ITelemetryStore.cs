using System;
using System.Collections.Generic;
using ScadaSystem.Core.Telemetry;

namespace ColdStorage.Storage
{
    public interface ITelemetryStore
    {
        void Save(TelemetryData reading);
        TelemetryData? GetLatest(string deviceId, string metric);
        List<TelemetryData> GetHistory(string deviceId, string metric, DateTime start, DateTime end);
    }
}
