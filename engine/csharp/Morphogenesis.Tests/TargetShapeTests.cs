using Morphogenesis.Core.Evolution;
using Morphogenesis.Core.Geometry;
using Xunit;

namespace Morphogenesis.Tests;

public class TargetShapeTests
{
    private static readonly Vec3[] Triangle =
    {
        new(0, 0, 0),
        new(1, 0, 0),
        new(0, 0, 1)
    };

    [Fact]
    public void PointClusterKeepsItsPointsAndName()
    {
        ITargetShape shape = TargetShapes.FromPoints("my-shape", Triangle);

        Assert.Equal("my-shape", shape.Name);
        List<Vec3> points = shape.SamplePoints(123);
        Assert.Equal(3, points.Count);
        Assert.Equal(Triangle[1], points[1]);
    }

    [Fact]
    public void PointClusterIgnoresTheSampleCount()
    {
        ITargetShape shape = TargetShapes.FromPoints("cloud", Triangle);

        Assert.Equal(shape.SamplePoints(1), shape.SamplePoints(4000));
    }

    [Fact]
    public void ScaledMultipliesEverySampledPoint()
    {
        ITargetShape shape = TargetShapes.Scaled(TargetShapes.FromPoints("unit", Triangle), 10.0);

        List<Vec3> points = shape.SamplePoints(0);
        Assert.Equal(new Vec3(0, 0, 0), points[0]);
        Assert.Equal(new Vec3(10, 0, 0), points[1]);
        Assert.Equal(new Vec3(0, 0, 10), points[2]);
    }

    [Fact]
    public void ScaledKeepsTheInnerName()
    {
        ITargetShape shape = TargetShapes.Scaled(TargetShapes.Sphere(1.0), 5.0);

        Assert.Equal("sphere", shape.Name);
        Assert.All(shape.SamplePoints(12), point => Assert.Equal(5.0, point.Length, 6));
    }

    [Fact]
    public void FromPointsRejectsAnEmptyCloud()
    {
        Assert.Throws<ArgumentException>(() => TargetShapes.FromPoints("empty", Array.Empty<Vec3>()));
        Assert.Throws<ArgumentNullException>(() => TargetShapes.FromPoints("null", null!));
    }

    [Fact]
    public void ScaledRejectsNonPositiveScales()
    {
        ITargetShape inner = TargetShapes.FromPoints("unit", Triangle);
        Assert.Throws<ArgumentException>(() => TargetShapes.Scaled(inner, 0.0));
        Assert.Throws<ArgumentException>(() => TargetShapes.Scaled(inner, -2.0));
        Assert.Throws<ArgumentException>(() => TargetShapes.Scaled(inner, double.NaN));
    }
}
