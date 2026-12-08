using ColdStorage.Managers;
using ColdStorage.Storage;
using Dashboard.Components;
using Dashboard.Services;
using Scada.Core.Message;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddSingleton<IMessageBus, MessageBus>();
builder.Services.AddSingleton<AlarmManager>();

// Readings and events share one SQLite file (C3, K3). Change the path in appsettings.json.
string databasePath = builder.Configuration["Storage:DatabasePath"] ?? "coldstorage.db";
if (!Path.IsPathRooted(databasePath))
    databasePath = Path.Combine(builder.Environment.ContentRootPath, databasePath);
builder.Services.AddSingleton<ITelemetryStore>(_ => new SqliteTelemetryStore(databasePath));
builder.Services.AddSingleton<IEventStore>(_ => new SqliteEventStore(databasePath));

// The real devices, and the service that updates them every 2 seconds.
builder.Services.AddSingleton(services => new ColdStoragePlant(
    services.GetRequiredService<IMessageBus>(),
    services.GetRequiredService<ITelemetryStore>(),
    services.GetRequiredService<IEventStore>(),
    services.GetRequiredService<AlarmManager>()));
builder.Services.AddHostedService<PlantUpdateService>();

var app = builder.Build();
app.Services.GetRequiredService<AlarmManager>(); // create AlarmManager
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
