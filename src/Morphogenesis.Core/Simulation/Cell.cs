using Morphogenesis.Core.Geometry;

namespace Morphogenesis.Core.Simulations;

/// <summary>
/// A living cell. It only knows where it is, which gene it will read next
/// (its program counter) and how many divisions it has left (its energy).
/// </summary>
public sealed class Cell
{
    public Vec3 Position { get; set; }

    public int ProgramCounter { get; set; }

    public int Energy { get; set; }

    /// <summary>
    /// Cycle at which this cell was created; the root cell is born at cycle 0.
    /// </summary>
    public int BirthCycle { get; set; }

    /// <summary>
    /// Index of the parent in the cell list, or -1 for the root cell.
    /// </summary>
    public int ParentIndex { get; set; } = -1;

    public Cell()
    {
    }

    public Cell(Vec3 position, int programCounter, int energy, int birthCycle, int parentIndex)
    {
        Position = position;
        ProgramCounter = programCounter;
        Energy = energy;
        BirthCycle = birthCycle;
        ParentIndex = parentIndex;
    }
}
