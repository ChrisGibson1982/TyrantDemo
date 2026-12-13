using Tyrant.Core.Models;

namespace Tyrant.Core.Engine;

/// <param name="Ready">Waiting steps whose prerequisites are all satisfied.</param>
/// <param name="BlockedBy">For each other waiting step, the prerequisites still unmet.</param>
/// <param name="IsFinished">Every step is completed or skipped.</param>
/// <param name="NeedsAttention">Some step is failed or awaiting approval.</param>
public sealed record SchedulerResult(
    IReadOnlyList<Step> Ready,
    IReadOnlyDictionary<int, IReadOnlyList<int>> BlockedBy,
    bool IsFinished,
    bool NeedsAttention);

/// <summary>
/// Pure ordering rules. It never looks at a step's group heading: groups only organise the display.
/// </summary>
public static class Scheduler
{
    public static SchedulerResult Evaluate(IReadOnlyList<Step> steps, IReadOnlyDictionary<int, StepStatus> status)
    {
        var ready = new List<Step>();
        var blocked = new Dictionary<int, IReadOnlyList<int>>();
        var allDone = true;
        var attention = false;

        foreach (var step in steps)
        {
            var current = status.TryGetValue(step.Sequence, out var s) ? s : StepStatus.Waiting;

            if (current is not (StepStatus.Completed or StepStatus.Skipped)) allDone = false;
            if (current is StepStatus.Failed or StepStatus.AwaitingApproval) attention = true;
            if (current != StepStatus.Waiting) continue;

            var unmet = step.Prerequisites
                .Where(p => !(status.TryGetValue(p, out var ps) && ps is StepStatus.Completed or StepStatus.Skipped))
                .ToList();

            if (unmet.Count == 0) ready.Add(step);
            else blocked[step.Sequence] = unmet;
        }

        return new SchedulerResult(ready, blocked, allDone, attention);
    }
}
