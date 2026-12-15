using Morphogenesis.Core.Evolution;
using Morphogenesis.Core.Genetics;
using Morphogenesis.Core.Geometry;
using Morphogenesis.Core.Simulations;
using Xunit;

namespace Morphogenesis.Tests;

public class SimulationTests
{
    private static Genome ChainGenome(int length)
    {
        var genome = new Genome { Name = "chain" };
        for (int i = 0; i < length; i++)
        {
            genome.Genes.Add(new Gene(new Vec3(1, 0, 0), 0, 1));
        }
        return genome;
    }

    [Fact]
    public void RootCellAloneStopsAfterFirstDivision()
    {
        var genome = new Genome();
        genome.Genes.Add(new Gene(new Vec3(1, 0, 0), 0, 0));
        var result = new Simulation().Run(genome, SimulationOptions.Default);
        Assert.Equal(2, result.Cells.Count);
        Assert.Equal(1, result.Cells[1].BirthCycle);
        Assert.True(result.StoppedNaturally);
    }

    [Fact]
    public void ChainGenomeGrowsOneCellPerCycle()
    {
        Genome genome = ChainGenome(10);
        var result = new Simulation().Run(genome, new SimulationOptions { MaxCycles = 5, MaxCells = 8192 });
        Assert.Equal(6, result.Cells.Count);
        for (int i = 1; i < result.Cells.Count; i++)
        {
            Assert.Equal(i, result.Cells[i].Position.X);
            Assert.Equal(0, result.Cells[i].Position.Y);
            Assert.Equal(0, result.Cells[i].Position.Z);
        }
    }

    [Fact]
    public void SameGenomeProducesSameCluster()
    {
        Genome genome = ChainGenome(8);
        genome.Genes[2].Divisions = 2;
        var first = new Simulation().Run(genome, SimulationOptions.Default);
        var second = new Simulation().Run(genome, SimulationOptions.Default);
        Assert.Equal(first.Cells.Count, second.Cells.Count);
        for (int i = 0; i < first.Cells.Count; i++)
        {
            Assert.Equal(first.Cells[i].Position.X, second.Cells[i].Position.X, 12);
            Assert.Equal(first.Cells[i].Position.Y, second.Cells[i].Position.Y, 12);
            Assert.Equal(first.Cells[i].Position.Z, second.Cells[i].Position.Z, 12);
        }
    }

    [Fact]
    public void CellLimitIsEnforced()
    {
        Genome genome = ChainGenome(2);
        genome.Genes[0].Divisions = 2;
        genome.Genes[1].Divisions = 2;
        var result = new Simulation().Run(genome, new SimulationOptions { MaxCycles = 20, MaxCells = 5 });
        Assert.True(result.Cells.Count <= 5);
        Assert.True(result.HitCellLimit);
    }

    [Fact]
    public void ZeroDirectionFallsBackToUnitX()
    {
        var genome = new Genome();
        genome.Genes.Add(new Gene(new Vec3(0, 0, 0), 0, 1));
        var result = new Simulation().Run(genome, SimulationOptions.Default);
        Assert.Equal(1, result.Cells[1].Position.X);
    }

    [Fact]
    public void GeneReadTrackingReportsUnexpressedGenes()
    {
        var genome = new Genome { Name = "chain" };
        for (int i = 0; i < 10; i++)
        {
            genome.Genes.Add(new Gene(new Vec3(1, 0, 0), i + 1, 1));
        }
        var result = new Simulation().Run(genome, new SimulationOptions { MaxCycles = 5, MaxCells = 8192 });

        Assert.Equal(5, result.ExpressedGenes);
        for (int i = 0; i < result.ReadGenes.Length; i++)
        {
            Assert.Equal(i < 5, result.ReadGenes[i]);
        }
    }

    [Fact]
    public void RunawayDevelopmentIsReported()
    {
        var looping = new Genome { Name = "loop" };
        looping.Genes.Add(new Gene(new Vec3(1, 0, 0), 0, 1));
        var result = new Simulation().Run(looping, new SimulationOptions { MaxCycles = 12, MaxCells = 8192 });

        Assert.False(result.StoppedNaturally);
        Assert.False(result.HitCellLimit);
        Assert.Equal(12, result.CyclesRun);
    }

    [Fact]
    public void CollisionCancelsDivisionAndStopsFutureDivisions()
    {
        var genome = new Genome { Name = "collide" };
        genome.Genes.Add(new Gene(new Vec3(1, 0, 0), 1, 1));
        genome.Genes.Add(new Gene(new Vec3(-1, 0, 0), 0, 1));
        var result = new Simulation().Run(genome, new SimulationOptions { MaxCycles = 10, MaxCells = 8192 });

        Assert.Equal(2, result.Cells.Count);
        Assert.Equal(0, result.Cells[1].Energy);
        Assert.Equal(1, result.BlockedDivisions);
    }

    [Fact]
    public void NoTwoCellsShareTheSamePosition()
    {
        var genome = new Genome { Name = "star" };
        genome.Genes.Add(new Gene(new Vec3(1, 0, 0), 1, 5));
        genome.Genes.Add(new Gene(new Vec3(1, 0, 0), 1, 3));
        genome.Genes.Add(new Gene(new Vec3(0, 1, 0), 2, 3));
        genome.Genes.Add(new Gene(new Vec3(0, -1, 0), 3, 3));
        genome.Genes.Add(new Gene(new Vec3(0, 0, 1), 4, 3));
        genome.Genes.Add(new Gene(new Vec3(0, 0, -1), 5, 3));
        var result = new Simulation().Run(genome, new SimulationOptions { MaxCycles = 12, MaxCells = 8192 });

        Assert.True(result.Cells.Count > 10, $"expected a developed organism, got {result.Cells.Count} cells");
        for (int i = 0; i < result.Cells.Count; i++)
        {
            for (int j = i + 1; j < result.Cells.Count; j++)
            {
                double distance = Vec3.Distance(result.Cells[i].Position, result.Cells[j].Position);
                Assert.True(distance >= 0.5, $"cells {i} and {j} overlap (distance {distance})");
            }
        }
    }
}
