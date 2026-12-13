using System.Collections.Concurrent;
using System.Text.Json;
using Tyrant.Core.Engine;
using Tyrant.Core.Engine.Actions;
using Tyrant.Core.Models;
using Tyrant.Core.Storage;

namespace Tyrant.Core.Tests;

internal sealed class FuncSimulator : IActionSimulator
{
    private readonly Func<ActionContext, Task<ActionOutcome>> _run;
    public FuncSimulator(Func<ActionContext, Task<ActionOutcome>> run) => _run = run;
    public Task<ActionOutcome> RunAsync(ActionContext context) => _run(context);
}

/// <summary>Captures saved runs in memory.</summary>
internal sealed class MemoryHistory : IRunHistoryStore
{
    public ConcurrentQueue<Run> Saved { get; } = new();
    public string? Notice => null;
    public void Save(Run run) => Saved.Enqueue(run);
    public IReadOnlyList<Run> List(string? customerId = null, string? environmentId = null) => Saved.ToList();
    public Run? Get(string runId) => Saved.FirstOrDefault(r => r.Id == runId);
}

internal sealed class TempDir : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("tyrant-tests-").FullName;
    public string File(string name) => System.IO.Path.Combine(Path, name);
    public void Dispose()
    {
        try { Directory.Delete(Path, recursive: true); } catch { /* best effort */ }
    }
}

internal static class TestKit
{
    public static readonly SimulationOptions Instant = new() { SpeedFactor = 1_000_000, Seed = 1 };

    public static Step S(int seq, Requirement req = Requirement.Mandatory, string group = "G", params int[] prereqs) =>
        new(seq, group, $"Step {seq}", "Does a thing.", "Team", ActionType.Script, req, prereqs, new Dictionary<string, JsonElement>());

    public static Step With(this Step step, ActionType? action = null, string? paramsJson = null)
    {
        var dict = new Dictionary<string, JsonElement>();
        if (paramsJson is not null)
        {
            using var doc = JsonDocument.Parse(paramsJson);
            foreach (var p in doc.RootElement.EnumerateObject()) dict[p.Name] = p.Value.Clone();
        }
        return step with { ActionType = action ?? step.ActionType, Params = dict };
    }

    public static Plan P(params Step[] steps) => new("plan-" + Guid.NewGuid().ToString("N")[..6], "Test plan", "A plan used by tests.", steps);

    public static StartRequest Req(Plan plan, string customer = "c1", string env = "prod") =>
        new(customer, customer.ToUpperInvariant(), env, env, plan);

    public static ActionSimulatorRegistry RegistryOf(Func<ActionContext, Task<ActionOutcome>> run)
    {
        var sim = new FuncSimulator(run);
        return new ActionSimulatorRegistry(Enum.GetValues<ActionType>().ToDictionary(t => t, _ => (IActionSimulator)sim));
    }

    public static ActionSimulatorRegistry InstantSuccess() => RegistryOf(_ => Task.FromResult(ActionOutcome.Success()));

    public static async Task Eventually(Func<bool> condition, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Condition was not met in time.");
            await Task.Delay(10);
        }
    }

    public static string FixturePath(string name) => System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    public static string ShippedPath(params string[] parts) =>
        System.IO.Path.Combine(new[] { AppContext.BaseDirectory, "ShippedData" }.Concat(parts).ToArray());

    public static StepStatus Status(Run run, int seq) => run.Steps.Single(s => s.Sequence == seq).Status;
}
