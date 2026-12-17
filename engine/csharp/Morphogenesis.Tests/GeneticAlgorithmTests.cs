using Morphogenesis.Core.Evolution;
using Morphogenesis.Core.Genetics;
using Morphogenesis.Core.Geometry;
using Morphogenesis.Core.Simulations;
using Xunit;

namespace Morphogenesis.Tests;

public class GeneticAlgorithmTests
{
    /*
     * Deterministic sphere sampling (golden spiral) for the test targets:
     * targets are plain point clouds, so the tests build their clouds inline
     * instead of relying on any built-in parametric shape.
     */
    private static List<Vec3> SphereCloud(double radius, int count)
    {
        var points = new List<Vec3>(count);
        double goldenAngle = Math.PI * (3.0 - Math.Sqrt(5.0));
        for (int i = 0; i < count; i++)
        {
            double y = count == 1 ? 0.0 : 1.0 - (2.0 * i) / (count - 1);
            double radiusAtY = Math.Sqrt(Math.Max(0.0, 1.0 - y * y));
            double theta = goldenAngle * i;
            points.Add(new Vec3(
                Math.Cos(theta) * radiusAtY * radius,
                y * radius,
                Math.Sin(theta) * radiusAtY * radius));
        }
        return points;
    }
    [Fact]
    public void EvolutionImprovesFitnessOnSphereTarget()
    {
        var options = new GaOptions
        {
            GenomeLength = 12,
            PopulationSize = 30,
            Generations = 40,
            MaxCycles = 24,
            MaxCells = 300,
            MaxDivisions = 4,
            Seed = 7
        };
        var target = new TargetShape("sphere", SphereCloud(3.0, 60));
        double initialFitness = FitnessOfRandomIndividual(target, options);
        GaResult result = new GeneticAlgorithm(target, options).Evolve();

        Assert.True(result.BestFitness < initialFitness,
            $"evolved fitness {result.BestFitness} should beat random {initialFitness}");
        Assert.Equal(options.Generations, result.History.Count);
        Assert.Equal(options.GenomeLength, result.BestGenome.Count);
    }

    [Fact]
    public void SameSeedGivesSameResult()
    {
        var options = new GaOptions
        {
            GenomeLength = 8,
            PopulationSize = 12,
            Generations = 10,
            MaxCycles = 16,
            MaxCells = 200,
            Seed = 99
        };
        GaResult first = new GeneticAlgorithm(new TargetShape("sphere", SphereCloud(2.0, 40)), options).Evolve();
        GaResult second = new GeneticAlgorithm(new TargetShape("sphere", SphereCloud(2.0, 40)), options).Evolve();
        Assert.Equal(first.BestFitness, second.BestFitness, 9);
    }

    [Fact]
    public void FitnessPenalizesBlockedDivisions()
    {
        var genome = new Genome { Name = "collide" };
        genome.Genes.Add(new Gene(new Vec3(1, 0, 0), 1, 1));
        genome.Genes.Add(new Gene(new Vec3(-1, 0, 0), 0, 1));
        SimulationResult development = new Simulation().Run(
            genome,
            new SimulationOptions { MaxCycles = 10, MaxCells = 8192 });
        var targetPoints = SphereCloud(2.0, 20);

        Assert.Equal(1, development.BlockedDivisions);
        double plain = Fitness.Evaluate(development.Positions(), targetPoints);

        double penalized = Fitness.Evaluate(development, targetPoints);
        Assert.Equal(plain + 0.4, penalized, 9);

        double weighted = Fitness.Evaluate(development, targetPoints, 2.0);
        Assert.Equal(plain + 1.0, weighted, 9);

        double disabled = Fitness.Evaluate(development, targetPoints, 0.0);
        Assert.Equal(plain, disabled, 9);
    }

    [Fact]
    public void FitnessPenalizesUnexpressedGenesAndRunawayGrowth()
    {
        var looping = new Genome { Name = "loop" };
        for (int i = 0; i < 5; i++)
        {
            looping.Genes.Add(new Gene(new Vec3(1, 0, 0), 0, 1));
        }
        SimulationResult development = new Simulation().Run(
            looping,
            new SimulationOptions { MaxCycles = 6, MaxCells = 8192 });
        var targetPoints = SphereCloud(2.0, 20);

        Assert.Equal(1, development.ExpressedGenes);
        Assert.False(development.StoppedNaturally);
        double shapeOnly = Fitness.Evaluate(development.Positions(), targetPoints);

        double full = Fitness.Evaluate(development, looping, targetPoints);
        Assert.Equal(shapeOnly + 0.5 * 4.0 / 5.0 + 1.0, full, 9);

        double withoutRunaway = Fitness.Evaluate(development, looping, targetPoints, 0.8, 0.5, 0.0);
        Assert.Equal(shapeOnly + 0.5 * 4.0 / 5.0, withoutRunaway, 9);
    }

    [Fact]
    public void CellBudgetAdaptsToTargetScale()
    {
        // A small target stays within the configured budget.
        var small = new GeneticAlgorithm(
            new TargetShape("sphere", SphereCloud(3.0, 60)),
            new GaOptions { MaxCells = 600 });
        Assert.Equal(600, small.EffectiveMaxCells);

        // A large target raises the budget to roughly 1.2 * 4*pi*R^2.
        var large = new GeneticAlgorithm(
            new TargetShape("sphere", SphereCloud(10.0, 120)),
            new GaOptions { MaxCells = 600 });
        Assert.Equal(1508, large.EffectiveMaxCells); // ceil(1.2 * 4*pi*100)
        Assert.True(large.EffectiveMaxCells > 600,
            "a scale-10 target needs more than the 600-cell floor");

        // The budget never exceeds the hard cap (memory safety).
        var huge = new GeneticAlgorithm(
            new TargetShape("sphere", SphereCloud(100.0, 120)),
            new GaOptions { MaxCells = 600 });
        Assert.Equal(32768, huge.EffectiveMaxCells);
    }

    private static double FitnessOfRandomIndividual(TargetShape target, GaOptions options)
    {
        GaResult randomResult = new GeneticAlgorithm(target, options).Evolve(progress: (_, _) => true);
        Genome random = randomResult.BestGenome;
        SimulationResult development = new Simulation().Run(
            random,
            new SimulationOptions { MaxCycles = options.MaxCycles, MaxCells = options.MaxCells });
        return Fitness.Evaluate(development, target.Points);
    }
}
