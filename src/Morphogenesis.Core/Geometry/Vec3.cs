namespace Morphogenesis.Core.Geometry;

/// <summary>
/// Immutable 3D vector with the operations needed by the simulation.
/// </summary>
public readonly struct Vec3
{
    public double X { get; }
    public double Y { get; }
    public double Z { get; }

    public static readonly Vec3 Zero = new Vec3(0.0, 0.0, 0.0);
    public static readonly Vec3 UnitX = new Vec3(1.0, 0.0, 0.0);

    public Vec3(double x, double y, double z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    public double LengthSquared => X * X + Y * Y + Z * Z;

    public double Length => Math.Sqrt(LengthSquared);

    public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    public static Vec3 operator *(Vec3 a, double s) => new Vec3(a.X * s, a.Y * s, a.Z * s);

    public static double Distance(Vec3 a, Vec3 b)
    {
        return Math.Sqrt(DistanceSquared(a, b));
    }

    public static double DistanceSquared(Vec3 a, Vec3 b)
    {
        double dx = a.X - b.X;
        double dy = a.Y - b.Y;
        double dz = a.Z - b.Z;
        return dx * dx + dy * dy + dz * dz;
    }

    /// <summary>
    /// Returns the unit vector in the same direction, or the zero vector when the
    /// vector is degenerate. Callers decide what fallback to use.
    /// </summary>
    public Vec3 Normalized()
    {
        double length = Length;
        if (length < 1e-12)
        {
            return Zero;
        }
        return new Vec3(X / length, Y / length, Z / length);
    }
}
