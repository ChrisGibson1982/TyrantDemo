using System.Text.Json;
using Tyrant.Core.Models;

namespace Tyrant.Core.Engine.Actions;

public enum ActionOutcomeKind { Success, Failure, AwaitApproval }

public sealed record ActionOutcome(ActionOutcomeKind Kind, string? Message = null)
{
    public static ActionOutcome Success() => new(ActionOutcomeKind.Success);
    public static ActionOutcome Failure(string message) => new(ActionOutcomeKind.Failure, message);
    public static ActionOutcome AwaitApproval() => new(ActionOutcomeKind.AwaitApproval);
}

public interface IActionSimulator
{
    Task<ActionOutcome> RunAsync(ActionContext context);
}

/// <summary>Everything a simulator needs: the step, the attempt number, a log callback and simulated time.</summary>
public sealed class ActionContext
{
    private readonly Action<LogSeverity, string> _log;
    private readonly double _speedFactor;
    private readonly TimeProvider _time;

    public ActionContext(
        Step step,
        int attempt,
        Action<LogSeverity, string> log,
        double speedFactor,
        Random random,
        TimeProvider time,
        CancellationToken cancellation)
    {
        Step = step;
        Attempt = attempt;
        _log = log;
        _speedFactor = speedFactor;
        Random = random;
        _time = time;
        Cancellation = cancellation;
    }

    public Step Step { get; }
    public int Attempt { get; }
    public Random Random { get; }
    public CancellationToken Cancellation { get; }
    public IReadOnlyDictionary<string, JsonElement> Params => Step.Params;

    public void Info(string text) => _log(LogSeverity.Info, text);
    public void Warn(string text) => _log(LogSeverity.Warn, text);
    public void Error(string text) => _log(LogSeverity.Error, text);

    /// <summary>The step's simulated duration in seconds (durationSeconds param or the default), with a little seeded jitter.</summary>
    public double Duration(double defaultSeconds)
    {
        var seconds = Params.GetDouble("durationSeconds") ?? defaultSeconds;
        return seconds * (0.85 + Random.NextDouble() * 0.3);
    }

    /// <summary>Waits for simulated time, scaled by the speed factor.</summary>
    public Task Delay(double seconds)
    {
        var scaled = seconds / (_speedFactor > 0 ? _speedFactor : 1);
        var span = TimeSpan.FromSeconds(Math.Max(0, scaled));
        return span <= TimeSpan.Zero ? Task.CompletedTask : Task.Delay(span, _time, Cancellation);
    }
}

/// <summary>Lets any step be made to fail on chosen attempts using params failOnAttempts and failureMessage.</summary>
public static class FailureScript
{
    public static bool TryFail(ActionContext context, out string message)
    {
        var attempts = context.Params.GetInts("failOnAttempts");
        if (attempts.Contains(context.Attempt))
        {
            message = context.Params.GetString("failureMessage") ?? $"Simulated failure on attempt {context.Attempt}.";
            return true;
        }
        message = "";
        return false;
    }
}
