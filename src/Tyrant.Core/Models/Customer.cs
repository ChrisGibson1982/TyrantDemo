namespace Tyrant.Core.Models;

public sealed record CustomerEnvironment(string Id, string Name);

public sealed record Customer(string Id, string Name, IReadOnlyList<CustomerEnvironment> Environments)
{
    public bool HasEnvironments => Environments is { Count: > 0 };
}

public static class EnvironmentKey
{
    /// <summary>At most one run may be active per environment key.</summary>
    public static string Of(string customerId, string environmentId) => $"{customerId}/{environmentId}";
}
