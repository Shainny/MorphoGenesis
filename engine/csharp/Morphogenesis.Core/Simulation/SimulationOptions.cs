namespace Morphogenesis.Core.Simulations;

/// <summary>
/// Bounds for a simulation run. They keep runaway genomes finite.
/// </summary>
public sealed class SimulationOptions
{
    public int MaxCycles { get; set; } = 48;

    public int MaxCells { get; set; } = 4096;

    public static SimulationOptions Default => new SimulationOptions();
}
