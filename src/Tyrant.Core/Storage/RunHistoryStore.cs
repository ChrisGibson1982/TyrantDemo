using Tyrant.Core.Models;

namespace Tyrant.Core.Storage;

public interface IRunHistoryStore
{
    /// <summary>Set when the history file could not be read.</summary>
    string? Notice { get; }

    void Save(Run run);

    IReadOnlyList<Run> List(string? customerId = null, string? environmentId = null);

    Run? Get(string runId);
}

/// <summary>Used when no history file is wanted (and in tests).</summary>
public sealed class NullRunHistoryStore : IRunHistoryStore
{
    public string? Notice => null;
    public void Save(Run run) { }
    public IReadOnlyList<Run> List(string? customerId = null, string? environmentId = null) => Array.Empty<Run>();
    public Run? Get(string runId) => null;
}

public sealed class HistoryFile
{
    public int Version { get; set; } = 1;
    public List<Run> Runs { get; set; } = new();
}

/// <summary>Saves finished runs to data/history/runs.json.</summary>
public sealed class RunHistoryStore : IRunHistoryStore
{
    private readonly string _path;
    private readonly object _lock = new();
    private string? _notice;

    public RunHistoryStore(string path) => _path = path;

    public string? Notice
    {
        get { lock (_lock) return _notice; }
    }

    public void Save(Run run)
    {
        lock (_lock)
        {
            var file = Load();
            file.Runs.RemoveAll(r => r.Id == run.Id);
            file.Runs.Add(run);
            AtomicJsonFile.Write(_path, file);
        }
    }

    public IReadOnlyList<Run> List(string? customerId = null, string? environmentId = null)
    {
        lock (_lock)
        {
            return Load().Runs
                .Where(r => customerId is null || r.CustomerId == customerId)
                .Where(r => environmentId is null || r.EnvironmentId == environmentId)
                .OrderByDescending(r => r.StartedAt)
                .ToList();
        }
    }

    public Run? Get(string runId)
    {
        lock (_lock) return Load().Runs.FirstOrDefault(r => r.Id == runId);
    }

    private HistoryFile Load()
    {
        var file = AtomicJsonFile.Read<HistoryFile>(_path, out var notice);
        if (notice is not null) _notice = notice;
        return file ?? new HistoryFile();
    }
}
