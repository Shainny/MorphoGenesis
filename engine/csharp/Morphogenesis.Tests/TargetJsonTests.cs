using System.Text.Json;
using Morphogenesis.Core.Evolution;
using Morphogenesis.Core.Geometry;
using Xunit;

namespace Morphogenesis.Tests;

public class TargetJsonTests
{
    private const string SampleTarget = """
        {
            "format": "morphogenesis.target",
            "version": 1,
            "name": "line",
            "points": [
                [0, 0, 0],
                [1, 0, 0],
                [2, 0, 0]
            ]
        }
        """;

    [Fact]
    public void ParsesAPointCloudTarget()
    {
        TargetShape target = TargetJson.Parse(SampleTarget);

        Assert.Equal("line", target.Name);
        Assert.Equal(3, target.Points.Count);
        Assert.Equal(new Vec3(2, 0, 0), target.Points[2]);
    }

    [Fact]
    public void ParseIsTolerantOnMissingName()
    {
        TargetShape target = TargetJson.Parse("""{ "points": [[0, 0, 0]] }""");

        Assert.Equal("custom", target.Name);
    }

    [Fact]
    public void ParseRejectsMissingOrEmptyPoints()
    {
        Assert.Throws<InvalidTargetException>(() => TargetJson.Parse("""{ "name": "empty" }"""));
        Assert.Throws<InvalidTargetException>(() => TargetJson.Parse("""{ "points": [] }"""));
    }

    [Fact]
    public void ParseRejectsMalformedJson()
    {
        Assert.Throws<InvalidTargetException>(() => TargetJson.Parse("{ not json"));
        Assert.Throws<InvalidTargetException>(() => TargetJson.Parse("[]"));
        Assert.Throws<InvalidTargetException>(() => TargetJson.Parse("""{ "points": [[0, 0]] }"""));
        Assert.Throws<InvalidTargetException>(() => TargetJson.Parse("""{ "points": [[0, 0, "x"]] }"""));
    }

    [Fact]
    public void RoundTripsThroughSerialize()
    {
        TargetShape parsed = TargetJson.Parse(SampleTarget);
        TargetShape reparsed = TargetJson.Parse(TargetJson.Serialize(parsed));

        Assert.Equal(parsed.Name, reparsed.Name);
        Assert.Equal(parsed.Points, reparsed.Points);
        Assert.Contains("\"format\": \"morphogenesis.target\"", TargetJson.Serialize(parsed));
    }

    [Fact]
    public void LoadFileAndSaveFileRoundTrip()
    {
        string path = Path.Combine(Path.GetTempPath(), "morphogenesis-target-tests-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            TargetJson.SaveFile(TargetJson.Parse(SampleTarget), path);
            TargetShape loaded = TargetJson.LoadFile(path);

            Assert.Equal("line", loaded.Name);
            Assert.Equal(3, loaded.Points.Count);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
