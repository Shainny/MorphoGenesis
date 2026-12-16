/*
 * Single source of truth for the sample target shapes.
 *
 *   node scripts/generate-targets.mjs
 *       Regenerates the base targets in samples/targets/ (normalized:
 *       every coordinate stays in [-1, 1]), their manifest.json and the
 *       viewer/js/targets.js embedded fallback (used by the viewer when
 *       fetch() is unavailable, e.g. from file://).
 *
 *   node scripts/generate-targets.mjs --normalize <file.json> [--out <file>]
 *       Normalizes a user-written target JSON: rescales every point so the
 *       largest absolute coordinate becomes exactly 1.
 *
 *   node scripts/generate-targets.mjs --refine <file.json> --count <n>
 *                                      [--out <file>] [--open]
 *       Extrapolates the points of a target JSON: the points are treated as
 *       ordered vertices and resampled into <n> evenly spaced points along
 *       the polyline (closed loop by default, open path with --open).
 *
 * The generated target files follow the morphogenesis.target v1 format:
 *   { "format": "morphogenesis.target", "version": 1, "name": "...",
 *     "points": [[x, y, z], ...] }
 *
 * Scripts pre-build test files only: the engines and the viewer never call
 * this script, they consume its JSON output (or the embedded fallback).
 */
import { createRequire } from 'module';
import { readFileSync, writeFileSync, mkdirSync } from 'fs';
import { fileURLToPath } from 'url';
import { dirname, join, resolve } from 'path';

const require = createRequire(import.meta.url);
const root = join(dirname(fileURLToPath(import.meta.url)), '..');
/* The engine scripts attach Morpho to the shared global (browser + Node). */
require(join(root, 'engine/js/morpho.js'));
require(join(root, 'engine/js/fitness.js'));
const Morpho = globalThis.Morpho;

const TARGETS_DIR = join(root, 'samples/targets');
const FALLBACK_FILE = join(root, 'viewer/js/targets.js');
const TARGET_POINTS = 120;

/*
 * Base targets, generated with the JS engine samplers (the faithful mirror
 * of the C# ones) so the shipped files match what the parametric shapes
 * produce. Sizes are chosen so every coordinate stays in [-1, 1].
 */
const BASE_TARGETS = [
    { name: 'sphere', label: 'Sphere (surface)', build: () => Morpho.TargetShapes.sphere(1).samplePoints(TARGET_POINTS) },
    { name: 'box', label: 'Box (surface)', build: () => Morpho.TargetShapes.box(2).samplePoints(TARGET_POINTS) },
    { name: 'cylinder', label: 'Cylinder (lateral surface)', build: () => Morpho.TargetShapes.cylinder(1, 2).samplePoints(TARGET_POINTS) }
];

function distance(a, b) {
    const dx = a.x - b.x;
    const dy = a.y - b.y;
    const dz = a.z - b.z;
    return Math.sqrt(dx * dx + dy * dy + dz * dz);
}

function round4(value) {
    return Math.round(value * 10000) / 10000;
}

function toTriples(points) {
    return points.map((p) => [round4(p.x), round4(p.y), round4(p.z)]);
}

function readTarget(file) {
    const object = JSON.parse(readFileSync(file, 'utf8'));
    if (!Array.isArray(object.points) || object.points.length === 0) {
        throw new Error(`${file} has no "points" array; expected a morphogenesis.target v1 JSON.`);
    }
    return object;
}

function writeTarget(file, object) {
    /* One [x, y, z] point per line keeps the file human-editable. */
    const pointLines = object.points.map((p) => `        [${p.map((c) => JSON.stringify(c)).join(', ')}]`);
    const content = `{
    "format": "morphogenesis.target",
    "version": 1,
    "name": ${JSON.stringify(object.name || 'custom')},
    "points": [
${pointLines.join(',\n')}
    ]
}`;
    writeFileSync(file, `${content}\n`);
    console.log(`Wrote ${file} (${object.points.length} points).`);
}

/* Rescale so the largest absolute coordinate becomes exactly 1. */
function normalizePoints(points) {
    let max = 0;
    for (const p of points) {
        max = Math.max(max, Math.abs(p.x), Math.abs(p.y), Math.abs(p.z));
    }
    if (max === 0) {
        throw new Error('Cannot normalize a shape where every coordinate is 0.');
    }
    return points.map((p) => Morpho.Vec3.scale(p, 1 / max));
}

/*
 * Resample <count> evenly spaced points along the polyline through the
 * ordered vertices (chord-length parameterization).
 */
function refinePoints(points, count, closed) {
    if (points.length < 2) {
        throw new Error('Refining needs at least 2 points.');
    }
    const seq = closed ? points.concat([points[0]]) : points;
    const lengths = [];
    let total = 0;
    for (let i = 0; i < seq.length - 1; i++) {
        const d = distance(seq[i], seq[i + 1]);
        lengths.push(d);
        total += d;
    }
    const result = [];
    let segment = 0;
    let covered = 0;
    for (let k = 0; k < count; k++) {
        const target = (total * k) / count;
        while (segment < lengths.length - 1 && covered + lengths[segment] < target) {
            covered += lengths[segment];
            segment += 1;
        }
        const t = lengths[segment] === 0 ? 0 : (target - covered) / lengths[segment];
        const a = seq[segment];
        const b = seq[segment + 1];
        result.push({
            x: a.x + (b.x - a.x) * t,
            y: a.y + (b.y - a.y) * t,
            z: a.z + (b.z - a.z) * t
        });
    }
    return result;
}

function parseArgs(argv) {
    const args = { _: [] };
    for (let i = 0; i < argv.length; i++) {
        const arg = argv[i];
        if (arg === '--normalize' || arg === '--refine' || arg === '--out') {
            args[arg.slice(2)] = argv[++i];
        } else if (arg === '--count') {
            args.count = parseInt(argv[++i], 10);
        } else if (arg === '--open') {
            args.open = true;
        } else {
            args._.push(arg);
        }
    }
    return args;
}

const args = parseArgs(process.argv.slice(2));

if (args.normalize) {
    const input = resolve(args.normalize);
    const object = readTarget(input);
    const points = normalizePoints(object.points.map((p) =>
        Array.isArray(p) ? Morpho.Vec3.create(p[0], p[1], p[2]) : p
    ));
    writeTarget(args.out ? resolve(args.out) : input, { name: object.name, points: toTriples(points) });
} else if (args.refine) {
    if (!Number.isFinite(args.count) || args.count < 2) {
        throw new Error('--refine needs a --count of at least 2 points.');
    }
    const input = resolve(args.refine);
    const object = readTarget(input);
    const points = refinePoints(object.points.map((p) =>
        Array.isArray(p) ? Morpho.Vec3.create(p[0], p[1], p[2]) : p
    ), args.count, !args.open);
    writeTarget(args.out ? resolve(args.out) : input, { name: object.name, points: toTriples(points) });
} else {
    mkdirSync(TARGETS_DIR, { recursive: true });
    const entries = [];
    for (const base of BASE_TARGETS) {
        const points = toTriples(base.build());
        writeTarget(join(TARGETS_DIR, `${base.name}.json`), { name: base.name, points });
        entries.push({ name: base.name, label: base.label, file: `${base.name}.json` });
    }
    const manifest = { targets: entries };
    writeFileSync(join(TARGETS_DIR, 'manifest.json'), `${JSON.stringify(manifest, null, 4)}\n`);
    console.log('Wrote samples/targets/manifest.json.');

    const fallbackEntries = entries.map((entry) => {
        const object = JSON.parse(readFileSync(join(TARGETS_DIR, entry.file), 'utf8'));
        return `        ${JSON.stringify(entry.name)}: {\n            label: ${JSON.stringify(entry.label)},\n            points: ${JSON.stringify(object.points)}\n        }`;
    }).join(',\n');
    const fallback = `/*
 * Generated by scripts/generate-targets.mjs from samples/targets/*.json - do not edit.
 * Embedded fallback of the sample target shapes, used by the viewer when
 * fetch() is unavailable (file://). Coordinates are normalized to [-1, 1];
 * the viewer applies the scale chosen in the Target section.
 */
(function (root) {
    'use strict';

    var Morpho = root.Morpho = root.Morpho || {};
    Morpho.TargetSamples = {
${fallbackEntries}
    };
})(typeof globalThis !== 'undefined' ? globalThis : this);
`;
    writeFileSync(FALLBACK_FILE, fallback);
    console.log(`Wrote viewer/js/targets.js with ${entries.length} targets.`);
}
