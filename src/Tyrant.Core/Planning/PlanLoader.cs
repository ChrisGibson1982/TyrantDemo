using System.Text.Json;
using Tyrant.Core.Models;
using Tyrant.Core.Storage;

namespace Tyrant.Core.Planning;

/// <summary>A plan file after loading. Unavailable plans carry the reasons.</summary>
public sealed record LoadedPlan(
    string Id,
    string FileName,
    string Name,
    string Description,
    Plan? Plan,
    IReadOnlyList<ValidationIssue> Issues)
{
    public bool IsAvailable => Plan is not null && Issues.Count == 0;
    public int StepCount => Plan?.Steps.Count ?? 0;
    public int GroupCount => Plan is null ? 0 : GroupBuilder.Build(Plan.Steps, s => s.Group, s => s.Sequence).Count;
}

public sealed class PlanLoader
{
    private readonly string _folder;

    public PlanLoader(string folder) => _folder = folder;

    public IReadOnlyList<LoadedPlan> LoadAll()
    {
        if (!Directory.Exists(_folder)) return Array.Empty<LoadedPlan>();

        var result = new List<LoadedPlan>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(_folder, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var loaded = ParseFile(file);
            if (!ids.Add(loaded.Id))
            {
                loaded = loaded with
                {
                    Plan = null,
                    Issues = loaded.Issues.Append(new ValidationIssue($"Plan id '{loaded.Id}' is already used by another plan file.")).ToList(),
                };
            }
            result.Add(loaded);
        }
        return result;
    }

    public LoadedPlan? Find(string id) =>
        LoadAll().FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Reads and validates one plan file. Never throws for bad content.</summary>
    public static LoadedPlan ParseFile(string path)
    {
        var fileName = Path.GetFileName(path);
        var stem = Path.GetFileNameWithoutExtension(path);

        RawPlan? raw;
        try
        {
            raw = JsonSerializer.Deserialize<RawPlan>(File.ReadAllText(path), JsonDefaults.Read);
        }
        catch (JsonException ex)
        {
            return Unavailable(stem, fileName, $"The file is not valid plan JSON: {ex.Message}");
        }
        catch (IOException ex)
        {
            return Unavailable(stem, fileName, $"The file could not be read: {ex.Message}");
        }

        if (raw is null) return Unavailable(stem, fileName, "The file is empty.");

        var result = PlanValidator.Validate(raw, stem);
        var id = string.IsNullOrWhiteSpace(raw.Id) ? stem : raw.Id!.Trim();
        return new LoadedPlan(
            id,
            fileName,
            string.IsNullOrWhiteSpace(raw.Name) ? stem : raw.Name!.Trim(),
            raw.Description?.Trim() ?? "",
            result.Plan,
            result.Issues);
    }

    private static LoadedPlan Unavailable(string id, string fileName, string message) =>
        new(id, fileName, id, "", null, new[] { new ValidationIssue(message) });
}
