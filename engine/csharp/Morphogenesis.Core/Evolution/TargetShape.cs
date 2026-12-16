using Morphogenesis.Core.Geometry;

namespace Morphogenesis.Core.Evolution;

/// <summary>Raised when a target shape JSON cannot be parsed.</summary>
public sealed class InvalidTargetException : Exception
{
    public InvalidTargetException(string message) : base(message)
    {
    }
}

/// <summary>
/// A target shape given as an explicit point cloud (morphogenesis.target v1
/// JSON). Fitness compares the grown cell cluster with these points. Sample
/// files are normalized to [-1, 1]; use <see cref="Scaled"/> to grow the
/// organism at a comfortable size.
/// </summary>
public sealed class TargetShape
{
    private readonly string _name;

    private readonly List<Vec3> _points;

    public TargetShape(string? name, IReadOnlyList<Vec3> points)
    {
        if (points == null)
        {
            throw new ArgumentNullException(nameof(points));
        }
        if (points.Count == 0)
        {
            throw new ArgumentException("A target shape needs at least one point.");
        }
        _name = string.IsNullOrWhiteSpace(name) ? "custom" : name;
        _points = new List<Vec3>(points);
    }

    public string Name => _name;

    public IReadOnlyList<Vec3> Points => _points;

    /// <summary>
    /// Rescales the target: every point is multiplied by the scale.
    /// </summary>
    public TargetShape Scaled(double scale)
    {
        if (!double.IsFinite(scale) || scale <= 0.0)
        {
            throw new ArgumentException("Scale must be a positive finite number.");
        }
        var points = new List<Vec3>(_points.Count);
        foreach (Vec3 point in _points)
        {
            points.Add(point * scale);
        }
        return new TargetShape(_name, points);
    }
}
