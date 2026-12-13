using System.Text.Json;

namespace Tyrant.Core.Models;

/// <summary>One unit of work in a plan. Sequence numbers and prerequisites apply across the whole plan, whatever the group.</summary>
public sealed record Step(
    int Sequence,
    string Group,
    string Name,
    string Description,
    string OwnerGroup,
    ActionType ActionType,
    Requirement Requirement,
    IReadOnlyList<int> Prerequisites,
    IReadOnlyDictionary<string, JsonElement> Params);

public sealed record Plan(string Id, string Name, string Description, IReadOnlyList<Step> Steps);

/// <summary>Helpers for reading the free-form params of a step.</summary>
public static class ParamReader
{
    public static string? GetString(this IReadOnlyDictionary<string, JsonElement> p, string key)
    {
        if (!p.TryGetValue(key, out var el)) return null;
        return el.ValueKind switch
        {
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Number => el.ToString(),
            _ => null,
        };
    }

    public static double? GetDouble(this IReadOnlyDictionary<string, JsonElement> p, string key)
    {
        if (p.TryGetValue(key, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out var d))
            return d;
        return null;
    }

    public static IReadOnlyList<int> GetInts(this IReadOnlyDictionary<string, JsonElement> p, string key)
    {
        var result = new List<int>();
        if (p.TryGetValue(key, out var el) && el.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in el.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out var n)) result.Add(n);
            }
        }
        return result;
    }

    public static IReadOnlyList<string> GetStrings(this IReadOnlyDictionary<string, JsonElement> p, string key)
    {
        var result = new List<string>();
        if (p.TryGetValue(key, out var el) && el.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in el.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && item.GetString() is { } s) result.Add(s);
            }
        }
        return result;
    }
}
