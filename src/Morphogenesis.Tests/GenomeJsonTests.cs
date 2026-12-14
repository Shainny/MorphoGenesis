using Morphogenesis.Core.Genetics;
using Morphogenesis.Core.Geometry;
using Xunit;

namespace Morphogenesis.Tests;

public class GenomeJsonTests
{
    [Fact]
    public void RoundTripPreservesGenes()
    {
        var genome = new Genome { Name = "test", CellSpacing = 0.5 };
        genome.Genes.Add(new Gene(new Vec3(1, 0, 0), 3, 2));
        genome.Genes.Add(new Gene(new Vec3(0, 1, 0), 0, 1));
        string json = GenomeJson.Serialize(genome);
        Genome loaded = GenomeJson.Deserialize(json);

        Assert.Equal("test", loaded.Name);
        Assert.Equal(0.5, loaded.CellSpacing, 12);
        Assert.Equal(2, loaded.Count);
        Assert.Equal(1, loaded[0].Direction.X, 12);
        Assert.Equal(3, loaded[0].StartIndex);
        Assert.Equal(2, loaded[0].Divisions);
        Assert.Equal(1, loaded[1].Direction.Y, 12);
    }

    [Fact]
    public void AcceptsHandWrittenTerseFormat()
    {
        const string json = """
            {
              "format": "morphogenesis.genome",
              "version": 1,
              "name": "handmade",
              "genes": [
                [1, 0, 0, 0, 1],
                { "direction": [0, 1, 0], "startIndex": 1, "divisions": 3 }
              ]
            }
            """;
        Genome genome = GenomeJson.Deserialize(json);
        Assert.Equal(2, genome.Count);
        Assert.Equal(0, genome[0].StartIndex);
        Assert.Equal(1, genome[0].Divisions);
    }

    [Fact]
    public void EmptyGenesAreRejected()
    {
        Assert.Throws<InvalidGenomeException>(() => GenomeJson.Deserialize("{ \"genes\": [] }"));
    }

    [Fact]
    public void NegativeDivisionsAreRejected()
    {
        const string json = "{ \"genes\": [ { \"direction\": [1,0,0], \"startIndex\": 0, \"divisions\": -1 } ] }";
        Assert.Throws<InvalidGenomeException>(() => GenomeJson.Deserialize(json));
    }

    [Fact]
    public void OutputIsHumanReadable()
    {
        var genome = new Genome { Name = "readable" };
        genome.Genes.Add(new Gene(new Vec3(1, 0, 0), 1, 2));
        string json = GenomeJson.Serialize(genome);
        Assert.Contains("\"direction\"", json);
        Assert.Contains("\"startIndex\"", json);
        Assert.Contains("\n", json);
    }
}
