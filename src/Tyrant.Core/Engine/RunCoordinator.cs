using Tyrant.Core.Engine.Actions;
using Tyrant.Core.Models;
using Tyrant.Core.Storage;

namespace Tyrant.Core.Engine;

public sealed record StartResult(StartRequest Request, bool Accepted, string? Error, Run? Run);

public sealed record PendingApproval(Run Run, Notification Notification);

/// <summary>
/// Owns every active run, so runs survive page reloads. Allows one active run per customer environment.
/// </summary>
public sealed class RunCoordinator
{
    private readonly ActionSimulatorRegistry _registry;
    private readonly SimulationOptions _options;
    private readonly TimeProvider _time;
    private readonly IRunHistoryStore _history;
    private readonly object _gate = new();
    private readonly Dictionary<string, RunEngine> _active = new();
    private readonly Dictionary<string, string> _environmentToRun = new();
    private readonly List<Run> _finished = new();

    public RunCoordinator(ActionSimulatorRegistry registry, SimulationOptions options, TimeProvider time, IRunHistoryStore history)
    {
        _registry = registry;
        _options = options;
        _time = time;
        _history = history;
    }

    /// <summary>Raised whenever anything changes in any run. Handlers can be called from any thread.</summary>
    public event Action? Changed;

    public StartResult Start(StartRequest request)
    {
        if (request.Plan.Steps.Count == 0)
            return new StartResult(request, false, "That plan has no steps, so it cannot be started.", null);

        RunEngine engine;
        lock (_gate)
        {
            var key = EnvironmentKey.Of(request.CustomerId, request.EnvironmentId);
            if (_environmentToRun.TryGetValue(key, out var existingId) && _active.TryGetValue(existingId, out var existing))
            {
                return new StartResult(request, false,
                    $"{request.CustomerName} / {request.EnvironmentName} already has an active deployment ({existing.Run.PlanName}).",
                    null);
            }

            var run = RunFactory.Create(request, _time);
            engine = new RunEngine(run, request.Plan, _registry, _options, _time);
            engine.Changed += RaiseChanged;
            engine.Finished += OnFinished;
            _active[run.Id] = engine;
            _environmentToRun[key] = run.Id;
        }

        engine.Start();
        RaiseChanged();
        return new StartResult(request, true, null, engine.Run);
    }

    public IReadOnlyList<StartResult> StartMany(IEnumerable<StartRequest> requests) =>
        requests.Select(Start).ToList();

    public IReadOnlyList<Run> ActiveRuns()
    {
        lock (_gate) return _active.Values.Select(e => e.Run).OrderBy(r => r.StartedAt).ToList();
    }

    /// <summary>Finds an active run, one finished in this session, or one saved in history.</summary>
    public Run? FindRun(string runId)
    {
        lock (_gate)
        {
            if (_active.TryGetValue(runId, out var engine)) return engine.Run;
            var finished = _finished.FirstOrDefault(r => r.Id == runId);
            if (finished is not null) return finished;
        }
        return _history.Get(runId);
    }

    public IReadOnlyList<PendingApproval> PendingApprovals()
    {
        lock (_gate)
        {
            return _active.Values
                .Select(e => e.Run)
                .OrderBy(r => r.StartedAt)
                .SelectMany(r => r.GetNotifications().Where(n => !n.Resolved).Select(n => new PendingApproval(r, n)))
                .ToList();
        }
    }

    public CommandResult Approve(string runId, int sequence) => WithEngine(runId, e => e.Approve(sequence));
    public CommandResult Retry(string runId, int sequence) => WithEngine(runId, e => e.Retry(sequence));
    public CommandResult Skip(string runId, int sequence) => WithEngine(runId, e => e.Skip(sequence));
    public CommandResult Abort(string runId) => WithEngine(runId, e => e.Abort());

    /// <summary>Ends every active run as interrupted and saves it. Called when the application is stopping.</summary>
    public void InterruptAll()
    {
        List<RunEngine> engines;
        lock (_gate) engines = _active.Values.ToList();
        foreach (var engine in engines) engine.Interrupt();
    }

    private CommandResult WithEngine(string runId, Func<RunEngine, CommandResult> action)
    {
        RunEngine? engine;
        lock (_gate) _active.TryGetValue(runId, out engine);
        return engine is null ? CommandResult.Fail("That run is no longer active.") : action(engine);
    }

    private void OnFinished(Run run)
    {
        lock (_gate)
        {
            _active.Remove(run.Id);
            if (_environmentToRun.TryGetValue(run.EnvironmentKey, out var id) && id == run.Id)
                _environmentToRun.Remove(run.EnvironmentKey);
            _finished.Add(run);
        }

        try { _history.Save(run); }
        catch { /* history is best effort; the run is still visible this session */ }

        RaiseChanged();
    }

    private void RaiseChanged()
    {
        try { Changed?.Invoke(); }
        catch { /* subscribers must not break the engine */ }
    }
}
