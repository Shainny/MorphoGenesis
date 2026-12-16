/*
 * Regenerates the evolved example genomes shipped in samples/genomes/:
 *   node scripts/evolve-samples.mjs
 * Adjust the options below for longer, better evolutions.
 */
import { createRequire } from 'module';
import { readFileSync, writeFileSync } from 'fs';
import { fileURLToPath } from 'url';
import { dirname, join } from 'path';

const require = createRequire(import.meta.url);
const root = join(dirname(fileURLToPath(import.meta.url)), '..');
require(join(root, 'engine/js/morpho.js'));
require(join(root, 'engine/js/genome.js'));
require(join(root, 'engine/js/simulation.js'));
require(join(root, 'engine/js/fitness.js'));
require(join(root, 'engine/js/ga.js'));

const Morpho = globalThis.Morpho;

/*
 * Loads a normalized target cloud from samples/targets/ and grows it at the
 * given scale (normalized [-1, 1] files, scale applied on top).
 */
function loadTarget(name, scale) {
    const file = JSON.parse(readFileSync(join(root, 'samples/targets', `${name}.json`), 'utf8'));
    return Morpho.TargetShapes.scaled(
        Morpho.TargetShapes.fromPoints(file.name || name, file.points), scale);
}

const jobs = [
    {
        file: 'sphere-evolved.json',
        target: loadTarget('sphere', 3),
        options: {
            genomeLength: 24, populationSize: 80, generations: 400,
            maxCycles: 48, maxCells: 600, maxDivisions: 6, seed: 1234
        }
    },
    {
        file: 'box-evolved.json',
        target: loadTarget('box', 5),
        options: {
            genomeLength: 24, populationSize: 80, generations: 400,
            maxCycles: 48, maxCells: 600, maxDivisions: 6, seed: 4321
        }
    }
];

for (const job of jobs) {
    console.log('Evolving', job.file, '...');
    const runner = Morpho.evolve(job.target, job.options);
    console.log('  fitness', runner.history[0].toFixed(4), '->', runner.best().fitness.toFixed(4));
    writeFileSync(
        join(root, 'samples/genomes', job.file),
        Morpho.Genome.toJson(runner.best().genome) + '\n');
}
console.log('Samples written to samples/genomes/.');
