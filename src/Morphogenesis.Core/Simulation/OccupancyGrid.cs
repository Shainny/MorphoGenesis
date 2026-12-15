using Morphogenesis.Core.Geometry;

namespace Morphogenesis.Core.Simulations;

/// <summary>
/// Spatial hash grid tracking occupied cell positions so that a division can
/// be rejected when its target position already hosts another cell.
///
/// Two cells are considered in collision when they are closer than half the
/// cell spacing (a threshold tolerant to floating point rounding: divisions
/// reach positions at exactly one spacing, or more, from their parent).
/// Lookup cost is constant: only the 3x3x3 bucket neighborhood is scanned.
/// </summary>
internal sealed class OccupancyGrid
{
    private const double CollisionRadiusRatio = 0.5;

    private readonly double _spacing;

    private readonly double _minDistanceSquared;

    private readonly Dictionary<(int X, int Y, int Z), List<Vec3>> _buckets = new Dictionary<(int X, int Y, int Z), List<Vec3>>();

    public OccupancyGrid(double spacing)
    {
        _spacing = spacing;
        double minDistance = spacing * CollisionRadiusRatio;
        _minDistanceSquared = minDistance * minDistance;
    }

    public void Add(Vec3 position)
    {
        (int X, int Y, int Z) key = Bucket(position);
        if (!_buckets.TryGetValue(key, out List<Vec3>? bucket))
        {
            bucket = new List<Vec3>();
            _buckets[key] = bucket;
        }
        bucket.Add(position);
    }

    public bool IsOccupied(Vec3 position)
    {
        (int X, int Y, int Z) center = Bucket(position);
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!_buckets.TryGetValue((center.X + dx, center.Y + dy, center.Z + dz), out List<Vec3>? bucket))
                    {
                        continue;
                    }
                    foreach (Vec3 point in bucket)
                    {
                        if (Vec3.DistanceSquared(point, position) < _minDistanceSquared)
                        {
                            return true;
                        }
                    }
                }
            }
        }
        return false;
    }

    private (int X, int Y, int Z) Bucket(Vec3 position)
    {
        return (
            (int)Math.Floor(position.X / _spacing),
            (int)Math.Floor(position.Y / _spacing),
            (int)Math.Floor(position.Z / _spacing));
    }
}
