using Dashboard.Components;
using Dashboard;
using ColdStorage.Devices;
using ColdStorage.Storage;
using Scada.Core.Message;
using ColdStorage.Managers;

var builder = WebApplication.CreateBuilder(args);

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
builder.Services.AddSingleton<Generator>(services =>
    new Generator(
        "Generator-01",
        "Backup generator",
        services.GetRequiredService<IMessageBus>(),
        roomId: builder.Configuration["Generator:RoomId"] ?? "Utility"));
builder.Services.AddSingleton<ITelemetryStore>(_ => new SqliteTelemetryStore(telemetryDatabasePath));
builder.Services.AddSingleton<TelemetryRecorder>(services =>
    new TelemetryRecorder(
        services.GetRequiredService<ITelemetryStore>(),
        services.GetRequiredService<IMessageBus>()));
builder.Services.AddHostedService<GeneratorSimulationService>();

var app = builder.Build();
app.Services.GetRequiredService<AlarmManager>(); // create AlarmManager
app.Services.GetRequiredService<TelemetryRecorder>(); // subscribe to telemetry events
app.Services.GetRequiredService<Generator>(); // create generator and subscribe it to commands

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
