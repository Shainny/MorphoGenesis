using Morphogenesis.Core.Genetics;
using Morphogenesis.Core.Geometry;
using Morphogenesis.Core.Simulations;

namespace Morphogenesis.Core.Evolution;

/// <summary>
/// Genetic algorithm over genomes. Individuals are judged by developing
/// their genome in the simulation and comparing the resulting cell cluster
/// with the target point cloud.
///
/// The search is a classic generational loop: elitism keeps the best
/// individuals, tournament selection picks parents, one point crossover
/// splices the gene arrays and per-gene mutation perturbs directions
/// (independent Gaussian noise on each axis), start indices and division
/// counts.
/// </summary>
public sealed class GeneticAlgorithm
{
    private readonly GaOptions _options;

    private readonly TargetShape _target;

    private readonly List<Vec3> _targetPoints;

    private readonly Random _random;

    public GeneticAlgorithm(TargetShape target, GaOptions options)
    {
        if (target == null)
        {
            throw new ArgumentNullException(nameof(target));
        }
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }
        _target = target;
        _options = options;
        _random = new Random(options.Seed);
        _targetPoints = new List<Vec3>(target.Points);
    }

    /// <summary>
    /// Runs a full evolution. The optional callback reports (generation,
    /// best fitness) after every generation and returning true stops early.
    /// </summary>
    public GaResult Evolve(Func<int, double, bool>? progress = null)
    {
        List<Individual> population = CreateInitialPopulation();
        Evaluate(population);
        population.Sort((a, b) => a.Fitness.CompareTo(b.Fitness));
        var history = new List<double>(_options.Generations);
        int generationsRun = 0;

        for (int generation = 0; generation < _options.Generations; generation++)
        {
            List<Individual> next = Elites(population);
            while (next.Count < _options.PopulationSize)
            {
                Individual parentA = Select(population);
                Individual parentB = Select(population);
                next.Add(Mutate(Crossover(parentA, parentB)));
            }
            population = next;
            Evaluate(population);
            population.Sort((a, b) => a.Fitness.CompareTo(b.Fitness));
            history.Add(population[0].Fitness);
            generationsRun = generation + 1;
            if (progress != null && progress(generation, population[0].Fitness))
            {
                break;
            }
        }

        return new GaResult(population[0].Genome.Clone(), population[0].Fitness, history, generationsRun);
    }

    private sealed class Individual
    {
        public Genome Genome;

        public double Fitness;

        public Individual(Genome genome, double fitness)
        {
            Genome = genome;
            Fitness = fitness;
        }
    }

    private List<Individual> CreateInitialPopulation()
    {
        var population = new List<Individual>(_options.PopulationSize);
        for (int i = 0; i < _options.PopulationSize; i++)
        {
            population.Add(new Individual(RandomGenome(), double.MaxValue));
        }
        return population;
    }

    private Genome RandomGenome()
    {
        var genome = new Genome
        {
            Name = $"evolved-{_target.Name}",
            Genes = new List<Gene>(_options.GenomeLength)
        };
        for (int i = 0; i < _options.GenomeLength; i++)
        {
            genome.Genes.Add(RandomGene());
        }
        return genome;
    }

    private Gene RandomGene()
    {
        return new Gene(RandomUnitVector(), _random.Next(_options.GenomeLength), _random.Next(_options.MaxDivisions + 1));
    }

    private Vec3 RandomUnitVector()
    {
        while (true)
        {
            double x = _random.NextDouble() * 2.0 - 1.0;
            double y = _random.NextDouble() * 2.0 - 1.0;
            double z = _random.NextDouble() * 2.0 - 1.0;
            var vector = new Vec3(x, y, z);
            double lengthSquared = vector.LengthSquared;
            if (lengthSquared > 1e-6 && lengthSquared <= 1.0)
            {
                return vector.Normalized();
            }
        }
    }

    /*
     * Individuals are evaluated in parallel: every development is fully
     * self-contained (its own Simulation, OccupancyGrid and result) and the
     * RNG is not used during evaluation, so the run stays deterministic.
     * Results are written per index, never shared.
     */
    private void Evaluate(List<Individual> population)
    {
        var options = new SimulationOptions
        {
            MaxCycles = _options.MaxCycles,
            MaxCells = _options.MaxCells
        };
        Parallel.For(0, population.Count, i =>
        {
            Individual individual = population[i];
            SimulationResult result = new Simulation().Run(individual.Genome, options);
            individual.Fitness = Fitness.Evaluate(
                result,
                individual.Genome,
                _targetPoints,
                _options.BlockedDivisionPenalty,
                _options.UnexpressedGenePenalty,
                _options.RunawayGrowthPenalty);
        });
    }

    private List<Individual> Elites(List<Individual> sortedPopulation)
    {
        int count = Math.Min(_options.EliteCount, sortedPopulation.Count);
        var elites = new List<Individual>(count);
        for (int i = 0; i < count; i++)
        {
            elites.Add(new Individual(sortedPopulation[i].Genome.Clone(), sortedPopulation[i].Fitness));
        }
        return elites;
    }

    private Individual Select(List<Individual> population)
    {
        Individual best = population[_random.Next(population.Count)];
        for (int i = 1; i < _options.TournamentSize; i++)
        {
            Individual candidate = population[_random.Next(population.Count)];
            if (candidate.Fitness < best.Fitness)
            {
                best = candidate;
            }
        }
        return best;
    }

    private Genome Crossover(Individual parentA, Individual parentB)
    {
        List<Gene> genesA = parentA.Genome.Genes;
        List<Gene> genesB = parentB.Genome.Genes;
        int cut = _random.Next(genesA.Count + 1);
        var child = new Genome
        {
            Name = parentA.Genome.Name,
            CellSpacing = parentA.Genome.CellSpacing,
            Genes = new List<Gene>(genesA.Count)
        };
        for (int i = 0; i < genesA.Count; i++)
        {
            child.Genes.Add((i < cut ? genesA[i] : genesB[i % genesB.Count]).Clone());
        }
        return child;
    }

    private Individual Mutate(Genome genome)
    {
        foreach (Gene gene in genome.Genes)
        {
            if (_random.NextDouble() >= _options.MutationRate)
            {
                continue;
            }
            double roll = _random.NextDouble();
            if (roll < 0.5)
            {
                Vec3 perturbed = gene.Direction + GaussianVector(_options.DirectionPerturbation);
                gene.Direction = perturbed.LengthSquared < 1e-12 ? RandomUnitVector() : perturbed.Normalized();
            }
            else if (roll < 0.75)
            {
                gene.StartIndex = _random.Next(_options.GenomeLength);
            }
            else
            {
                gene.Divisions = _random.Next(_options.MaxDivisions + 1);
            }
        }
        return new Individual(genome, double.MaxValue);
    }

    private Vec3 GaussianVector(double standardDeviation)
    {
        return new Vec3(
            Gaussian(standardDeviation),
            Gaussian(standardDeviation),
            Gaussian(standardDeviation));
    }

    private double Gaussian(double standardDeviation)
    {
        double u1 = 1.0 - _random.NextDouble();
        double u2 = 1.0 - _random.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2) * standardDeviation;
    }
}
