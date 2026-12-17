/*
 * Genetic algorithm over genomes - faithful port of
 * Morphogenesis.Core.Evolution.GeneticAlgorithm (C#).
 *
 * The runner exposes one-generation steps so the viewer can animate the
 * search without freezing the UI.
 */
(function (root) {
    'use strict';

    var Morpho = root.Morpho = root.Morpho || {};

    Morpho.GaOptions = function () {
        return {
            genomeLength: 24,
            populationSize: 100,
            generations: 150,
            maxCycles: 48,
            maxCells: 600,
            maxDivisions: 6,
            mutationRate: 0.2,
            directionPerturbation: 0.4,
            eliteCount: 4,
            tournamentSize: 3,
            blockedDivisionPenalty: 0.8,
            unexpressedGenePenalty: 0.5,
            runawayGrowthPenalty: 1.0,
            seed: 1234
        };
    };

    function randomUnitVector(rng) {
        for (; ;) {
            var v = {
                x: rng.next() * 2 - 1,
                y: rng.next() * 2 - 1,
                z: rng.next() * 2 - 1
            };
            var lengthSquared = Morpho.Vec3.lengthSquared(v);
            if (lengthSquared > 1e-6 && lengthSquared <= 1) {
                return Morpho.Vec3.normalize(v);
            }
        }
    }

    function randomGene(rng, options) {
        return new Morpho.Gene(
            randomUnitVector(rng),
            rng.range(options.genomeLength),
            rng.range(options.maxDivisions + 1));
    }

    function randomGenome(rng, options, name) {
        var genes = [];
        for (var i = 0; i < options.genomeLength; i++) {
            genes.push(randomGene(rng, options));
        }
        return new Morpho.Genome(name, 1.0, genes);
    }

    /*
     * The cell budget adapts to the target size, not the other way round:
     * a target of effective radius R (normalized clouds grown by the scale,
     * cell spacing 1 - the GA never mutates the spacing) needs roughly
     * 4*pi*R^2 cells to cover its surface, so the effective budget is the
     * configured maxCells floor raised to that estimate (capped for memory
     * safety). Without this, large-scaled targets cannot be covered:
     * developments never stop naturally and the fitness rewards sparse
     * branching shapes instead of compact ones (see issue #18).
     */
    var CELL_BUDGET_SLACK = 1.2;
    var HARD_CELL_BUDGET_CAP = 32768;

    function targetCellBudget(targetPoints, configuredMaxCells) {
        var radius = 0;
        for (var i = 0; i < targetPoints.length; i++) {
            radius = Math.max(radius, Morpho.Vec3.length(targetPoints[i]));
        }
        var estimate = Math.ceil(CELL_BUDGET_SLACK * 4 * Math.PI * radius * radius);
        return Math.min(Math.max(configuredMaxCells, estimate), HARD_CELL_BUDGET_CAP);
    }

    function develop(genome, options, maxCells) {
        return new Morpho.Simulation().run(genome, {
            maxCycles: options.maxCycles,
            maxCells: maxCells
        });
    }

    function makeIndividual(genome, fitness) {
        return { genome: genome, fitness: fitness };
    }

    /*
     * Evolution runner: call step() once per generation, read best() and
     * history at any time, and check done() to know when to stop.
     */
    Morpho.GaRunner = function (target, options) {
        var defaults = Morpho.GaOptions();
        options = options || defaults;
        for (var key in defaults) {
            if (defaults.hasOwnProperty(key) && options[key] === undefined) {
                options[key] = defaults[key];
            }
        }
        var rng = new Morpho.Rng(options.seed);
        var targetPoints = target.points;
        var cellBudget = targetCellBudget(targetPoints, options.maxCells);
        var population = [];
        var history = [];
        var generation = 0;
        var i;

        for (i = 0; i < options.populationSize; i++) {
            population.push(makeIndividual(randomGenome(rng, options, 'evolved-' + target.name), Infinity));
        }
        evaluateAll();

        function evaluateAll() {
            for (var j = 0; j < population.length; j++) {
                var development = develop(population[j].genome, options, cellBudget);
                population[j].fitness = Morpho.Fitness.evaluateDevelopment(
                    development,
                    population[j].genome,
                    targetPoints,
                    {
                        blockedDivisionPenalty: options.blockedDivisionPenalty,
                        unexpressedGenePenalty: options.unexpressedGenePenalty,
                        runawayGrowthPenalty: options.runawayGrowthPenalty
                    });
            }
            population.sort(function (a, b) { return a.fitness - b.fitness; });
        }

        function tournament() {
            var best = population[rng.range(population.length)];
            for (var k = 1; k < options.tournamentSize; k++) {
                var candidate = population[rng.range(population.length)];
                if (candidate.fitness < best.fitness) {
                    best = candidate;
                }
            }
            return best;
        }

        function crossover(parentA, parentB) {
            var cut = rng.range(parentA.genome.genes.length + 1);
            var genes = [];
            for (var j = 0; j < parentA.genome.genes.length; j++) {
                var source = j < cut ? parentA.genome.genes[j] : parentB.genome.genes[j % parentB.genome.genes.length];
                genes.push(new Morpho.Gene(source.direction, source.startIndex, source.divisions));
            }
            return new Morpho.Genome(parentA.genome.name, parentA.genome.cellSpacing, genes);
        }

        function mutate(genome) {
            for (var j = 0; j < genome.genes.length; j++) {
                if (rng.next() >= options.mutationRate) {
                    continue;
                }
                var gene = genome.genes[j];
                var roll = rng.next();
                if (roll < 0.5) {
                    var perturbed = Morpho.Vec3.add(gene.direction, {
                        x: rng.gaussian(options.directionPerturbation),
                        y: rng.gaussian(options.directionPerturbation),
                        z: rng.gaussian(options.directionPerturbation)
                    });
                    gene.direction = Morpho.Vec3.lengthSquared(perturbed) < 1e-12
                        ? randomUnitVector(rng)
                        : Morpho.Vec3.normalize(perturbed);
                } else if (roll < 0.75) {
                    gene.startIndex = rng.range(options.genomeLength);
                } else {
                    gene.divisions = rng.range(options.maxDivisions + 1);
                }
            }
        }

        function step() {
            if (generation >= options.generations) {
                return false;
            }
            var next = [];
            for (var j = 0; j < options.eliteCount && j < population.length; j++) {
                next.push(makeIndividual(population[j].genome.clone(), population[j].fitness));
            }
            while (next.length < options.populationSize) {
                var child = crossover(tournament(), tournament());
                mutate(child);
                next.push(makeIndividual(child, Infinity));
            }
            population = next;
            evaluateAll();
            history.push(population[0].fitness);
            generation += 1;
            return true;
        }

        this.step = step;
        this.done = function () {
            return generation >= options.generations;
        };
        this.generation = function () {
            return generation;
        };
        this.totalGenerations = function () {
            return options.generations;
        };
        this.best = function () {
            return population[0];
        };
        /* Cell budget actually used (configured maxCells raised to what the
         * target scale requires); exposed for tests and the viewer. */
        this.maxCells = function () {
            return cellBudget;
        };
        this.history = history;
        this.targetPoints = targetPoints;
    };

    /*
     * One-shot synchronous evolution (used by tests and batch runs).
     */
    Morpho.evolve = function (target, options) {
        var runner = new Morpho.GaRunner(target, options);
        while (runner.step()) {
        }
        return runner;
    };
})(typeof globalThis !== 'undefined' ? globalThis : this);
