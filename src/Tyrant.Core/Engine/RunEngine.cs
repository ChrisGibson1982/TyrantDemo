using Tyrant.Core.Engine.Actions;
using Tyrant.Core.Models;

namespace Tyrant.Core.Engine;

public sealed record StartRequest(string CustomerId, string CustomerName, string EnvironmentId, string EnvironmentName, Plan Plan);

public sealed record CommandResult(bool Ok, string? Error = null)
{
    public static CommandResult Success() => new(true);
    public static CommandResult Fail(string error) => new(false, error);
}

public static class RunFactory
{
    public static Run Create(StartRequest request, TimeProvider time)
    {
        var run = new Run
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            CustomerId = request.CustomerId,
            CustomerName = request.CustomerName,
            EnvironmentId = request.EnvironmentId,
            EnvironmentName = request.EnvironmentName,
            PlanId = request.Plan.Id,
            PlanName = request.Plan.Name,
            StartedAt = time.GetUtcNow(),
            Outcome = RunOutcome.Running,
        };

        foreach (var step in request.Plan.Steps)
        {
            run.Steps.Add(new StepResult
            {
                Sequence = step.Sequence,
                Group = step.Group,
                Name = step.Name,
                OwnerGroup = step.OwnerGroup,
                ActionType = step.ActionType,
                Requirement = step.Requirement,
                Prerequisites = step.Prerequisites.ToList(),
                Status = StepStatus.Waiting,
            });
        }
        return run;
    }
}

/// <summary>
/// Drives one run. After every change it asks the <see cref="Scheduler"/> what is ready and starts all of it in parallel.
/// </summary>
public sealed class RunEngine
{
    private readonly Run _run;
    private readonly Plan _plan;
    private readonly ActionSimulatorRegistry _registry;
    private readonly SimulationOptions _options;
    private readonly TimeProvider _time;
    private readonly Dictionary<int, StepResult> _results;
    private readonly Dictionary<int, TaskCompletionSource> _approvals = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly object _gate = new();
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _finished;

    public RunEngine(Run run, Plan plan, ActionSimulatorRegistry registry, SimulationOptions options, TimeProvider time)
    {
        _run = run;
        _plan = plan;
        _registry = registry;
        _options = options;
        _time = time;
        _results = run.Steps.ToDictionary(s => s.Sequence);
    }

    public Run Run => _run;
    public Plan Plan => _plan;
    public Task Completion => _completion.Task;

    /// <summary>Raised after any change to the run (status, log line, notification, outcome).</summary>
    public event Action? Changed;

    /// <summary>Raised once, when the run reaches a final outcome.</summary>
    public event Action<Run>? Finished;

    public void Start() => Pump();

    // ---- presenter actions -------------------------------------------------------------

    public CommandResult Approve(int sequence)
    {
        TaskCompletionSource? tcs;
        lock (_gate)
        {
            if (_finished) return CommandResult.Fail("This run has already finished.");
            if (!_results.TryGetValue(sequence, out var r)) return CommandResult.Fail("Unknown step.");
            if (r.Status != StepStatus.AwaitingApproval || !_approvals.TryGetValue(sequence, out tcs))
                return CommandResult.Fail("That step is not waiting for approval.");
            _approvals.Remove(sequence);
        }

        foreach (var n in _run.GetNotifications().Where(n => n.Sequence == sequence && !n.Resolved))
            n.Resolved = true;

        tcs.TrySetResult();
        return CommandResult.Success();
    }

    public CommandResult Retry(int sequence)
    {
        StepResult r;
        lock (_gate)
        {
            if (_finished) return CommandResult.Fail("This run has already finished.");
            if (!_results.TryGetValue(sequence, out r!)) return CommandResult.Fail("Unknown step.");
            if (r.Status != StepStatus.Failed) return CommandResult.Fail("Only a failed step can be retried.");
            r.Status = StepStatus.Waiting;
        }

        AddLog(r, LogSeverity.Info, "Retry requested by presenter.");
        Pump();
        return CommandResult.Success();
    }

    public CommandResult Skip(int sequence)
    {
        StepResult r;
        lock (_gate)
        {
            if (_finished) return CommandResult.Fail("This run has already finished.");
            if (!_results.TryGetValue(sequence, out r!)) return CommandResult.Fail("Unknown step.");
            if (r.Requirement != Requirement.Optional) return CommandResult.Fail("Only optional steps can be skipped.");
            if (r.Status != StepStatus.Failed) return CommandResult.Fail("Only a failed step can be skipped.");
            r.Status = StepStatus.Skipped;
            r.EndedAt = _time.GetUtcNow();
        }

        AddLog(r, LogSeverity.Warn, "Skipped by presenter.");
        Pump();
        return CommandResult.Success();
    }

    public CommandResult Abort() => Stop(RunOutcome.Aborted, "Run aborted by presenter.");

    /// <summary>Used when the application is stopping while the run is active.</summary>
    public CommandResult Interrupt() => Stop(RunOutcome.Interrupted, "The application stopped while this run was active.");

    // ---- internals ----------------------------------------------------------------------

    private void Pump()
    {
        var toStart = new List<(Step Step, StepResult Result)>();
        var finish = false;

        lock (_gate)
        {
            if (_finished) return;

            var status = _results.ToDictionary(kv => kv.Key, kv => kv.Value.Status);
            var eval = Scheduler.Evaluate(_plan.Steps, status);

            if (eval.IsFinished)
            {
                finish = TryFinishLocked(RunOutcome.Completed);
            }
            else
            {
                foreach (var step in eval.Ready)
                {
                    var r = _results[step.Sequence];
                    r.Status = StepStatus.Running;
                    r.Attempts++;
                    r.StartedAt = _time.GetUtcNow();
                    r.EndedAt = null;
                    toStart.Add((step, r));
                }
            }
        }

        foreach (var (step, result) in toStart)
        {
            AddLog(result, LogSeverity.Info, $"Attempt {result.Attempts} started.");
            var s = step;
            _ = Task.Run(() => ExecuteAsync(s));
        }

        if (finish) FireFinished();
        RaiseChanged();
    }

    private async Task ExecuteAsync(Step step)
    {
        var result = _results[step.Sequence];
        int attempt;
        lock (_gate) attempt = result.Attempts;

        var random = new Random(unchecked(_options.Seed + step.Sequence * 7919 + attempt * 104729));
        var context = new ActionContext(
            step, attempt, (severity, text) => AddLog(result, severity, text),
            _options.SpeedFactor, random, _time, _cts.Token);

        ActionOutcome outcome;
        try
        {
            outcome = await _registry.Get(step.ActionType).RunAsync(context).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            AddLog(result, LogSeverity.Error, $"Unexpected simulator error: {ex.Message}");
            outcome = ActionOutcome.Failure(ex.Message);
        }

        switch (outcome.Kind)
        {
            case ActionOutcomeKind.Success:
                CompleteStep(result, "Completed successfully.");
                break;
            case ActionOutcomeKind.Failure:
                FailStep(result, outcome.Message);
                break;
            case ActionOutcomeKind.AwaitApproval:
                await WaitForApprovalAsync(step, result).ConfigureAwait(false);
                break;
        }
    }

    private async Task WaitForApprovalAsync(Step step, StepResult result)
    {
        TaskCompletionSource tcs;
        Notification note;
        lock (_gate)
        {
            if (_finished || result.Status != StepStatus.Running) return;
            result.Status = StepStatus.AwaitingApproval;
            tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _approvals[step.Sequence] = tcs;
            note = new Notification
            {
                At = _time.GetUtcNow(),
                OwnerGroup = step.OwnerGroup,
                Sequence = step.Sequence,
                Message = $"{step.OwnerGroup}: please complete \"{step.Name}\" for {_run.CustomerName} / {_run.EnvironmentName}.",
            };
        }

        _run.AddNotification(note);
        AddLog(result, LogSeverity.Warn, $"Simulated notification sent to {step.OwnerGroup}. Waiting for approval.");

        try
        {
            await tcs.Task.WaitAsync(_cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        CompleteStep(result, "Approved by presenter.");
    }

    private void CompleteStep(StepResult result, string note)
    {
        lock (_gate)
        {
            if (_finished || result.Status is not (StepStatus.Running or StepStatus.AwaitingApproval)) return;
            result.Status = StepStatus.Completed;
            result.EndedAt = _time.GetUtcNow();
        }

        AddLog(result, LogSeverity.Info, note);
        Pump();
    }

    private void FailStep(StepResult result, string? message)
    {
        lock (_gate)
        {
            if (_finished || result.Status != StepStatus.Running) return;
            result.Status = StepStatus.Failed;
            result.EndedAt = _time.GetUtcNow();
        }

        AddLog(result, LogSeverity.Error, $"Step failed on attempt {result.Attempts}: {message}");
        RaiseChanged();
    }

    private CommandResult Stop(RunOutcome outcome, string message)
    {
        List<TaskCompletionSource> waiting;
        bool finish;
        lock (_gate)
        {
            if (_finished) return CommandResult.Fail("This run has already finished.");
            var now = _time.GetUtcNow();
            foreach (var r in _results.Values)
            {
                if (r.Status is StepStatus.Waiting or StepStatus.Running or StepStatus.AwaitingApproval)
                {
                    r.Status = StepStatus.NotRun;
                    r.EndedAt ??= now;
                }
            }
            waiting = _approvals.Values.ToList();
            _approvals.Clear();
            finish = TryFinishLocked(outcome);
        }

        _cts.Cancel();
        foreach (var tcs in waiting) tcs.TrySetCanceled();

        foreach (var r in _results.Values.Where(r => r.Status == StepStatus.NotRun))
            AddLog(r, LogSeverity.Warn, message);

        if (finish) FireFinished();
        RaiseChanged();
        return CommandResult.Success();
    }

    private bool TryFinishLocked(RunOutcome outcome)
    {
        if (_finished) return false;
        _finished = true;
        _run.Outcome = outcome;
        _run.EndedAt = _time.GetUtcNow();
        return true;
    }

    private void FireFinished()
    {
        _completion.TrySetResult();
        try { Finished?.Invoke(_run); }
        catch { /* a listener must never break the engine */ }
    }

    private void AddLog(StepResult result, LogSeverity severity, string text)
    {
        result.AddLog(new LogLine(_time.GetUtcNow(), severity, text));
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        try { Changed?.Invoke(); }
        catch { /* a listener must never break the engine */ }
    }
}
