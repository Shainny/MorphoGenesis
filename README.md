# Morphogenesis

A cell-division organism formation simulator, inspired by
[LVBCell](https://github.com/Eclion/LVBCell).

A cell reads the genes of a
genome sequentially; each gene encodes the division direction (3D vector),
the start index in the genome for the child cell, and the number of divisions
that child may perform. Cycle after cycle, a cell cluster grows into a 3D
structure.
A genetic algorithm then searches for genomes whose development
approaches a target shape (sphere, box, cylinder).

## Repository layout

| Module | Purpose |
|---|---|
| `src/Morphogenesis.Core` | C# engine: genome, cells, simulation, target shapes, fitness, genetic algorithm, JSON import/export |
| `src/Morphogenesis.Console` | .NET CLI: `simulate` (develop a genome) and `evolve` (search a genome for a target shape) |
| `src/Morphogenesis.Tests` | xUnit suite for the C# engine |
| `web/` | Zero-build web viewer (HTML/JS): same engine ported to JavaScript, 3D canvas rendering, interactive GA in the browser |
| `samples/` | Example genomes, one human-readable JSON file per genome (`manifest.json` lists them) |
| `scripts/evolve-samples.mjs` | Regenerates the evolved example genomes in `samples/` |
| `scripts/generate-samples.mjs` | Regenerates the `web/js/samples.js` embedded fallback from `samples/` |
| `scripts/render-gif.mjs` | Renders `docs/star-growth.gif` (viewer-style growth animation embedded in this README) |

## The genome format (human readable JSON)

```json
{
  "format": "morphogenesis.genome",
  "version": 1,
  "name": "my-shape",
  "cellSpacing": 1.0,
  "genes": [
    { "direction": [1, 0, 0], "startIndex": 1, "divisions": 4 },
    { "direction": [0, 1, 0], "startIndex": 2, "divisions": 2 }
  ]
}
```

- `direction`: direction (normalized on read) in which the cell reading this
  gene creates its child.
- `startIndex`: index of the first gene the child cell will read.
- `divisions`: number of divisions the child cell may perform
  (0 = differentiated cell, which stops dividing).
- A terse form is accepted on import: `[x, y, z, startIndex, divisions]`.

Program counters wrap around the genome (`index % length`), so any index is
valid.

## Simulation rules (one cycle)

1. Every living cell with energy left (in creation order) reads the gene at
   its program counter.
2. It creates a child at `position + direction * cellSpacing`. The child
   receives the gene's `startIndex` (program counter) and `divisions`
   (energy).
3. **Collision rule:** if that target position already hosts another cell
   (closer than half the cell spacing), the division is cancelled and the
   dividing cell loses all its remaining energy: it stops dividing for good.
4. The parent moves to the next gene and loses one unit of energy.
5. A cell created during a cycle only acts from the next cycle. The
   simulation stops after `maxCycles`, when no cell can divide anymore, or at
   the cell limit.

Divisions are scheduled by **order of appearance**: cells are processed in
creation order, and children become obstacles as soon as they are created.
Combined with the pure, seeded-free simulation core, this makes the
simulation fully deterministic: a given genome always produces the same
organism.

## Fitness (comparison against a target shape)

The target shape is sampled as a deterministic point cloud. The score is the
symmetric sum of mean nearest-neighbor distances:
`mean(cell -> target) + mean(target -> cell)`. 0 means a perfect match.

Divisions cancelled by the collision rule add a penalty
(`weight * blocked / (divisions + blocked)`): a genome whose lineages are
stopped early leaves parts of itself unexpressed, so the genetic algorithm
pushes those genomes out of the population. The weight defaults to 0.8 and is
configurable through the GA options (`GaOptions.BlockedDivisionPenalty` in
C#, the "Blocked divisions penalty" input in the viewer, `--blocked-penalty`
on the console `evolve` command; 0 disables the penalty). The penalty only
applies when the fitness is computed from a full development result.

## Genetic algorithm

Fixed-length genome population, elitism, tournament selection, one-point
crossover on the gene array, per-gene mutation (Gaussian noise on the
direction, or a new start index, or a new division count). Everything is
seed-reproducible.

## Usage

### C# engine (.NET 8)

```bash
dotnet build Morphogenesis.sln
dotnet test  Morphogenesis.sln

# Develop a genome and export the cells
dotnet run --project src/Morphogenesis.Console -- simulate --genome samples/sphere-evolved.json --cycles 40 --out cells.json

# Evolve toward a target shape
dotnet run --project src/Morphogenesis.Console -- evolve --target sphere --size 3 --population 80 --generations 150 --out best-genome.json
```

### Web viewer (no build required)

![The star sample growing in the web viewer](docs/star-growth.gif)

*The built-in star sample growing cycle by cycle, rendered exactly like in
the viewer: rainbow colors encode the birth cycle (red = first cells,
violet = last ones), lightness encodes depth. Regenerate the animation with
`node scripts/render-gif.mjs`.*

Open `web/index.html` in a browser (works on Android too, directly from
`file://`). It provides:

- cycle-by-cycle development animation (play, step, reset);
- drag to rotate, wheel or pinch to zoom;
- target shape display (sphere / box / cylinder) with live fitness;
- genome import/export as JSON;
- the genetic algorithm running in the browser, with a fitness chart, and a
  button to reuse the best genome.

JS engine tests: `node web/tests/engine.test.mjs`.

## CI

GitHub Actions (`.github/workflows/ci.yml`) builds the C# solution and runs
both test suites (xUnit and the Node engine tests) on every push and pull
request.

## Known state and limitations

- CI is green: the C# solution builds and passes the xUnit suite (12/12), and
  the JS port passes its Node suite (12/12). Both engines implement the same
  rules.
- The brute-force fitness is O(n*m): keep population, generations and cell
  limits reasonable.
- Seeds do not produce identical results between the C# GA and the JS GA
  (different random generators); determinism holds per engine, not across
  engines.
