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
    public void KeepsItsPointsAndName()
    {
        var shape = new TargetShape("my-shape", Triangle);

        Assert.Equal("my-shape", shape.Name);
        Assert.Equal(3, shape.Points.Count);
        Assert.Equal(Triangle[1], shape.Points[1]);
    }

    [Fact]
    public void DefaultsTheNameToCustom()
    {
        Assert.Equal("custom", new TargetShape(null, Triangle).Name);
        Assert.Equal("custom", new TargetShape("  ", Triangle).Name);
    }

    [Fact]
    public void ScaledMultipliesEveryPoint()
    {
        TargetShape shape = new TargetShape("unit", Triangle).Scaled(10.0);

        Assert.Equal(new Vec3(0, 0, 0), shape.Points[0]);
        Assert.Equal(new Vec3(10, 0, 0), shape.Points[1]);
        Assert.Equal(new Vec3(0, 0, 10), shape.Points[2]);
    }

    [Fact]
    public void ScaledKeepsTheNameAndLeavesTheOriginalUntouched()
    {
        var original = new TargetShape("unit", Triangle);
        TargetShape scaled = original.Scaled(5.0);

        Assert.Equal("unit", scaled.Name);
        Assert.Equal(Triangle[1], original.Points[1]);
        Assert.Equal(new Vec3(5, 0, 0), scaled.Points[1]);
    }

    [Fact]
    public void RejectsAnEmptyCloud()
    {
        Assert.Throws<ArgumentException>(() => new TargetShape("empty", Array.Empty<Vec3>()));
        Assert.Throws<ArgumentNullException>(() => new TargetShape("null", null!));
    }

    [Fact]
    public void ScaledRejectsNonPositiveScales()
    {
        var shape = new TargetShape("unit", Triangle);
        Assert.Throws<ArgumentException>(() => shape.Scaled(0.0));
        Assert.Throws<ArgumentException>(() => shape.Scaled(-2.0));
        Assert.Throws<ArgumentException>(() => shape.Scaled(double.NaN));
    }
}
