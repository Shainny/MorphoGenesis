namespace Morphogenesis.Core.Evolution;

/// <summary>
/// Parameters of the genetic algorithm used to search for genomes whose
/// development produces a target shape.
/// </summary>
public sealed class GaOptions
{
    /// <summary>Number of genes in every genome of the population.</summary>
    public int GenomeLength { get; set; } = 24;

    public int PopulationSize { get; set; } = 100;

    public int Generations { get; set; } = 150;

    /// <summary>Development depth allowed for each individual.</summary>
    public int MaxCycles { get; set; } = 48;

    /// <summary>Cell limit for each individual simulation.</summary>
    public int MaxCells { get; set; } = 600;

    /// <summary>Highest division count a mutated gene may assign to a child.</summary>
    public int MaxDivisions { get; set; } = 6;

    /// <summary>Probability that a given gene is mutated in a child.</summary>
    public double MutationRate { get; set; } = 0.2;

    /// <summary>Standard deviation of the Gaussian noise applied to directions.</summary>
    public double DirectionPerturbation { get; set; } = 0.4;

    public int EliteCount { get; set; } = 4;

    public int TournamentSize { get; set; } = 3;

    public int TargetPoints { get; set; } = 120;

    /// <summary>
    /// Weight of the collision-blocked divisions penalty in the fitness
    /// score. 0 disables the penalty.
    /// </summary>
    public double BlockedDivisionPenalty { get; set; } = 0.8;

    /// <summary>
    /// Weight of the unexpressed genes penalty (fraction of genes never read
    /// during the development). 0 disables the penalty.
    /// </summary>
    public double UnexpressedGenePenalty { get; set; } = 0.5;

    /// <summary>
    /// Flat penalty applied to genomes whose development never stops on its
    /// own (it runs until MaxCycles or the cell limit). 0 disables it.
    /// </summary>
    public double RunawayGrowthPenalty { get; set; } = 1.0;

    public int Seed { get; set; } = 1234;
}

/// <summary>
/// Result of an evolution run.
/// </summary>
public sealed class GaResult
{
    public Morphogenesis.Core.Genetics.Genome BestGenome { get; }

    public double BestFitness { get; }

    /// <summary>Best fitness of each generation, for progress plotting.</summary>
    public List<double> History { get; }

    public int GenerationsRun { get; }

    public GaResult(Morphogenesis.Core.Genetics.Genome bestGenome, double bestFitness, List<double> history, int generationsRun)
    {
        BestGenome = bestGenome;
        BestFitness = bestFitness;
        History = history;
        GenerationsRun = generationsRun;
    }
}
