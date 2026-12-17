/*
 * Engine tests for the JS port, runnable with plain Node:
 *   node engine/js/tests/engine.test.mjs
 * They mirror the xUnit suite of Morphogenesis.Tests (C#).
 */
import { createRequire } from 'module';

const require = createRequire(import.meta.url);
require('../morpho.js');
require('../genome.js');
require('../simulation.js');
require('../fitness.js');
require('../ga.js');

const Morpho = globalThis.Morpho;
const Vec3 = Morpho.Vec3;

/*
 * Local deterministic sphere sampler (golden spiral) for tests: targets are
 * plain point clouds, so the tests build their clouds inline instead of
 * relying on any built-in parametric shape.
 */
function sphereCloud(radius, count) {
    const points = [];
    const goldenAngle = Math.PI * (3 - Math.sqrt(5));
    for (let i = 0; i < count; i++) {
        const y = count === 1 ? 0 : 1 - (2 * i) / (count - 1);
        const radiusAtY = Math.sqrt(Math.max(0, 1 - y * y));
        const theta = goldenAngle * i;
        points.push(Vec3.create(
            Math.cos(theta) * radiusAtY * radius,
            y * radius,
            Math.sin(theta) * radiusAtY * radius));
    }
    return points;
}

let failures = 0;

function test(name, fn) {
    try {
        fn();
        console.log('PASS ' + name);
    } catch (error) {
        failures += 1;
        console.error('FAIL ' + name + ' -> ' + error.message);
    }
}

function assert(condition, message) {
    if (!condition) {
        throw new Error(message || 'assertion failed');
    }
}

function close(a, b, epsilon = 1e-9) {
    assert(Math.abs(a - b) < epsilon, `expected ${a} ~= ${b}`);
}

function chainGenome(length) {
    const genes = [];
    for (let i = 0; i < length; i++) {
        genes.push(new Morpho.Gene(Vec3.create(1, 0, 0), 0, 1));
    }
    return new Morpho.Genome('chain', 1, genes);
}

test('chain genome grows one cell per cycle', () => {
    const result = new Morpho.Simulation().run(chainGenome(10), { maxCycles: 5, maxCells: 8192 });
    assert(result.cells.length === 6, `expected 6 cells, got ${result.cells.length}`);
    close(result.cells[5].position.x, 5);
    close(result.cells[5].position.y, 0);
});

test('exhausted cells stop dividing', () => {
    const genome = new Morpho.Genome('stop', 1, [new Morpho.Gene(Vec3.create(1, 0, 0), 0, 0)]);
    const result = new Morpho.Simulation().run(genome, { maxCycles: 10, maxCells: 8192 });
    assert(result.cells.length === 2, `expected 2 cells, got ${result.cells.length}`);
    assert(result.stoppedNaturally === true, 'development should stop naturally');
});

test('gene reading is tracked and runaway development is reported', () => {
    const looping = new Morpho.Genome('loop', 1, [new Morpho.Gene(Vec3.create(1, 0, 0), 0, 1)]);
    const result = new Morpho.Simulation().run(looping, { maxCycles: 12, maxCells: 8192 });
    assert(result.stoppedNaturally === false, 'endless development should not stop naturally');
    assert(result.hitCellLimit === false, 'cell limit should not be hit');
    assert(result.cyclesRun === 12, `expected 12 cycles, got ${result.cyclesRun}`);
    assert(result.expressedGenes === 1, `expected 1 expressed gene, got ${result.expressedGenes}`);

    const chain = new Morpho.Genome('chain', 1, [
        new Morpho.Gene(Vec3.create(1, 0, 0), 1, 1),
        new Morpho.Gene(Vec3.create(1, 0, 0), 2, 1),
        new Morpho.Gene(Vec3.create(1, 0, 0), 2, 0)
    ]);
    const chainResult = new Morpho.Simulation().run(chain, { maxCycles: 5, maxCells: 8192 });
    assert(chainResult.expressedGenes === 3, `expected 3 expressed genes, got ${chainResult.expressedGenes}`);
    assert(chainResult.stoppedNaturally === true, 'chain should stop naturally');
});

test('fitness penalizes unexpressed genes and runaway growth', () => {
    const looping = new Morpho.Genome('loop', 1, [
        new Morpho.Gene(Vec3.create(1, 0, 0), 0, 1),
        new Morpho.Gene(Vec3.create(1, 0, 0), 0, 1),
        new Morpho.Gene(Vec3.create(1, 0, 0), 0, 1),
        new Morpho.Gene(Vec3.create(1, 0, 0), 0, 1),
        new Morpho.Gene(Vec3.create(1, 0, 0), 0, 1)
    ]);
    const development = new Morpho.Simulation().run(looping, { maxCycles: 6, maxCells: 8192 });
    const points = sphereCloud(2, 20);
    const positions = development.cells.map(function (cell) { return cell.position; });
    const shapeOnly = Morpho.Fitness.evaluate(positions, points);

    const full = Morpho.Fitness.evaluateDevelopment(development, looping, points);
    close(full, shapeOnly + 0.5 * 4 / 5 + 1.0, 1e-9);

    const withoutRunaway = Morpho.Fitness.evaluateDevelopment(development, looping, points, { runawayGrowthPenalty: 0.0 });
    close(withoutRunaway, shapeOnly + 0.5 * 4 / 5, 1e-9);
});

test('simulation is deterministic', () => {
    const genome = chainGenome(8);
    genome.genes[2].divisions = 2;
    const first = new Morpho.Simulation().run(genome, { maxCycles: 12, maxCells: 8192 });
    const second = new Morpho.Simulation().run(genome, { maxCycles: 12, maxCells: 8192 });
    assert(first.cells.length === second.cells.length, 'cell counts differ');
    for (let i = 0; i < first.cells.length; i++) {
        assert(Vec3.distance(first.cells[i].position, second.cells[i].position) < 1e-12, 'positions differ');
    }
});

test('cell limit is enforced', () => {
    const genome = new Morpho.Genome('blob', 1, [
        new Morpho.Gene(Vec3.create(1, 0, 0), 0, 2),
        new Morpho.Gene(Vec3.create(0, 1, 0), 0, 2)
    ]);
    const result = new Morpho.Simulation().run(genome, { maxCycles: 20, maxCells: 5 });
    assert(result.cells.length <= 5, `cell limit exceeded: ${result.cells.length}`);
    assert(result.hitCellLimit === true, 'hitCellLimit should be true');
});

test('collision cancels division and stops future divisions', () => {
    const genome = new Morpho.Genome('collide', 1, [
        new Morpho.Gene(Vec3.create(1, 0, 0), 1, 1),
        new Morpho.Gene(Vec3.create(-1, 0, 0), 0, 1)
    ]);
    const result = new Morpho.Simulation().run(genome, { maxCycles: 10, maxCells: 8192 });
    assert(result.cells.length === 2, `expected 2 cells, got ${result.cells.length}`);
    assert(result.cells[1].energy === 0, 'blocked cell should have lost all its energy');
    assert(result.blockedDivisions === 1, `expected 1 blocked division, got ${result.blockedDivisions}`);
});

test('no two cells share the same position', () => {
    const genome = new Morpho.Genome('star', 1, [
        new Morpho.Gene(Vec3.create(1, 0, 0), 1, 5),
        new Morpho.Gene(Vec3.create(1, 0, 0), 1, 3),
        new Morpho.Gene(Vec3.create(0, 1, 0), 2, 3),
        new Morpho.Gene(Vec3.create(0, -1, 0), 3, 3),
        new Morpho.Gene(Vec3.create(0, 0, 1), 4, 3),
        new Morpho.Gene(Vec3.create(0, 0, -1), 5, 3)
    ]);
    const result = new Morpho.Simulation().run(genome, { maxCycles: 12, maxCells: 8192 });
    assert(result.cells.length > 10, `expected a developed organism, got ${result.cells.length} cells`);
    for (let i = 0; i < result.cells.length; i++) {
        for (let j = i + 1; j < result.cells.length; j++) {
            const distance = Vec3.distance(result.cells[i].position, result.cells[j].position);
            assert(distance >= 0.5, `cells ${i} and ${j} overlap (distance ${distance})`);
        }
    }
});

test('genome JSON round trip preserves genes', () => {
    const genome = new Morpho.Genome('test', 0.5, [
        new Morpho.Gene(Vec3.create(1, 0, 0), 3, 2),
        new Morpho.Gene(Vec3.create(0, 1, 0), 0, 1)
    ]);
    const loaded = Morpho.Genome.fromJson(Morpho.Genome.toJson(genome));
    assert(loaded.name === 'test', 'name changed');
    close(loaded.cellSpacing, 0.5);
    assert(loaded.genes.length === 2, 'gene count changed');
    assert(loaded.genes[0].startIndex === 3, 'startIndex changed');
    assert(loaded.genes[0].divisions === 2, 'divisions changed');
    close(loaded.genes[1].direction.y, 1);
});

test('terse array gene format is accepted', () => {
    const genome = Morpho.Genome.fromJson({
        name: 'terse',
        genes: [[1, 0, 0, 0, 1], { direction: [0, 1, 0], startIndex: 1, divisions: 3 }]
    });
    assert(genome.genes.length === 2, 'gene count mismatch');
    assert(genome.genes[0].divisions === 1, 'terse divisions should default to 1');
    assert(genome.genes[1].divisions === 3, 'object divisions mismatch');
});

test('invalid genomes are rejected', () => {
    let rejected = false;
    try {
        Morpho.Genome.fromJson({ name: 'empty', genes: [] });
    } catch (error) {
        rejected = true;
    }
    assert(rejected, 'empty genome should be rejected');
});

test('sphere cloud points lie on the sphere', () => {
    const points = sphereCloud(3, 50);
    for (const point of points) {
        close(Vec3.length(point), 3, 1e-9);
    }
});

test('fitness is zero for identical clouds', () => {
    const points = sphereCloud(2, 20);
    close(Morpho.Fitness.evaluate(points, points), 0, 1e-12);
});

test('fitness penalizes collision-blocked divisions', () => {
    const genome = new Morpho.Genome('collide', 1, [
        new Morpho.Gene(Vec3.create(1, 0, 0), 1, 1),
        new Morpho.Gene(Vec3.create(-1, 0, 0), 0, 1)
    ]);
    const development = new Morpho.Simulation().run(genome, { maxCycles: 10, maxCells: 8192 });
    const points = sphereCloud(2, 20);
    const positions = development.cells.map(function (cell) { return cell.position; });
    const plain = Morpho.Fitness.evaluate(positions, points);
    assert(development.blockedDivisions === 1, 'expected 1 blocked division');

    const penalized = Morpho.Fitness.evaluate(positions, points, development.blockedDivisions);
    close(penalized, plain + 0.4, 1e-9);

    close(
        Morpho.Fitness.evaluate(positions, points, development.blockedDivisions, 2.0),
        plain + 1.0, 1e-9);

    close(
        Morpho.Fitness.evaluate(positions, points, development.blockedDivisions, 0.0),
        plain, 1e-9);
});

test('genetic algorithm improves fitness on a sphere target', () => {
    const options = {
        genomeLength: 12,
        populationSize: 30,
        generations: 40,
        maxCycles: 24,
        maxCells: 300,
        maxDivisions: 4,
        seed: 7
    };
    const runner = Morpho.evolve(Morpho.TargetShapes.fromPoints('sphere', sphereCloud(3, 60)), options);
    const first = runner.history[0];
    const last = runner.history[runner.history.length - 1];
    console.log(`     GA fitness: first=${first.toFixed(4)} last=${last.toFixed(4)}`);
    assert(last < first, `GA did not improve: ${first} -> ${last}`);
    assert(runner.best().genome.genes.length === options.genomeLength, 'genome length mismatch');
});

test('same seed gives same evolution', () => {
    const options = {
        genomeLength: 8, populationSize: 12, generations: 10,
        maxCycles: 16, maxCells: 200, seed: 99
    };
    const first = Morpho.evolve(Morpho.TargetShapes.fromPoints('sphere', sphereCloud(2, 40)), options);
    const second = Morpho.evolve(Morpho.TargetShapes.fromPoints('sphere', sphereCloud(2, 40)), options);
    close(first.best().fitness, second.best().fitness, 1e-9);
});

test('cell budget adapts to the target scale', () => {
    const small = Morpho.evolve(
        Morpho.TargetShapes.fromPoints('sphere', sphereCloud(3, 60)),
        { populationSize: 10, generations: 1, maxCells: 600, seed: 1 });
    assert(small.maxCells() === 600, 'small target should keep the configured budget');

    const large = Morpho.evolve(
        Morpho.TargetShapes.fromPoints('sphere', sphereCloud(10, 120)),
        { populationSize: 10, generations: 1, maxCells: 600, seed: 1 });
    assert(large.maxCells() === 1508, `expected ceil(1.2*4*pi*100) = 1508, got ${large.maxCells()}`);

    const huge = Morpho.evolve(
        Morpho.TargetShapes.fromPoints('sphere', sphereCloud(100, 120)),
        { populationSize: 10, generations: 1, maxCells: 600, seed: 1 });
    assert(huge.maxCells() === 32768, 'budget must stay under the hard cap');
});

test('fromPoints builds a target from JSON triples and objects', () => {
    const shape = Morpho.TargetShapes.fromPoints('my-line', [[0, 0, 0], [1, 0, 0], { x: 2, y: 0, z: 0 }]);
    assert(shape.name === 'my-line', 'name mismatch');
    const points = shape.points;
    assert(points.length === 3, `expected 3 points, got ${points.length}`);
    assert(points[2].x === 2 && points[2].y === 0 && points[2].z === 0, 'point not converted');
});

test('scaled multiplies every sampled point', () => {
    const unit = Morpho.TargetShapes.fromPoints('unit', [[1, 0, 0], [0, 0, 1]]);
    const scaled = Morpho.TargetShapes.scaled(unit, 10);
    assert(scaled.name === 'unit', 'scaled shape lost its name');
    const points = scaled.points;
    close(points[0].x, 10, 1e-9);
    close(points[1].z, 10, 1e-9);
});

test('fitness works against a scaled point-cloud target', () => {
    const shape = Morpho.TargetShapes.scaled(
        Morpho.TargetShapes.fromPoints('line', [[0, 0, 0], [1, 0, 0], [2, 0, 0]]), 10);
    const points = shape.points;
    const onTarget = [{ x: 0, y: 0, z: 0 }, { x: 10, y: 0, z: 0 }, { x: 20, y: 0, z: 0 }];
    const offTarget = [{ x: 0, y: 0, z: 0 }];
    const good = Morpho.Fitness.evaluate(onTarget, points, 0, 0.8);
    const bad = Morpho.Fitness.evaluate(offTarget, points, 0, 0.8);
    assert(good < bad, `expected on-target cluster to score better: ${good} vs ${bad}`);
});

console.log(failures === 0 ? '\nAll tests passed.' : `\n${failures} test(s) failed.`);
process.exit(failures === 0 ? 0 : 1);
