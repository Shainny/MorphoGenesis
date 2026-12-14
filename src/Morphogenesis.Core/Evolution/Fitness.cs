using Morphogenesis.Core.Geometry;
using Morphogenesis.Core.Simulations;

namespace Morphogenesis.Core.Evolution;

/// <summary>
/// Shape matching score. 0 means the cell cluster coincides exactly with the
/// target point cloud; larger is worse. The score is symmetric so that both
/// missing coverage and cells outside the shape are penalized:
///   score = mean(cell to nearest target) + mean(target to nearest cell)
///
/// When a full development is provided, divisions cancelled by the collision
/// rule add a penalty: genomes whose lineages are stopped early leave parts
/// of the genome unexpressed, so they are pushed out of the population.
///   score += penalty weight * blocked / (divisions + blocked)
/// The weight defaults to BlockedDivisionPenalty and can be overridden per
/// call or through GaOptions.BlockedDivisionPenalty for the GA.
/// </summary>
public static class Fitness
{
    public const double BlockedDivisionPenalty = 0.8;

    public static double Evaluate(IReadOnlyList<Vec3> cells, IReadOnlyList<Vec3> targetPoints)
    {
        if (cells == null || cells.Count == 0 || targetPoints == null || targetPoints.Count == 0)
        {
            return double.MaxValue;
        }
        double cellToTarget = MeanNearestDistance(cells, targetPoints);
        double targetToCell = MeanNearestDistance(targetPoints, cells);
        return cellToTarget + targetToCell;
    }

    public static double Evaluate(SimulationResult development, IReadOnlyList<Vec3> targetPoints)
    {
        return Evaluate(development, targetPoints, BlockedDivisionPenalty);
    }

    public static double Evaluate(
        SimulationResult development,
        IReadOnlyList<Vec3> targetPoints,
        double blockedDivisionPenalty)
    {
        if (development == null)
        {
            throw new ArgumentNullException(nameof(development));
        }
        double score = Evaluate(development.Positions(), targetPoints);
        int attempts = development.Cells.Count - 1 + development.BlockedDivisions;
        if (attempts > 0)
        {
            score += blockedDivisionPenalty * (double)development.BlockedDivisions / attempts;
        }
        return score;
    }

    private static double MeanNearestDistance(IReadOnlyList<Vec3> from, IReadOnlyList<Vec3> to)
    {
        double total = 0.0;
        for (int i = 0; i < from.Count; i++)
        {
            Vec3 point = from[i];
            double best = double.MaxValue;
            for (int j = 0; j < to.Count; j++)
            {
                double distance = Vec3.Distance(point, to[j]);
                if (distance < best)
                {
                    best = distance;
                }
            }
            total += best;
        }
        return total / from.Count;
    }
}
