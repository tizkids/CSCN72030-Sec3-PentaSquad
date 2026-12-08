using System.Text.Json;
using ColdStorage.Devices;
using ColdStorage.Managers;
using ColdStorage.Sensors;
using ColdStorage.Storage;
using ColdStorage.Zones;
using Scada.Core.Message;
using ScadaSystem.Core.Telemetry;

namespace Dashboard.Services;

/// <summary>One cold room and the real devices in it.</summary>
public sealed class RoomUnit
{
    internal RoomUnit(RoomSettings settings, IMessageBus bus)
    {
        Settings = settings;
        Zone = new ColdRoom(settings.Id, settings.Name, settings.Setpoint, settings.Name, bus);
        Temperature = new TempSensor(settings.TemperatureId, $"{settings.Name} temperature",
            settings.StartTemperature, settings.CriticalAbove, bus);
        Humidity = new HumiditySensor(settings.HumidityId, $"{settings.Name} humidity",
            settings.StartHumidity, settings.HumidityCriticalAbove, bus);
        Door = new DoorSensor(settings.DoorId, $"{settings.Name} door", messageBus: bus);
        DoorLock = new DoorLock(settings.DoorLockId, $"{settings.Name} door lock", Door, bus);
        Compressor = new Compressor(settings.CompressorId, $"{settings.Name} compressor", bus);
        Fan = new Fan(settings.FanId, $"{settings.Name} fan", bus);
        Defrost = new Defrost(settings.DefrostId, $"{settings.Name} defrost", bus);

        foreach (var device in new ColdStorage.Framework.IDevice[]
                     { Temperature, Humidity, Door, DoorLock, Compressor, Fan, Defrost })
            Zone.AddDevice(device);
    }

    public RoomSettings Settings { get; }
    public ColdRoom Zone { get; }
    public TempSensor Temperature { get; }
    public HumiditySensor Humidity { get; }
    public DoorSensor Door { get; }
    public DoorLock DoorLock { get; }
    public Compressor Compressor { get; }
    public Fan Fan { get; }
    public Defrost Defrost { get; }

    /// <summary>The compressor class has no fault state, so the plant keeps it here.</summary>
    public bool CompressorFaulty { get; internal set; }
    public int BoostTicksLeft { get; internal set; }
    public bool IsBoosting => BoostTicksLeft > 0;

    /// <summary>"critical", "warning" or "normal", used as the room card's CSS class.</summary>
    public string Status =>
        Temperature.CurrentValue >= Settings.CriticalAbove ? "critical" :
        Temperature.CurrentValue >= Settings.WarningAbove ? "warning" : "normal";

    public string CompressorStatus =>
        CompressorFaulty ? "Faulty" : IsBoosting ? "Boosting" : Compressor.IsActive ? "Running" : "Idle";
}

/// <summary>
/// Creates every device, moves the simulation forward on each Tick, saves readings to SQLite,
/// and carries out operator commands. Pages read from it; PlantUpdateService calls Tick every 2 seconds.
/// </summary>
public sealed class ColdStoragePlant : IDisposable
{
    public const string OperatorActionEvent = "OperatorAction";
    public const string FacilityId = "facility";
    public const string PowerSensorId = "main-power";
    public const string GeneratorId = "backup-generator";

    /// <summary>Ticks a boost lasts (5 ticks = 10 seconds).</summary>
    public const int BoostTicks = 5;
    /// <summary>Generator hours that pass on each tick, sped up so fuel use is visible in a demo.</summary>
    public const double GeneratorHoursPerTick = 0.1;

    private const double PeakPower = 10_000;
    private const double MainsVoltage = 230;

    private readonly object _lock = new();
    private readonly IMessageBus _bus;
    private readonly ITelemetryStore _telemetryStore;
    private readonly AlarmManager _alarms;
    private readonly TelemetryRecorder _recorder;
    private readonly EventRecorder _eventRecorder;
    private readonly Random _random;
    private readonly List<(string EventName, Action<object> Handler)> _subscriptions = new();

    public ColdStoragePlant(IMessageBus bus, ITelemetryStore telemetryStore, IEventStore eventStore,
        AlarmManager alarms, IEnumerable<RoomSettings>? rooms = null, Random? random = null)
    {
        _bus = bus;
        _telemetryStore = telemetryStore;
        _alarms = alarms;
        _random = random ?? new Random();

        // Save events before any device is created, so nothing is missed (K3, decision 5).
        _eventRecorder = new EventRecorder(bus, eventStore, RecordedEvents);
        _recorder = new TelemetryRecorder(telemetryStore);

        Rooms = (rooms ?? RoomSettings.Defaults).Select(settings => new RoomUnit(settings, bus)).ToList();
        Power = new PowerSensor(PowerSensorId, "Main power", PeakPower, ReadingFor(PowerSupplyStatus.Available), bus);
        Generator = new Generator(GeneratorId, "Backup generator", bus, roomId: FacilityId);

        foreach (RoomUnit room in Rooms)
        {
            _recorder.Add(room.Settings.Id, room.Temperature);
            _recorder.Add(room.Settings.Id, room.Humidity);
            _recorder.Add(room.Settings.Id, room.Door);
            _recorder.Add(room.Settings.Id, room.DoorLock);
            _recorder.Add(room.Settings.Id, room.Compressor);
            _recorder.Add(room.Settings.Id, room.Fan);
            _recorder.Add(room.Settings.Id, room.Defrost);
            room.DoorLock.Lock();
            room.Fan.Start();
        }
        _recorder.Add(FacilityId, Power);

        // The generator sends its own readings on the bus, so save those too.
        Subscribe("TelemetryRecorded", data => { if (data is TelemetryData reading) _telemetryStore.Save(reading); });

        // Turn device alarms into alarms the Alarms page shows.
        Subscribe("TemperatureAlarmTriggered", data => RaiseFor(data, "Temperature at or above the critical limit", 3));
        Subscribe("HumidityAlarmTriggered", data => RaiseFor(data, "Humidity at or above the critical limit", 2));
        Subscribe("DoorAlarmTriggered", data => RaiseFor(data, "Door open for 5 minutes", 2));
        Subscribe("DoorForcedOpen", data => RaiseFor(data, "Door forced open while locked", 3));
        Subscribe("PowerAlarmTriggered", data => RaiseFor(data, "Main power outage", 3));
    }

    /// <summary>The events saved to history: the K3 defaults plus operator actions (decision 5).</summary>
    public static IReadOnlyList<string> RecordedEvents { get; } =
        [.. EventRecorder.DefaultEvents, OperatorActionEvent];

    public IReadOnlyList<RoomUnit> Rooms { get; }
    public PowerSensor Power { get; }
    public Generator Generator { get; }
    public bool PowerOutage => Power.SupplyStatus == PowerSupplyStatus.Outage;

    /// <summary>Raised after every tick and every operator command. Pages refresh when it fires.</summary>
    public event Action? Changed;

    public RoomUnit? FindRoom(string roomId) => Rooms.FirstOrDefault(room => room.Settings.Id == roomId);

    /// <summary>Moves the simulation forward one step, then saves every reading.</summary>
    public void Tick()
    {
        lock (_lock)
        {
            foreach (RoomUnit room in Rooms) Simulate(room);
            Power.SetReading(ReadingFor(Power.SupplyStatus)); // Keeps an outage, updates the load otherwise.
            Generator.UpdateTick(GeneratorHoursPerTick);
            _recorder.Record();
        }
        Changed?.Invoke();
    }

    // ----- Operator commands. Each returns null on success, or a message saying why it was refused. -----

    public string? Boost(string roomId) => Act(roomId, room =>
    {
        if (room.CompressorFaulty) return $"Cannot boost {room.Settings.Name}: compressor is faulty";
        if (PowerOutage && !Generator.IsActive) return $"Cannot boost {room.Settings.Name}: no power";
        room.BoostTicksLeft = BoostTicks;
        room.Compressor.Start();
        LogAction(room.Compressor.Id, $"{room.Settings.Name} compressor boosted");
        return null;
    });

    public string? StopBoost(string roomId) => Act(roomId, room =>
    {
        room.BoostTicksLeft = 0;
        LogAction(room.Compressor.Id, $"{room.Settings.Name} compressor boost stopped");
        return null;
    });

    public string? SetDefrost(string roomId, bool on) => Act(roomId, room =>
    {
        if (on) room.Defrost.Start(); else room.Defrost.Stop();
        LogAction(room.Defrost.Id, $"{room.Settings.Name} defrost {(on ? "started" : "stopped")}");
        return null;
    });

    /// <summary>Fan is on/off, because the Fan class only has Start and Stop (decision 6).</summary>
    public string? SetFan(string roomId, bool on) => Act(roomId, room =>
    {
        if (on) room.Fan.Start(); else room.Fan.Stop();
        LogAction(room.Fan.Id, $"{room.Settings.Name} fan turned {(on ? "on" : "off")}");
        return null;
    });

    public string? SetDoorLocked(string roomId, bool locked) => Act(roomId, room =>
    {
        if (locked && !room.DoorLock.Lock())
            return $"Cannot lock {room.Settings.Name}: the door is open";
        if (!locked) room.DoorLock.Unlock();
        LogAction(room.DoorLock.Id, $"{room.Settings.Name} door {(locked ? "locked" : "unlocked")}");
        return null;
    });

    /// <summary>Simulates someone opening or closing the door.</summary>
    public string? SetDoorOpen(string roomId, bool open) => Act(roomId, room =>
    {
        room.Door.SetReading(open ? DoorState.Open : DoorState.Closed);
        LogAction(room.Door.Id, $"{room.Settings.Name} door {(open ? "opened" : "closed")} (simulated)");
        return null;
    });

    public string? SetCompressorFault(string roomId, bool faulty) => Act(roomId, room =>
    {
        room.CompressorFaulty = faulty;
        if (faulty)
        {
            room.BoostTicksLeft = 0;
            room.Compressor.Stop();
        }
        LogAction(room.Compressor.Id, $"{room.Settings.Name} compressor {(faulty ? "fault simulated" : "repaired")}");
        if (faulty) _alarms.Raise(room.Compressor.Id, $"{room.Settings.Name} compressor fault", 3);
        return null;
    });

    public string? SetGeneratorRunning(bool running) => Act(() =>
    {
        if (running && Generator.IsFaulty) return "Cannot start the generator: it is faulty";
        Generator.Switch(running);
        if (running && !Generator.IsActive) return "The generator failed to start";
        LogAction(Generator.Id, $"Generator {(running ? "started" : "stopped")} by operator");
        return null;
    });

    public string? SetGeneratorFault(bool faulty) => Act(() =>
    {
        Generator.SetFault(faulty);
        LogAction(Generator.Id, faulty ? "Generator fault simulated" : "Generator fault cleared");
        return null;
    });

    /// <summary>Simulates a mains power cut. The generator starts by itself on the outage alarm.</summary>
    public string? SetPowerOutage(bool outage) => Act(() =>
    {
        Power.SetReading(ReadingFor(outage ? PowerSupplyStatus.Outage : PowerSupplyStatus.Available));
        LogAction(Power.Id, outage ? "Power outage simulated" : "Mains power restored");
        return null;
    });

    /// <summary>Text to show for a saved event: its "Message" or "Details" field if it has one, otherwise the raw details.</summary>
    public static string Describe(EventRecord record)
    {
        if (!record.Details.StartsWith('{')) return record.Details;
        try
        {
            using JsonDocument json = JsonDocument.Parse(record.Details);
            foreach (string name in new[] { "Message", "Details" })
                if (json.RootElement.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String)
                    return value.GetString() ?? "";
        }
        catch (JsonException) { }
        return record.Details;
    }

    public void Dispose()
    {
        foreach (var (eventName, handler) in _subscriptions) _bus.Unsubscribe(eventName, handler);
        _eventRecorder.Dispose();
    }

    // ----- Simulation -----

    private void Simulate(RoomUnit room)
    {
        RoomSettings settings = room.Settings;
        double temperature = room.Temperature.CurrentValue;
        bool hasPower = !PowerOutage || Generator.IsActive;

        // Thermostat: run the compressor above the setpoint, rest below it. Boost forces it on.
        if (room.CompressorFaulty || !hasPower) room.Compressor.Stop();
        else if (room.IsBoosting || temperature > settings.Setpoint + 0.5) room.Compressor.Start();
        else if (temperature < settings.Setpoint - 0.5) room.Compressor.Stop();

        double change = 0.15; // Heat leaks in.
        if (room.Compressor.IsActive)
        {
            double cooling = room.IsBoosting ? 0.8 : 0.35;
            if (!room.Fan.IsActive) cooling /= 2; // Without the fan, air does not move past the coils.
            change -= cooling;
        }
        if (room.Door.State == DoorState.Open) change += 0.4;
        if (room.Defrost.IsActive) change += 0.5;
        change += (_random.NextDouble() - 0.5) * 0.1;
        room.Temperature.SetReading(Math.Round(temperature + change, 1));

        double humidityChange = (_random.NextDouble() - 0.5) * 1.0;
        if (room.Door.State == DoorState.Open) humidityChange += 1.0;
        if (room.Defrost.IsActive) humidityChange += 1.5;
        if (room.Compressor.IsActive) humidityChange -= 0.3; // Cooling dries the air.
        room.Humidity.SetReading(Math.Clamp(Math.Round(room.Humidity.CurrentValue + humidityChange, 1), 30, 95));

        room.Door.Update();
        if (room.BoostTicksLeft > 0) room.BoostTicksLeft--;
    }

    private PowerReading ReadingFor(PowerSupplyStatus status)
    {
        if (status == PowerSupplyStatus.Outage) return new PowerReading(0, 0, 0, PowerSupplyStatus.Outage);
        double watts = 300; // Lights and controls.
        foreach (RoomUnit room in Rooms)
        {
            if (room.Compressor.IsActive) watts += room.IsBoosting ? 2500 : 1500;
            if (room.Fan.IsActive) watts += 200;
            if (room.Defrost.IsActive) watts += 800;
        }
        return new PowerReading(watts, MainsVoltage, Math.Round(watts / MainsVoltage, 2), PowerSupplyStatus.Available);
    }

    // ----- Helpers -----

    private string? Act(string roomId, Func<RoomUnit, string?> action)
    {
        RoomUnit room = FindRoom(roomId) ?? throw new ArgumentException($"Unknown room {roomId}.", nameof(roomId));
        return Act(() => action(room));
    }

    private string? Act(Func<string?> action)
    {
        string? error;
        lock (_lock) error = action();
        if (error != null) LogAction("operator", error);
        Changed?.Invoke();
        return error;
    }

    private void LogAction(string source, string message) =>
        _bus.Publish(OperatorActionEvent, new { Source = source, Message = message });

    private void RaiseFor(object data, string details, int severity)
    {
        string source = data is ColdStorage.Framework.IDevice device ? device.Id : "plant";
        _alarms.Raise(source, details, severity);
    }

    private void Subscribe(string eventName, Action<object> handler)
    {
        _bus.Subscribe(eventName, handler);
        _subscriptions.Add((eventName, handler));
    }
}
