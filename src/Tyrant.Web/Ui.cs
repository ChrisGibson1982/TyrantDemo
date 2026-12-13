using Tyrant.Core.Models;

namespace Tyrant.Web;

/// <summary>Labels and CSS class names shared by the pages.</summary>
public static class Ui
{
    public static string Label(StepStatus s) => s switch
    {
        StepStatus.Waiting => "Waiting",
        StepStatus.Running => "Running",
        StepStatus.AwaitingApproval => "Awaiting approval",
        StepStatus.Completed => "Completed",
        StepStatus.Failed => "Failed",
        StepStatus.Skipped => "Skipped",
        StepStatus.NotRun => "Not run",
        _ => s.ToString()
    };

    public static string Css(StepStatus s) => s switch
    {
        StepStatus.AwaitingApproval => "awaiting",
        StepStatus.NotRun => "notrun",
        _ => s.ToString().ToLowerInvariant()
    };

    public static string Label(GroupStatus s) => s switch
    {
        GroupStatus.NeedsAttention => "Needs attention",
        _ => s.ToString()
    };

    public static string Css(GroupStatus s) => s switch
    {
        GroupStatus.NeedsAttention => "attention",
        _ => s.ToString().ToLowerInvariant()
    };

    public static string Label(RunOutcome o) => o switch
    {
        RunOutcome.Running => "Running",
        RunOutcome.Completed => "Completed",
        RunOutcome.Failed => "Failed",
        RunOutcome.Aborted => "Aborted",
        RunOutcome.Interrupted => "Interrupted",
        _ => o.ToString()
    };

    public static string Css(RunOutcome o) => o switch
    {
        RunOutcome.Completed => "completed",
        RunOutcome.Running => "running",
        RunOutcome.Interrupted => "skipped",
        _ => "failed"
    };

    public static string Label(ActionType a) => a switch
    {
        ActionType.Script => "Script / pipeline",
        ActionType.Api => "API call",
        ActionType.Manual => "Manual task",
        ActionType.HealthCheck => "Health check",
        ActionType.AiSkill => "AI skill",
        _ => a.ToString()
    };

    public static string Label(Requirement r) => r == Requirement.Optional ? "Optional" : "Mandatory";

    public static string Time(DateTimeOffset? t) => t is null ? "-" : t.Value.ToLocalTime().ToString("HH:mm:ss");

    public static string DateTime(DateTimeOffset? t) => t is null ? "-" : t.Value.ToLocalTime().ToString("dd MMM HH:mm:ss");

    public static string Elapsed(DateTimeOffset start, DateTimeOffset? end)
    {
        var span = (end ?? DateTimeOffset.UtcNow) - start;
        return span.TotalMinutes >= 1 ? $"{(int)span.TotalMinutes}m {span.Seconds:00}s" : $"{span.Seconds}s";
    }

    public static int Percent(int done, int total) => total == 0 ? 0 : (int)Math.Round(100.0 * done / total);
}
