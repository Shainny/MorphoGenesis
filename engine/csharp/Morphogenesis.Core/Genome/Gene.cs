using Morphogenesis.Core.Geometry;

namespace Morphogenesis.Core.Genetics;

/// <summary>
/// A single gene of a genome. It encodes how the cell reading it divides:
/// the direction of the division, the genome index where the child cell
/// starts reading, and how many divisions the child cell may perform.
/// </summary>
public sealed class Gene
{
    public Vec3 Direction { get; set; } = Vec3.UnitX;

    public int StartIndex { get; set; }

    public int Divisions { get; set; } = 1;

    public Gene()
    {
    }

    public Gene(Vec3 direction, int startIndex, int divisions)
    {
        Direction = direction;
        StartIndex = startIndex;
        Divisions = divisions;
    }

    public Gene Clone() => new Gene(Direction, StartIndex, Divisions);
}
