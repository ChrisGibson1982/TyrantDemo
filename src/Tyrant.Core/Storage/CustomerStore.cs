using Tyrant.Core.Models;

namespace Tyrant.Core.Storage;

public sealed class CustomerFile
{
    public List<Customer>? Customers { get; set; }
}

public sealed record CustomerLoadResult(IReadOnlyList<Customer> Customers, IReadOnlyList<string> Notices);

/// <summary>Loads customers and their environments from customers.json. The file is the source of truth; nothing here writes to it.</summary>
public sealed class CustomerStore
{
    private readonly string _path;

    private readonly object _lock = new();
    private string? _quarantineNotice;

    public CustomerStore(string path) => _path = path;

    public CustomerLoadResult Load()
    {
        var notices = new List<string>();
        var file = AtomicJsonFile.Read<CustomerFile>(_path, out var notice);

        // A corrupt file is renamed on the first read, so later reads see it as missing.
        // Remember why, so every load keeps explaining the real cause until a valid file appears.
        lock (_lock)
        {
            if (notice is not null) _quarantineNotice = notice;
            else if (file is not null) _quarantineNotice = null;
            notice ??= _quarantineNotice;
        }
        if (notice is not null) notices.Add(notice);

        if (file?.Customers is null)
        {
            if (notice is null && !File.Exists(_path))
                notices.Add($"{Path.GetFileName(_path)} was not found, so there are no customers to choose from.");
            return new CustomerLoadResult(Array.Empty<Customer>(), notices);
        }

        var customers = new List<Customer>();
        var seenCustomers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in file.Customers)
        {
            if (c is null || string.IsNullOrWhiteSpace(c.Id) || string.IsNullOrWhiteSpace(c.Name))
            {
                notices.Add("A customer without an id or name was ignored.");
                continue;
            }
            if (!seenCustomers.Add(c.Id))
            {
                notices.Add($"Customer id '{c.Id}' is used more than once; the later entry was ignored.");
                continue;
            }

            var envs = new List<CustomerEnvironment>();
            var seenEnvs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in c.Environments ?? Array.Empty<CustomerEnvironment>())
            {
                if (e is null || string.IsNullOrWhiteSpace(e.Id) || string.IsNullOrWhiteSpace(e.Name))
                {
                    notices.Add($"An environment without an id or name was ignored for {c.Name}.");
                    continue;
                }
                if (!seenEnvs.Add(e.Id))
                {
                    notices.Add($"Environment id '{e.Id}' is used more than once for {c.Name}; the later entry was ignored.");
                    continue;
                }
                envs.Add(e);
            }

            if (envs.Count == 0) notices.Add($"{c.Name} has no environments, so it cannot be deployed.");
            customers.Add(new Customer(c.Id, c.Name, envs));
        }

        return new CustomerLoadResult(customers, notices);
    }
}
