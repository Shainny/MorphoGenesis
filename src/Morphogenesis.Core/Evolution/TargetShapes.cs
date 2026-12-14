using Morphogenesis.Core.Geometry;

namespace Morphogenesis.Core.Evolution;

/// <summary>
/// A target shape sampled as a deterministic point cloud. Fitness compares
/// the grown cell cluster to this cloud.
/// </summary>
public interface ITargetShape
{
    string Name { get; }

    List<Vec3> SamplePoints(int count);
}

public static class TargetShapes
{
    public static ITargetShape Sphere(double radius) => new SphereShape(radius);

    public static ITargetShape Box(double size) => new BoxShape(size);

    public static ITargetShape Cylinder(double radius, double height) => new CylinderShape(radius, height);

    public static ITargetShape FromName(string name, double size)
    {
        switch (name.ToLowerInvariant())
        {
            case "sphere":
                return Sphere(size);
            case "box":
            case "cube":
                return Box(size);
            case "cylinder":
                return Cylinder(size, size);
            default:
                throw new ArgumentException($"Unknown target shape '{name}'.");
        }
    }

    /// <summary>
    /// Even sampling of a sphere surface using the golden spiral: no RNG, so
    /// the target cloud is identical for every individual and every run.
    /// </summary>
    private sealed class SphereShape : ITargetShape
    {
        private readonly double _radius;

        public SphereShape(double radius)
        {
            _radius = radius;
        }

        public string Name => "sphere";

        public List<Vec3> SamplePoints(int count)
        {
            var points = new List<Vec3>(count);
            const double goldenAngle = Math.PI * (3.0 - Math.Sqrt(5.0));
            for (int i = 0; i < count; i++)
            {
                double y = count == 1 ? 0.0 : 1.0 - (2.0 * i) / (count - 1);
                double radiusAtY = Math.Sqrt(Math.Max(0.0, 1.0 - y * y));
                double theta = goldenAngle * i;
                points.Add(new Vec3(
                    Math.Cos(theta) * radiusAtY * _radius,
                    y * _radius,
                    Math.Sin(theta) * radiusAtY * _radius));
            }
            return points;
        }
    }

    /// <summary>
    /// Stratified sampling of a cube surface, deterministic via a seeded RNG.
    /// </summary>
    private sealed class BoxShape : ITargetShape
    {
        private readonly double _size;

        public BoxShape(double size)
        {
            _size = size;
        }

        public string Name => "box";

        public List<Vec3> SamplePoints(int count)
        {
            var random = new Random(12345);
            var points = new List<Vec3>(count);
            double half = _size / 2.0;
            for (int i = 0; i < count; i++)
            {
                int face = i % 6;
                double u = (random.NextDouble() - 0.5) * _size;
                double v = (random.NextDouble() - 0.5) * _size;
                switch (face)
                {
                    case 0:
                        points.Add(new Vec3(u, v, half));
                        break;
                    case 1:
                        points.Add(new Vec3(u, v, -half));
                        break;
                    case 2:
                        points.Add(new Vec3(u, half, v));
                        break;
                    case 3:
                        points.Add(new Vec3(u, -half, v));
                        break;
                    case 4:
                        points.Add(new Vec3(half, u, v));
                        break;
                    default:
                        points.Add(new Vec3(-half, u, v));
                        break;
                }
            }
            return points;
        }
    }

    /// <summary>
    /// Deterministic sampling of a cylinder lateral surface.
    /// </summary>
    private sealed class CylinderShape : ITargetShape
    {
        private readonly double _radius;

        private readonly double _height;

        public CylinderShape(double radius, double height)
        {
            _radius = radius;
            _height = height;
        }

        public string Name => "cylinder";

        public List<Vec3> SamplePoints(int count)
        {
            var points = new List<Vec3>(count);
            const double goldenAngle = Math.PI * (3.0 - Math.Sqrt(5.0));
            for (int i = 0; i < count; i++)
            {
                double t = count == 1 ? 0.5 : (double)i / (count - 1);
                double y = (t - 0.5) * _height;
                double theta = goldenAngle * i;
                points.Add(new Vec3(Math.Cos(theta) * _radius, y, Math.Sin(theta) * _radius));
            }
            return points;
        }
    }
}
