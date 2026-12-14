using Morphogenesis.Core.Evolution;
using Morphogenesis.Core.Genetics;
using Morphogenesis.Core.Simulations;
using Xunit;

namespace Morphogenesis.Tests;

public class GeneticAlgorithmTests
{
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
            TargetPoints = 60,
            Seed = 7
        };
        ITargetShape target = TargetShapes.Sphere(3.0);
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
            TargetPoints = 40,
            Seed = 99
        };
        GaResult first = new GeneticAlgorithm(TargetShapes.Sphere(2.0), options).Evolve();
        GaResult second = new GeneticAlgorithm(TargetShapes.Sphere(2.0), options).Evolve();
        Assert.Equal(first.BestFitness, second.BestFitness, 9);
    }

    private static double FitnessOfRandomIndividual(ITargetShape target, GaOptions options)
    {
        GaResult randomResult = new GeneticAlgorithm(target, options).Evolve(progress: (_, _) => true);
        Genome random = randomResult.BestGenome;
        SimulationResult development = new Simulation().Run(
            random,
            new SimulationOptions { MaxCycles = options.MaxCycles, MaxCells = options.MaxCells });
        return Fitness.Evaluate(development.Positions(), target.SamplePoints(options.TargetPoints));
    }
}
