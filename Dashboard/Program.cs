using Dashboard.Components;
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
builder.Services.AddSingleton<ITelemetryStore>(_ => new SqliteTelemetryStore(telemetryDatabasePath));
builder.Services.AddSingleton<TelemetryRecorder>(services =>
    new TelemetryRecorder(
        services.GetRequiredService<ITelemetryStore>(),
        services.GetRequiredService<IMessageBus>()));

var app = builder.Build();
app.Services.GetRequiredService<AlarmManager>(); // create AlarmManager
app.Services.GetRequiredService<TelemetryRecorder>(); // subscribe to telemetry events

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
