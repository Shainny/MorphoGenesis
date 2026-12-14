# web - viewer and JS engine

Simulation engine and web viewer with **no build step**: open `index.html`
in a browser (desktop or Android), even from `file://` (classic scripts, no
ES modules).

## Files

| File | Purpose |
|---|---|
| `index.html` | Full UI (3D canvas + control panel), styles included |
| `js/morpho.js` | `Morpho` namespace, `Vec3`, deterministic PRNG (mulberry32) |
| `js/genome.js` | Genome model + JSON import/export (same schema as the C# engine) |
| `js/simulation.js` | Faithful port of `Morphogenesis.Core.Simulations` (`run` + incremental `step`) |
| `js/fitness.js` | Target shapes (sphere/box/cylinder) + symmetric fitness with a configurable collision-blocked divisions penalty (default 0.8) |
| `js/ga.js` | Genetic algorithm with one-generation steps (`GaRunner`) to animate without blocking the UI |
| `js/viewer3d.js` | Orthographic 3D rendering on a 2D canvas (orbit, pinch zoom, depth sorting) |
| `js/samples.js` | Generated embedded fallback of the sample genomes (for `file://`) |
| `js/app.js` | UI wiring (play/step, target, GA, import/export) |
| `../samples/*.json` | Example genomes, one human-readable file per genome (single source of truth) |
| `tests/engine.test.mjs` | Node tests for the engine: `node web/tests/engine.test.mjs` |

## How it works

- Divisions follow the collision rule: a division into an occupied position
  is cancelled and the dividing cell stops dividing for good (cells are
  processed in creation order; children become obstacles immediately).
- Sample genomes are fetched live from `../samples/` (one JSON file per
  genome, listed in `samples/manifest.json`). When the page is opened from
  `file://` - where `fetch()` is unavailable in most browsers - the
  generated embedded fallback `js/samples.js` is used instead.
- Cells are drawn as depth-sorted discs; hue encodes the birth cycle as a
  rainbow gradient (red = first cells, violet = last cells), lightness
  encodes depth.
- Evolution runs in batches of generations through `setInterval` (2
  generations per tick): the UI stays responsive and the fitness chart
  updates live. "Use best" activates as soon as the first generation is
  evaluated and loads the current best genome into the Development view,
  even if the evolution was stopped early.
- The fitness displayed under "Development" is the score of the full
  development of the current genome against the selected target, including
  the three development penalties (collision-blocked divisions, unexpressed
  genes, runaway growth - see the root README); the "expressed genes" stat
  shows how many of the genome's genes were actually read.

## Rules

- This engine is a **faithful port** of the C# code
  (`src/Morphogenesis.Core`): any change to the division rules or the JSON
  format must be applied on both sides and in both test suites.
- No framework, no dependency, no build step: the scripts must stay runnable
  both in the browser (globalThis) and under Node (`require`).
- See `AGENTS.md` in this folder and the root `README.md` for the JSON schema
  and the simulation rules.
