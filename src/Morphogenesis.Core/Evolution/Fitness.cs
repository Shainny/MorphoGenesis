using Morphogenesis.Core.Genetics;
using Morphogenesis.Core.Geometry;
using Morphogenesis.Core.Simulations;

namespace Morphogenesis.Core.Evolution;

/// <summary>
/// Shape matching score. 0 means the cell cluster coincides exactly with the
/// target point cloud; larger is worse. The score is symmetric so that both
/// missing coverage and cells outside the shape are penalized:
///   score = mean(cell to nearest target) + mean(target to nearest cell)
///
/// When a full development is provided, three penalties complete the shape
/// score (each weight is configurable, see GaOptions):
///   - collision-blocked divisions, rewarding genomes whose lineages are not
///     stopped early: score += blocked / (divisions + blocked);
///   - unexpressed genes (never read because of the start indexes),
///     rewarding compact genomes where every gene is useful:
///     score += unexpressed / geneCount;
///   - runaway growth: a development that never stops on its own (it runs
///     until MaxCycles or the cell limit) is sanctioned with a flat penalty,
///     while a development that stops naturally when all lineages are
///     exhausted is left untouched.
/// </summary>
public static class Fitness
{
    public const double BlockedDivisionPenalty = 0.8;

    public const double UnexpressedGenePenalty = 0.5;

    public const double RunawayGrowthPenalty = 1.0;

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
        return Evaluate(
            development,
            null,
            targetPoints,
            blockedDivisionPenalty,
            0.0,
            0.0);
    }

    public static double Evaluate(SimulationResult development, Genome genome, IReadOnlyList<Vec3> targetPoints)
    {
        return Evaluate(
            development,
            genome,
            targetPoints,
            BlockedDivisionPenalty,
            UnexpressedGenePenalty,
            RunawayGrowthPenalty);
    }

    public static double Evaluate(
        SimulationResult development,
        Genome? genome,
        IReadOnlyList<Vec3> targetPoints,
        double blockedDivisionPenalty,
        double unexpressedGenePenalty,
        double runawayGrowthPenalty)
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
        if (genome != null && genome.Count > 0)
        {
            int unexpressed = genome.Count - development.ExpressedGenes;
            score += unexpressedGenePenalty * (double)unexpressed / genome.Count;
        }
        if (!development.StoppedNaturally)
        {
            score += runawayGrowthPenalty;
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
