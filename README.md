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
| `engine/csharp/` | C# engine solution: `Morphogenesis.Core` (genome, cells, simulation, target shapes, fitness, genetic algorithm, JSON import/export), `Morphogenesis.Console` (CLI: `simulate`, `evolve`, `serve`), `Morphogenesis.Tests` (xUnit) | `engine/csharp/Morphogenesis.sln` |
| `engine/js/` | Faithful JS port of the engine (browser + Node, no dependencies) | `engine/js/README.md`, `engine/js/AGENTS.md` |
| `viewer/` | Zero-build browser viewer (HTML/JS): 3D canvas rendering, interactive GA, engine selector | `viewer/README.md`, `viewer/AGENTS.md` |
| `samples/` | Example genomes (`samples/genomes/`) and target shapes (`samples/targets/`), each a human-readable JSON folder with its `manifest.json` |
| `scripts/evolve-samples.mjs` | Regenerates the evolved example genomes in `samples/genomes/` |
| `scripts/generate-samples.mjs` | Regenerates the `viewer/js/samples.js` embedded fallback from `samples/genomes/` |
| `scripts/generate-targets.mjs` | Single source of the sample target shapes: generates `samples/targets/` and the `viewer/js/targets.js` fallback; also normalizes and refines (extrapolates) user-written target JSONs |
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

The target shape is a deterministic point cloud. The score is the
symmetric sum of mean nearest-neighbor distances:
`mean(cell -> target) + mean(target -> cell)`. 0 means a perfect match.

Targets can be the built-in parametric shapes (sphere, box, cylinder) or
point clouds loaded from a `morphogenesis.target` v1 JSON file (see
`samples/targets/` - human-editable, normalized so every coordinate stays
in [-1, 1], stretched to the simulation space by a scale factor, 10 by
default in the viewer). The engines rescale any target with
`TargetShapes.Scaled` (C#) / `TargetShapes.scaled` (JS).

When the fitness is computed from a full development result, three penalties
complete the shape score (all weights are GA options, 0 disables a penalty):

- **Collision-blocked divisions** (default 0.8):
  `weight * blocked / (divisions + blocked)`. A genome whose lineages are
  stopped early leaves parts of itself unexpressed, so the genetic algorithm
  pushes those genomes out of the population.
- **Unexpressed genes** (default 0.5): `weight * unexpressed / geneCount`.
  Genes that are never read (skipped by the start indexes) are dead weight;
  the penalty favors compact genomes where every gene is useful. The
  simulation reports which genes were read (`ReadGenes` / `readGenes`).
- **Runaway growth** (default 1.0, flat): a development that never stops on
  its own - it runs until `MaxCycles` or the cell limit - is sanctioned;
  a development that stops naturally, when every lineage has exhausted its
  division budget, is left untouched. This rewards organisms that finish on
  the target shape instead of looping forever (collisions already stop part
  of the runaway growth; this penalty covers the rest).

In the C# engine these weights live on `GaOptions`
(`BlockedDivisionPenalty`, `UnexpressedGenePenalty`, `RunawayGrowthPenalty`),
in the viewer on the "Blocked divisions penalty" input plus the same
defaults, and on the console `evolve` command (`--blocked-penalty`,
`--unexpressed-penalty`, `--runaway-penalty`).

## Genetic algorithm

Fixed-length genome population, elitism, tournament selection, one-point
crossover on the gene array, per-gene mutation (Gaussian noise on the
direction, or a new start index, or a new division count). Everything is
seed-reproducible.

## Usage

### C# engine (.NET 10)

```bash
dotnet build engine/csharp/Morphogenesis.sln
dotnet test  engine/csharp/Morphogenesis.sln

# Develop a genome and export the cells
dotnet run --project engine/csharp/Morphogenesis.Console -- simulate --genome samples/genomes/sphere-evolved.json --cycles 40 --out cells.json

# Evolve toward a target shape
dotnet run --project engine/csharp/Morphogenesis.Console -- evolve --target sphere --size 3 --population 80 --generations 150 --out best-genome.json

# Serve the viewer on localhost with the C# engine as its backend
# (then open http://localhost:8080/ and pick "C# (server)" in the viewer)
dotnet run --project engine/csharp/Morphogenesis.Console -- serve --port 8080
```

### Web viewer (no build required)

![The star sample growing in the web viewer](docs/star-growth.gif)

*The built-in star sample growing cycle by cycle, rendered exactly like in
the viewer: rainbow colors encode the birth cycle (red = first cells,
violet = last ones), lightness encodes depth. Regenerate the animation with
`node scripts/render-gif.mjs`.*

Open `viewer/index.html` in a browser (works on Android too, directly from
`file://`). It provides:

- cycle-by-cycle development animation (play, step, reset);
- drag to rotate, wheel or pinch to zoom;
- target shapes picked from `samples/targets/` or imported as JSON (human
  editable, normalized to [-1, 1] and stretched by a configurable scale,
  default 10), with live fitness;
- genome import/export as JSON;
- the genetic algorithm running in the browser, with a fitness chart, and a
  button to reuse the best genome;
- an engine selector: run both the developments and the evolution either
  with the in-browser JS engine or with the C# engine when the viewer is
  served by `Morphogenesis.Console serve` (see above) - with the C# engine
  the evolution runs on the server (`/api/evolution/start`, `/stop`,
  `/reset` and `GET /api/evolution/status`) and benefits from its speed.

JS engine tests: `node engine/js/tests/engine.test.mjs`.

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
