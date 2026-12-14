using Morphogenesis.Core.Geometry;

namespace Morphogenesis.Core.Simulations;

/// <summary>
/// Outcome of one simulation run: every cell produced, with the state of the
/// embryo when growth stopped, how many division attempts were cancelled by
/// the collision rule, which genes were read at least once, and whether the
/// growth stopped naturally (instead of running until a bound was hit).
/// </summary>
public sealed class SimulationResult
{
    public List<Cell> Cells { get; }

    public int CyclesRun { get; }

    public bool HitCellLimit { get; }

    public int BlockedDivisions { get; }

    public bool[] ReadGenes { get; }

    public bool StoppedNaturally { get; }

    public int ExpressedGenes
    {
        get
        {
            int count = 0;
            foreach (bool read in ReadGenes)
            {
                if (read)
                {
                    count++;
                }
            }
            return count;
        }
    }

    public SimulationResult(
        List<Cell> cells,
        int cyclesRun,
        bool hitCellLimit,
        int blockedDivisions,
        bool[] readGenes,
        bool stoppedNaturally)
    {
        Cells = cells;
        CyclesRun = cyclesRun;
        HitCellLimit = hitCellLimit;
        BlockedDivisions = blockedDivisions;
        ReadGenes = readGenes;
        StoppedNaturally = stoppedNaturally;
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
