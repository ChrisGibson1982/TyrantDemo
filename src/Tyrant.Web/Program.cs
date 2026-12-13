using Tyrant.Core.Engine;
using Tyrant.Core.Planning;
using Tyrant.Core.Storage;
using Tyrant.Web.Components;

var builder = WebApplication.CreateBuilder(args);

var dataRoot = builder.Configuration["Tyrant:DataRoot"] ?? "data";
if (!Path.IsPathRooted(dataRoot))
    dataRoot = Path.Combine(builder.Environment.ContentRootPath, dataRoot);

var simulation = new SimulationOptions();
builder.Configuration.GetSection("Simulation").Bind(simulation);

builder.Services.AddRazorComponents().AddInteractiveServerComponents();

builder.Services.AddSingleton(new PlanLoader(Path.Combine(dataRoot, "plans")));
builder.Services.AddSingleton(new CustomerStore(Path.Combine(dataRoot, "customers.json")));
builder.Services.AddSingleton<IRunHistoryStore>(new RunHistoryStore(Path.Combine(dataRoot, "history", "runs.json")));
builder.Services.AddSingleton(simulation);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new ActionSimulatorRegistry());
builder.Services.AddSingleton<RunCoordinator>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForStatusCodePages: true);
}

app.UseStaticFiles();
app.UseAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

// Runs still in flight when the app stops are saved to history as interrupted.
app.Lifetime.ApplicationStopping.Register(() =>
    app.Services.GetRequiredService<RunCoordinator>().InterruptAll());

app.Run();
