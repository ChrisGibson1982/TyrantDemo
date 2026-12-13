using System.Text.Json;
using Tyrant.Core.Models;

namespace Tyrant.Core.Planning;

public sealed record ValidationIssue(string Message);

/// <summary>Plan file as written on disk, before validation. Everything is optional so problems can be reported readably.</summary>
public sealed class RawPlan
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public List<RawStep>? Steps { get; set; }
}

public sealed class RawStep
{
    public int? Sequence { get; set; }
    public string? Group { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? OwnerGroup { get; set; }
    public string? ActionType { get; set; }
    public string? Requirement { get; set; }
    public List<int>? Prerequisites { get; set; }
    public Dictionary<string, JsonElement>? Params { get; set; }
}

public sealed record PlanValidationResult(Plan? Plan, IReadOnlyList<ValidationIssue> Issues);

public static class PlanValidator
{
    public static PlanValidationResult Validate(RawPlan raw, string fallbackId)
    {
        var issues = new List<ValidationIssue>();

        if (string.IsNullOrWhiteSpace(raw.Name)) issues.Add(new("The plan is missing a name."));
        if (string.IsNullOrWhiteSpace(raw.Description)) issues.Add(new("The plan is missing a description."));

        var rawSteps = raw.Steps;
        if (rawSteps is null || rawSteps.Count == 0)
        {
            issues.Add(new("The plan has no steps, so it cannot be started."));
            return new PlanValidationResult(null, issues);
        }

        // Pass 1: duplicates of sequence numbers.
        var sequenceCounts = rawSteps.Where(s => s.Sequence is not null)
            .GroupBy(s => s.Sequence!.Value)
            .ToDictionary(g => g.Key, g => g.Count());
        foreach (var (seq, count) in sequenceCounts.Where(kv => kv.Value > 1).OrderBy(kv => kv.Key))
            issues.Add(new($"Sequence number {seq} is used by {count} steps; each step needs its own sequence number."));

        // Pass 2: per-step fields.
        var parsed = new List<(RawStep Raw, ActionType Action, Requirement Requirement)>();
        for (var i = 0; i < rawSteps.Count; i++)
        {
            var s = rawSteps[i];
            var label = Label(s, i);
            var ok = true;

            if (s.Sequence is null) { issues.Add(new($"{label} is missing a sequence number.")); ok = false; }
            else if (s.Sequence < 1) { issues.Add(new($"{label} has sequence number {s.Sequence}; it must be 1 or more.")); ok = false; }

            if (string.IsNullOrWhiteSpace(s.Group)) { issues.Add(new($"{label} is missing a group heading.")); ok = false; }
            if (string.IsNullOrWhiteSpace(s.Name)) { issues.Add(new($"{label} is missing a name.")); ok = false; }
            if (string.IsNullOrWhiteSpace(s.Description)) { issues.Add(new($"{label} is missing a description.")); ok = false; }
            if (string.IsNullOrWhiteSpace(s.OwnerGroup)) { issues.Add(new($"{label} is missing an owner group.")); ok = false; }

            if (!TryParse<ActionType>(s.ActionType, out var action))
            {
                issues.Add(new(string.IsNullOrWhiteSpace(s.ActionType)
                    ? $"{label} is missing an action type."
                    : $"{label} has an unknown action type '{s.ActionType}'. Use script, api, manual, healthCheck or aiSkill."));
                ok = false;
            }

            if (!TryParse<Requirement>(s.Requirement, out var requirement))
            {
                issues.Add(new(string.IsNullOrWhiteSpace(s.Requirement)
                    ? $"{label} is missing a requirement (mandatory or optional)."
                    : $"{label} has an unknown requirement '{s.Requirement}'. Use mandatory or optional."));
                ok = false;
            }

            if (s.Prerequisites is null) { issues.Add(new($"{label} is missing its prerequisites list (use [] for none).")); ok = false; }

            if (ok) parsed.Add((s, action, requirement));
        }

        // Pass 3: prerequisites exist, no self reference, no cycles.
        var known = new HashSet<int>(rawSteps.Where(s => s.Sequence is >= 1).Select(s => s.Sequence!.Value));
        var graphOk = true;
        foreach (var (raw0, _, _) in parsed)
        {
            var label = Label(raw0, 0);
            foreach (var p in raw0.Prerequisites!.Distinct())
            {
                if (p == raw0.Sequence) { issues.Add(new($"{label} lists itself as a prerequisite.")); graphOk = false; }
                else if (!known.Contains(p)) { issues.Add(new($"{label} needs step {p}, which does not exist in this plan.")); graphOk = false; }
            }
        }

        if (graphOk && sequenceCounts.All(kv => kv.Value == 1) && parsed.Count == rawSteps.Count)
        {
            var cycle = FindCycle(parsed.Select(p => (p.Raw.Sequence!.Value, p.Raw.Prerequisites!.Distinct().ToList())).ToList());
            if (cycle.Count > 0)
                issues.Add(new($"These steps depend on each other in a loop: {string.Join(", ", cycle.OrderBy(x => x))}."));
        }

        if (issues.Count > 0) return new PlanValidationResult(null, issues);

        // Canonical group headings: the heading used by the lowest-numbered step in each group.
        var canonical = new Dictionary<string, string>();
        foreach (var p in parsed.OrderBy(p => p.Raw.Sequence))
        {
            var key = GroupBuilder.Normalize(p.Raw.Group);
            if (!canonical.ContainsKey(key)) canonical[key] = GroupBuilder.Tidy(p.Raw.Group);
        }

        var steps = parsed
            .OrderBy(p => p.Raw.Sequence)
            .Select(p => new Step(
                p.Raw.Sequence!.Value,
                canonical[GroupBuilder.Normalize(p.Raw.Group)],
                p.Raw.Name!.Trim(),
                p.Raw.Description!.Trim(),
                p.Raw.OwnerGroup!.Trim(),
                p.Action,
                p.Requirement,
                p.Raw.Prerequisites!.Distinct().OrderBy(x => x).ToList(),
                (IReadOnlyDictionary<string, JsonElement>)(p.Raw.Params ?? new Dictionary<string, JsonElement>())))
            .ToList();

        var id = string.IsNullOrWhiteSpace(raw.Id) ? fallbackId : raw.Id.Trim();
        return new PlanValidationResult(new Plan(id, raw.Name!.Trim(), raw.Description!.Trim(), steps), issues);
    }

    private static string Label(RawStep s, int index)
    {
        var name = string.IsNullOrWhiteSpace(s.Name) ? "" : $" \"{s.Name}\"";
        return s.Sequence is { } seq ? $"Step {seq}{name}" : $"The step at position {index + 1}{name}";
    }

    private static bool TryParse<T>(string? text, out T value) where T : struct, Enum
    {
        value = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.Trim();
        if (char.IsDigit(t[0]) || t[0] == '-') return false;
        return Enum.TryParse(t, ignoreCase: true, out value) && Enum.IsDefined(value);
    }

    /// <summary>Kahn's algorithm. Returns the steps left over when no more can be ordered (those are in or behind a cycle).</summary>
    private static List<int> FindCycle(List<(int Seq, List<int> Prereqs)> steps)
    {
        var remaining = steps.ToDictionary(s => s.Seq, s => new HashSet<int>(s.Prereqs));
        var progress = true;
        while (progress && remaining.Count > 0)
        {
            progress = false;
            foreach (var seq in remaining.Where(kv => kv.Value.Count == 0).Select(kv => kv.Key).ToList())
            {
                remaining.Remove(seq);
                foreach (var other in remaining.Values) other.Remove(seq);
                progress = true;
            }
        }
        return remaining.Keys.ToList();
    }
}
