using Morphogenesis.Core.Genetics;
using Morphogenesis.Core.Geometry;

namespace Morphogenesis.Core.Simulations;

/// <summary>
/// Deterministic development engine.
///
/// Each cycle, every living cell (in creation order) reads the gene at its
/// program counter and divides:
///   - the child is placed one cell spacing away, along the gene direction;
///   - the child inherits the start index and division count of the gene;
///   - the parent moves to the next gene and loses one unit of energy.
/// Cells without energy stop dividing. Children only act from the next cycle.
///
/// Collision rule: if the target position of a division already hosts (or
/// closely approaches) another cell, the division is cancelled and the
/// dividing cell loses all its remaining energy: it stops dividing for good.
/// Divisions are processed in creation order (order of appearance), and
/// children become obstacles as soon as they are created, so the whole
/// development stays deterministic.
///
/// The simulation stops when MaxCycles is reached, when no cell can divide,
/// or when the cell limit is hit. A development that ends because no cell
/// can divide anymore (before MaxCycles, without hitting the cell limit)
/// stopped naturally; one that runs until a bound is hit is considered
/// runaway. The result also reports which genes were read at least once.
/// </summary>
public sealed class Simulation
{
    public SimulationResult Run(Genome genome, SimulationOptions options)
    {
        if (genome == null)
        {
            throw new ArgumentNullException(nameof(genome));
        }
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }
        genome.Validate();

        var cells = new List<Cell> { new Cell(Geometry.Vec3.Zero, 0, 1, 0, -1) };
        var occupancy = new OccupancyGrid(genome.CellSpacing);
        occupancy.Add(cells[0].Position);
        var readGenes = new bool[genome.Count];
        bool hitCellLimit = false;
        int blockedDivisions = 0;
        int cycle;
        for (cycle = 0; cycle < options.MaxCycles; cycle++)
        {
            int count = cells.Count;
            bool anyDivision = false;
            for (int i = 0; i < count; i++)
            {
                Cell cell = cells[i];
                if (cell.Energy <= 0)
                {
                    continue;
                }
                if (cells.Count >= options.MaxCells)
                {
                    hitCellLimit = true;
                    break;
                }
                Gene gene = genome[cell.ProgramCounter];
                readGenes[cell.ProgramCounter] = true;
                Vec3 direction = gene.Direction;
                if (direction.LengthSquared < 1e-12)
                {
                    direction = Geometry.Vec3.UnitX;
                }
                else
                {
                    direction = direction.Normalized();
                }
                Vec3 childPosition = cell.Position + direction * genome.CellSpacing;
                if (occupancy.IsOccupied(childPosition))
                {
                    cell.Energy = 0;
                    blockedDivisions++;
                    continue;
                }
                occupancy.Add(childPosition);
                var child = new Cell(
                    childPosition,
                    gene.StartIndex,
                    gene.Divisions,
                    cycle + 1,
                    i);
                cells.Add(child);
                cell.ProgramCounter = genome.Wrap(cell.ProgramCounter + 1);
                cell.Energy -= 1;
                anyDivision = true;
            }
            if (!anyDivision)
            {
                break;
            }
        }
        return new SimulationResult(
            cells,
            cycle,
            hitCellLimit,
            blockedDivisions,
            readGenes,
            stoppedNaturally: !hitCellLimit && cycle < options.MaxCycles);
    }
}
