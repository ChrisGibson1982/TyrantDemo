namespace Tyrant.Core.Engine;

public sealed class SimulationOptions
{
    /// <summary>Multiplier on all simulated waits. 2 means twice as fast.</summary>
    public double SpeedFactor { get; set; } = 1;

    /// <summary>Seed for duration jitter so runs can be repeated.</summary>
    public int Seed { get; set; } = 42;
}
