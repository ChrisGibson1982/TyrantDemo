using Tyrant.Core.Models;

namespace Tyrant.Core.Planning;

/// <summary>A heading and the items shown under it. Groups only organise the display; they never affect execution.</summary>
public sealed record StepGroup<T>(string Heading, string Key, int Order, IReadOnlyList<T> Items);

public sealed record GroupSummary(GroupStatus Status, int Finished, int Total, bool NeedsAttention);

public static class GroupBuilder
{
    /// <summary>Headings that differ only by case or spacing are the same group.</summary>
    public static string Normalize(string? heading) =>
        string.Join(' ', (heading ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    /// <summary>Tidies a heading for display (trimmed, single spaces).</summary>
    public static string Tidy(string? heading) =>
        string.Join(' ', (heading ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Groups ordered by their earliest sequence number, items within a group in sequence order.</summary>
    public static IReadOnlyList<StepGroup<T>> Build<T>(IEnumerable<T> items, Func<T, string> heading, Func<T, int> sequence)
    {
        var order = new List<string>();
        var headings = new Dictionary<string, string>();
        var firstSeq = new Dictionary<string, int>();
        var members = new Dictionary<string, List<T>>();

        foreach (var item in items.OrderBy(sequence))
        {
            var key = Normalize(heading(item));
            if (!members.TryGetValue(key, out var list))
            {
                list = new List<T>();
                members[key] = list;
                order.Add(key);
                headings[key] = Tidy(heading(item));
                firstSeq[key] = sequence(item);
            }
            list.Add(item);
        }

        return order.Select(k => new StepGroup<T>(headings[k], k, firstSeq[k], members[k])).ToList();
    }

    /// <summary>Display-only status derived from the steps in a group.</summary>
    public static GroupSummary Summarize(IEnumerable<StepStatus> statuses)
    {
        var list = statuses.ToList();
        var total = list.Count;
        var finished = list.Count(s => s is StepStatus.Completed or StepStatus.Skipped);
        var attention = list.Any(s => s is StepStatus.Failed or StepStatus.AwaitingApproval);

        GroupStatus status;
        if (attention) status = GroupStatus.NeedsAttention;
        else if (total > 0 && finished == total) status = GroupStatus.Completed;
        else if (finished > 0 || list.Any(s => s == StepStatus.Running)) status = GroupStatus.Running;
        else status = GroupStatus.Waiting;

        return new GroupSummary(status, finished, total, attention);
    }
}
