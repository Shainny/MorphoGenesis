using Morphogenesis.Core.Geometry;

namespace Morphogenesis.Core.Evolution;

/// <summary>
/// Shape matching score. 0 means the cell cluster coincides exactly with the
/// target point cloud; larger is worse. The score is symmetric so that both
/// missing coverage and cells outside the shape are penalized:
///   score = mean(cell to nearest target) + mean(target to nearest cell)
/// </summary>
public static class Fitness
{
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
