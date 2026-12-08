namespace Dashboard.Services;

/// <summary>Settings for one cold room. These are the team's default values until decision 2 is agreed.</summary>
public sealed record RoomSettings(
    string Id,
    string Name,
    double Setpoint,
    double StartTemperature,
    double WarningAbove,
    double CriticalAbove,
    double StartHumidity,
    double HumidityCriticalAbove)
{
    /// <summary>The three rooms. Their limits are the ones the L2 Home page already showed.</summary>
    public static readonly IReadOnlyList<RoomSettings> Defaults =
    [
        new("frozen", "Frozen", Setpoint: -18, StartTemperature: -17, WarningAbove: -16, CriticalAbove: -14,
            StartHumidity: 60, HumidityCriticalAbove: 85),
        new("chilled", "Chilled", Setpoint: 2, StartTemperature: 2, WarningAbove: 4, CriticalAbove: 6,
            StartHumidity: 70, HumidityCriticalAbove: 85),
        new("deep-freeze", "Deep Freeze", Setpoint: -25, StartTemperature: -25, WarningAbove: -22, CriticalAbove: -20,
            StartHumidity: 55, HumidityCriticalAbove: 85),
    ];

    // Device IDs follow "<room id>-<device>" (decision 3), so the database can be searched by room.
    public string TemperatureId => $"{Id}-temp";
    public string HumidityId => $"{Id}-humidity";
    public string DoorId => $"{Id}-door";
    public string DoorLockId => $"{Id}-door-lock";
    public string CompressorId => $"{Id}-compressor";
    public string FanId => $"{Id}-fan";
    public string DefrostId => $"{Id}-defrost";
}
