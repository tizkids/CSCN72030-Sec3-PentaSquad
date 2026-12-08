using ColdStorage.Devices;
using ColdStorage.Managers;
using ColdStorage.Storage;
using Dashboard;
using Dashboard.Components;
using Dashboard.Services;
using Scada.Core.Message;

var builder = WebApplication.CreateBuilder(args);

// Readings and events share one SQLite file (C3, K3). Change the path in appsettings.json.
string telemetryDatabaseSetting = builder.Configuration["Telemetry:DatabasePath"]
    ?? Path.Combine("App_Data", "telemetry.db");
ArgumentException.ThrowIfNullOrWhiteSpace(telemetryDatabaseSetting);
string telemetryDatabasePath = Path.GetFullPath(telemetryDatabaseSetting, builder.Environment.ContentRootPath);
Directory.CreateDirectory(Path.GetDirectoryName(telemetryDatabasePath)!);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddSingleton<IMessageBus, MessageBus>();
builder.Services.AddSingleton<AlarmManager>();
builder.Services.AddSingleton<ITelemetryStore>(_ => new SqliteTelemetryStore(telemetryDatabasePath));
builder.Services.AddSingleton<IEventStore>(_ => new SqliteEventStore(telemetryDatabasePath));

// Saves readings that devices publish on the bus, such as the generator's.
builder.Services.AddSingleton<TelemetryRecorder>(services =>
    new TelemetryRecorder(
        services.GetRequiredService<ITelemetryStore>(),
        services.GetRequiredService<IMessageBus>()));

// The backup generator runs in real time: GeneratorSimulationService updates it every second.
builder.Services.AddSingleton<Generator>(services =>
    new Generator(
        "Generator-01",
        "Backup generator",
        services.GetRequiredService<IMessageBus>(),
        roomId: builder.Configuration["Generator:RoomId"] ?? "Utility"));
builder.Services.AddHostedService<GeneratorSimulationService>();

// The rooms' devices, and the service that updates them every 2 seconds. They share the generator above.
builder.Services.AddSingleton(services => new ColdStoragePlant(
    services.GetRequiredService<IMessageBus>(),
    services.GetRequiredService<ITelemetryStore>(),
    services.GetRequiredService<IEventStore>(),
    services.GetRequiredService<AlarmManager>(),
    services.GetRequiredService<Generator>()));
builder.Services.AddHostedService<PlantUpdateService>();

var app = builder.Build();
app.Services.GetRequiredService<AlarmManager>(); // create AlarmManager
app.Services.GetRequiredService<TelemetryRecorder>(); // subscribe to telemetry events
app.Services.GetRequiredService<Generator>(); // create generator and subscribe it to commands
app.Services.GetRequiredService<ColdStoragePlant>(); // create the devices before the first page opens

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
