/*
 * Renders an animated GIF of a sample growing in the web viewer, e.g.:
 *   node scripts/render-gif.mjs
 *
 * The frame rendering mirrors viewer/js/viewer3d.js (orthographic projection,
 * depth-sorted discs, rainbow hue by birth cycle, depth lightness) but draws
 * into a raw pixel buffer instead of a canvas, so it runs in plain Node.
 * The GIF89a encoding (palette quantization + LZW) is implemented here too,
 * with a built-in LZW round-trip self-check.
 *
 * Output: docs/star-growth.gif (embedded in the root README). The animated
 * sample is samples/genomes/star.json.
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

const Morpho = globalThis.Morpho;

const SIZE = 480;
const SUPER = 2;
const GROWTH_CYCLES = 13;
const GROWTH_DELAY = 10;
const ROTATION_FRAMES = 44;
const ROTATION_DELAY = 6;
const YAW_STEP = 0.035;
const PITCH = 0.45;
const BACKGROUND = [16, 19, 25];

function clamp(value, min, max) {
    return Math.min(max, Math.max(min, value));
}

function hslToRgb(h, s, l) {
    h = (((h % 360) + 360) % 360) / 360;
    const q = l < 0.5 ? l * (1 + s) : l + s - l * s;
    const p = 2 * l - q;
    const channel = (t) => {
        if (t < 0) t += 1;
        if (t > 1) t -= 1;
        if (t < 1 / 6) return p + (q - p) * 6 * t;
        if (t < 1 / 2) return q;
        if (t < 2 / 3) return p + (q - p) * (2 / 3 - t) * 6;
        return p;
    };
    return [
        Math.round(channel(h + 1 / 3) * 255),
        Math.round(channel(h) * 255),
        Math.round(channel(h - 1 / 3) * 255)
    ];
}

/*
 * Snapshot collection: one snapshot per cycle (plus the initial root cell),
 * then rotation-only frames on the final cluster.
 */
function collectSnapshots(genome) {
    const simulation = new Morpho.Simulation();
    const state = Morpho.Simulation.initialState();
    const snapshots = [{ cells: state.cells.map((cell) => ({ ...cell, position: { ...cell.position } })) }];
    for (let i = 0; i < GROWTH_CYCLES; i++) {
        if (!simulation.step(genome, state, 8192)) {
            break;
        }
        snapshots.push({ cells: state.cells.map((cell) => ({ ...cell, position: { ...cell.position } })) });
    }
    return snapshots;
}

/*
 * Frame rendering, mirroring viewer3d.js.
 */
function renderFrame(snapshot, yaw, genome) {
    const size = SIZE * SUPER;
    const buffer = new Uint8ClampedArray(size * size * 3);
    for (let i = 0; i < buffer.length; i += 3) {
        buffer[i] = BACKGROUND[0];
        buffer[i + 1] = BACKGROUND[1];
        buffer[i + 2] = BACKGROUND[2];
    }

    const cells = snapshot.cells;
    let radius = 1;
    for (const cell of cells) {
        radius = Math.max(radius, Math.abs(cell.position.x), Math.abs(cell.position.y), Math.abs(cell.position.z));
    }
    const scale = (SIZE * 0.42) / radius;
    const discRadius = Math.max(1.5, genome.cellSpacing * 0.45 * scale) * SUPER;

    let maxBirth = 1;
    for (const cell of cells) {
        maxBirth = Math.max(maxBirth, cell.birthCycle);
    }

    const cosYaw = Math.cos(yaw);
    const sinYaw = Math.sin(yaw);
    const cosPitch = Math.cos(PITCH);
    const sinPitch = Math.sin(PITCH);
    const center = size / 2;

    const projected = cells.map((cell) => {
        const p = cell.position;
        const x1 = p.x * cosYaw - p.z * sinYaw;
        const z1 = p.x * sinYaw + p.z * cosYaw;
        const y2 = p.y * cosPitch - z1 * sinPitch;
        const z2 = p.y * sinPitch + z1 * cosPitch;
        return {
            x: center + x1 * scale * SUPER,
            y: center - y2 * scale * SUPER,
            depth: z2,
            hue: (cell.birthCycle / maxBirth) * 300
        };
    });
    projected.sort((a, b) => a.depth - b.depth);

    for (const cell of projected) {
        const depthShade = 0.6 + 0.4 * clamp((cell.depth / (radius + 1) + 1) / 2, 0, 1);
        const light = (30 + depthShade * 35) / 100;
        const [r, g, b] = hslToRgb(cell.hue, 0.75, light);
        const x0 = Math.max(0, Math.floor(cell.x - discRadius));
        const x1 = Math.min(size - 1, Math.ceil(cell.x + discRadius));
        const y0 = Math.max(0, Math.floor(cell.y - discRadius));
        const y1 = Math.min(size - 1, Math.ceil(cell.y + discRadius));
        const r2 = discRadius * discRadius;
        for (let y = y0; y <= y1; y++) {
            const dy = y + 0.5 - cell.y;
            for (let x = x0; x <= x1; x++) {
                const dx = x + 0.5 - cell.x;
                if (dx * dx + dy * dy > r2) {
                    continue;
                }
                const offset = (y * size + x) * 3;
                buffer[offset] = r;
                buffer[offset + 1] = g;
                buffer[offset + 2] = b;
            }
        }
    }

    const finalSize = SIZE;
    const down = new Uint8Array(finalSize * finalSize * 3);
    for (let y = 0; y < finalSize; y++) {
        for (let x = 0; x < finalSize; x++) {
            for (let c = 0; c < 3; c++) {
                const sum =
                    buffer[((y * 2) * size + x * 2) * 3 + c] +
                    buffer[((y * 2) * size + x * 2 + 1) * 3 + c] +
                    buffer[((y * 2 + 1) * size + x * 2) * 3 + c] +
                    buffer[((y * 2 + 1) * size + x * 2 + 1) * 3 + c];
                down[(y * finalSize + x) * 3 + c] = sum / 4;
            }
        }
    }
    return down;
}

/*
 * Fixed palette: exact background, then a 6x6x6 RGB cube.
 */
function buildPalette() {
    const palette = [[...BACKGROUND]];
    const levels = [0, 51, 102, 153, 204, 255];
    for (const r of levels) {
        for (const g of levels) {
            for (const b of levels) {
                palette.push([r, g, b]);
            }
        }
    }
    while (palette.length < 256) {
        palette.push([0, 0, 0]);
    }
    return palette;
}

function buildQuantizeLut(palette) {
    const lut = new Uint8Array(32 * 32 * 32);
    for (let i = 0; i < lut.length; i++) {
        const r = ((i >> 10) & 31) * 8 + 4;
        const g = ((i >> 5) & 31) * 8 + 4;
        const b = (i & 31) * 8 + 4;
        let best = 0;
        let bestDistance = Infinity;
        for (let p = 0; p < 256; p++) {
            const dr = r - palette[p][0];
            const dg = g - palette[p][1];
            const db = b - palette[p][2];
            const distance = dr * dr + dg * dg + db * db;
            if (distance < bestDistance) {
                bestDistance = distance;
                best = p;
            }
        }
        lut[i] = best;
    }
    return lut;
}

function quantize(frame, lut) {
    const indices = new Uint8Array(SIZE * SIZE);
    for (let i = 0; i < indices.length; i++) {
        const r = frame[i * 3];
        const g = frame[i * 3 + 1];
        const b = frame[i * 3 + 2];
        indices[i] = lut[((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3)];
    }
    return indices;
}

/*
 * GIF LZW compression (variable code width, LSB-first bit packing).
 */
export function lzwEncode(minCodeSize, indices) {
    const clearCode = 1 << minCodeSize;
    const eoiCode = clearCode + 1;
    let codeSize = minCodeSize + 1;
    let nextCode = eoiCode + 1;
    let dict = new Map();
    const bytes = [];
    let bitBuffer = 0;
    let bitCount = 0;

    function emit(code) {
        bitBuffer |= code << bitCount;
        bitCount += codeSize;
        while (bitCount >= 8) {
            bytes.push(bitBuffer & 0xff);
            bitBuffer >>>= 8;
            bitCount -= 8;
        }
    }

    function reset() {
        dict = new Map();
        nextCode = eoiCode + 1;
        codeSize = minCodeSize + 1;
    }

    emit(clearCode);
    let prefixCode = -1;
    for (let i = 0; i < indices.length; i++) {
        const pixel = indices[i];
        if (prefixCode < 0) {
            prefixCode = pixel;
            continue;
        }
        const key = (prefixCode << 8) | pixel;
        const found = dict.get(key);
        if (found !== undefined) {
            prefixCode = found;
            continue;
        }
        emit(prefixCode);
        if (nextCode < 4096) {
            dict.set(key, nextCode++);
            if (nextCode > (1 << codeSize) && codeSize < 12) {
                codeSize++;
            }
        } else {
            emit(clearCode);
            reset();
        }
        prefixCode = pixel;
    }
    if (prefixCode >= 0) {
        emit(prefixCode);
    }
    emit(eoiCode);
    if (bitCount > 0) {
        bytes.push(bitBuffer & 0xff);
    }
    return bytes;
}

/*
 * Spec-faithful GIF LZW decoder, used to self-check the encoder output.
 */
function lzwDecode(minCodeSize, bytes, indices) {
    const clearCode = 1 << minCodeSize;
    const eoiCode = clearCode + 1;
    let codeSize = minCodeSize + 1;
    let nextCode = eoiCode + 1;
    let table = [];
    for (let i = 0; i < clearCode; i++) {
        table.push([i]);
    }
    let bitPosition = 0;
    const readCode = () => {
        let code = 0;
        for (let i = 0; i < codeSize; i++) {
            const byte = bytes[bitPosition >> 3];
            code |= ((byte >> (bitPosition & 7)) & 1) << i;
            bitPosition++;
        }
        return code;
    };
    const out = [];
    let code = readCode();
    if (code !== clearCode) {
        throw new Error('LZW stream must start with a clear code');
    }
    code = readCode();
    let prev = table[code];
    out.push(...prev);
    while (true) {
        code = readCode();
        if (code === clearCode) {
            codeSize = minCodeSize + 1;
            nextCode = eoiCode + 1;
            table = [];
            for (let i = 0; i < clearCode; i++) {
                table.push([i]);
            }
            code = readCode();
            prev = table[code];
            out.push(...prev);
            continue;
        }
        if (code === eoiCode) {
            break;
        }
        const entry = code < nextCode ? table[code] : [...prev, prev[0]];
        out.push(...entry);
        if (nextCode < 4096) {
            table[nextCode++] = [...prev, entry[0]];
            if (nextCode === (1 << codeSize) && codeSize < 12) {
                codeSize++;
            }
        }
        prev = entry;
    }
    if (out.length !== indices.length) {
        throw new Error(`LZW round-trip length mismatch: ${out.length} != ${indices.length}`);
    }
    for (let i = 0; i < out.length; i++) {
        if (out[i] !== indices[i]) {
            throw new Error(`LZW round-trip mismatch at ${i}`);
        }
    }
}

function lzwSelfTest() {
    let seed = 0x9e3779b9;
    const random = () => {
        seed |= 0;
        seed = (seed + 0x6d2b79f5) | 0;
        let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
        t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
        return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
    const cases = [
        new Uint8Array(1000).fill(7),
        Uint8Array.from({ length: 5000 }, () => Math.floor(random() * 256)),
        Uint8Array.from({ length: 20000 }, () => Math.floor(random() * 256))
    ];
    for (const indices of cases) {
        const encoded = lzwEncode(8, indices);
        if (encoded.length === 0) {
            throw new Error('empty LZW output');
        }
        lzwDecode(8, encoded, indices);
    }
    console.log('LZW round-trip self-check passed');
}

function writeSubBlocks(bytes, data) {
    for (let i = 0; i < data.length; i += 255) {
        const chunk = data.slice(i, Math.min(data.length, i + 255));
        bytes.push(chunk.length, ...chunk);
    }
    bytes.push(0);
}

function assembleGif(frames, palette) {
    const bytes = [];
    const push = (...values) => bytes.push(...values);
    const push16 = (value) => push(value & 0xff, (value >> 8) & 0xff);

    for (const c of 'GIF89a') {
        push(c.charCodeAt(0));
    }
    push16(SIZE);
    push16(SIZE);
    push(0xf7, 0, 0);
    for (const color of palette) {
        push(color[0], color[1], color[2]);
    }
    push(0x21, 0xff, 0x0b);
    for (const c of 'NETSCAPE2.0') {
        push(c.charCodeAt(0));
    }
    push(0x03, 0x01, 0x00, 0x00, 0x00);

    for (const frame of frames) {
        push(0x21, 0xf9, 0x04, 0x04);
        push16(frame.delay);
        push(0x00, 0x00);
        push(0x2c);
        push16(0);
        push16(0);
        push16(SIZE);
        push16(SIZE);
        push(0x00);
        push(8);
        writeSubBlocks(bytes, frame.data);
    }
    push(0x3b);
    return Buffer.from(bytes);
}

function main() {
    lzwSelfTest();

    const genome = Morpho.Genome.fromJson(
        JSON.parse(readFileSync(join(root, 'samples/genomes/star.json'), 'utf8')));
    const snapshots = collectSnapshots(genome);
    console.log(`star sample: ${snapshots.length} growth cycles, ${snapshots[snapshots.length - 1].cells.length} cells`);

    const palette = buildPalette();
    const lut = buildQuantizeLut(palette);
    const frames = [];
    for (let i = 0; i < snapshots.length; i++) {
        const frame = renderFrame(snapshots[i], 0.6 + i * YAW_STEP, genome);
        frames.push({ data: lzwEncode(8, quantize(frame, lut)), delay: GROWTH_DELAY });
    }
    const last = snapshots[snapshots.length - 1];
    for (let i = 0; i < ROTATION_FRAMES; i++) {
        const yaw = 0.6 + (snapshots.length - 1 + i + 1) * YAW_STEP;
        const frame = renderFrame(last, yaw, genome);
        frames.push({ data: lzwEncode(8, quantize(frame, lut)), delay: ROTATION_DELAY });
    }

    const gif = assembleGif(frames, palette);
    const outPath = join(root, 'docs', 'star-growth.gif');
    writeFileSync(outPath, gif);
    console.log(`wrote ${outPath} (${frames.length} frames, ${(gif.length / 1024).toFixed(0)} KB)`);
}

main();
