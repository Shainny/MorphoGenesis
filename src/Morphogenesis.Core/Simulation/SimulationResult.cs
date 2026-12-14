using Morphogenesis.Core.Geometry;

namespace Morphogenesis.Core.Simulations;

/// <summary>
/// Outcome of one simulation run: every cell produced, with the state of the
/// embryo when growth stopped.
/// </summary>
public sealed class SimulationResult
{
    public List<Cell> Cells { get; }

    public int CyclesRun { get; }

    public bool HitCellLimit { get; }

    public SimulationResult(List<Cell> cells, int cyclesRun, bool hitCellLimit)
    {
        Cells = cells;
        CyclesRun = cyclesRun;
        HitCellLimit = hitCellLimit;
    }

    public List<Vec3> Positions()
    {
        var positions = new List<Vec3>(Cells.Count);
        foreach (Cell cell in Cells)
        {
            positions.Add(cell.Position);
        }
        return positions;
    }
}
