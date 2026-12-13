using System.Text.Json.Serialization;

namespace Tyrant.Core.Models;

public sealed record LogLine(DateTimeOffset At, LogSeverity Level, string Text);

/// <summary>A simulated message to an owner group, raised when a manual step needs approval.</summary>
public sealed class Notification
{
    public DateTimeOffset At { get; set; }
    public string OwnerGroup { get; set; } = "";
    public int Sequence { get; set; }
    public string Message { get; set; } = "";
    public bool Resolved { get; set; }
}

/// <summary>The outcome of one step within a run. Plan details are copied in so history is self-contained.</summary>
public sealed class StepResult
{
    private readonly object _logLock = new();

    public int Sequence { get; set; }
    public string Group { get; set; } = "";
    public string Name { get; set; } = "";
    public string OwnerGroup { get; set; } = "";
    public ActionType ActionType { get; set; }
    public Requirement Requirement { get; set; }
    public List<int> Prerequisites { get; set; } = new();
    public StepStatus Status { get; set; } = StepStatus.Waiting;
    public int Attempts { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public List<LogLine> Log { get; set; } = new();

    public void AddLog(LogLine line)
    {
        lock (_logLock) Log.Add(line);
    }

    public LogLine[] GetLog()
    {
        lock (_logLock) return Log.ToArray();
    }
}

/// <summary>One execution of a plan for one customer environment.</summary>
public sealed class Run
{
    private readonly object _lock = new();

    public string Id { get; set; } = "";
    public string CustomerId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string EnvironmentId { get; set; } = "";
    public string EnvironmentName { get; set; } = "";
    public string PlanId { get; set; } = "";
    public string PlanName { get; set; } = "";
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public RunOutcome Outcome { get; set; } = RunOutcome.Running;
    public List<StepResult> Steps { get; set; } = new();
    public List<Notification> Notifications { get; set; } = new();

    [JsonIgnore] public string EnvironmentKey => Tyrant.Core.Models.EnvironmentKey.Of(CustomerId, EnvironmentId);
    [JsonIgnore] public bool IsActive => Outcome == RunOutcome.Running;
    [JsonIgnore] public int TotalCount => Steps.Count;
    [JsonIgnore] public int FinishedCount => Steps.Count(s => s.Status is StepStatus.Completed or StepStatus.Skipped);
    [JsonIgnore] public bool NeedsAttention => Steps.Any(s => s.Status is StepStatus.Failed or StepStatus.AwaitingApproval);

    public void AddNotification(Notification n)
    {
        lock (_lock) Notifications.Add(n);
    }

    public Notification[] GetNotifications()
    {
        lock (_lock) return Notifications.ToArray();
    }
}
