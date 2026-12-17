# viewer - browser viewer

Web viewer for the Morphogenesis engines with **no build step**: open
`index.html` in a browser (desktop or Android), even from `file://`
(classic scripts, no ES modules).

## Files

| File | Purpose |
|---|---|
| `index.html` | Full UI (3D canvas + control panel), styles included |
| `js/viewer3d.js` | Orthographic 3D rendering on a 2D canvas (orbit, pinch zoom, depth sorting) |
| `js/samples.js` | Generated embedded fallback of the sample genomes (for `file://`) |
| `js/targets.js` | Generated embedded fallback of the sample target shapes (for `file://`) |
| `js/app.js` | UI wiring (engine selection, play/step, target, GA, import/export) |
| `../engine/js/` | The JS engine scripts loaded by the page (see `engine/js/README.md`) |
| `../samples/` | Example genomes (`samples/genomes/`) and target shapes (`samples/targets/`), single source of truth |

## How it works

- The page loads the JS engine from `../engine/js/` with plain script tags.
- **Panel layout**: the Engine section comes first, then two super-groups
  visually bind the related sections - **Simulation** (Genome +
  Development) and **Objective** (Target shape + Evolution).
- **Engine selection**: the Development and Evolution tabs can be driven
  either by the in-browser JS engine or by the C# engine. When the page is
  served by the C# engine itself (`dotnet run --project
  engine/csharp/Morphogenesis.Console -- serve`), the viewer detects it
  through `/api/engine-info`, enables the "C# (server)" option and **makes
  it the default engine**:
  - Development is computed by `POST /api/simulate` and replayed cycle by
    cycle from the returned cell birth cycles: a fetch (or Reset) shows
    the organism paused at cycle 0, and only Play / Step grow it through
    the replay buffer (playback never starts on its own);
  - Evolution sends `POST /api/evolution/start` / `/stop` and polls
    `GET /api/evolution/status` (the server runs its GA on a background
    thread), so the fitness chart updates generation by generation and
    "Use best" loads the server's best genome once the run is over.
  From `file://` (or any static hosting) only the JS engine is available.
- The **Genome select** reflects what is displayed: "Custom" after picking
  it, "Custom (imported)" for a JSON file import and "Custom (generated)"
  for a genome produced by the genetic algorithm ("Use best").
- Sample genomes are fetched live from `../samples/genomes/` (one JSON file
  per genome, listed in `samples/genomes/manifest.json`). When the page is
  opened from `file://` - where `fetch()` is unavailable in most browsers -
  the generated embedded fallback `js/samples.js` is used instead.
- **Target shapes** are picked in the Target section: the select lists the
  normalized shapes of `../samples/targets/` (fallback `js/targets.js` from
  `file://`), and "Custom (imported)" loads a user-written target JSON
  (`morphogenesis.target` v1). Sample targets are normalized to [-1, 1];
  the **Scale** input (default 5) stretches them to the simulation space,
  so the same file can be evaluated at any size. The scale directly drives
  how many cells are needed to cover the target (roughly `4*pi*R^2` cells
  for a radius `R` at spacing 1) and therefore how much computation each
  development and each GA generation costs: prefer small scales (3-5) for
  quick experiments. Large scales stay usable because the GA raises its
  cell budget to what the target requires (see below). With the C# engine
  the selected target is sent to the server with each request
  (`target: {points, scale}`); with the JS engine it is scaled locally via
  `Morpho.TargetShapes.scaled`.
- Divisions follow the collision rule: a division into an occupied position
  is cancelled and the dividing cell stops dividing for good (cells are
  processed in creation order; children become obstacles immediately).
- Cells are drawn as depth-sorted discs; hue encodes the birth cycle as a
  rainbow gradient (red = first cells, violet = last cells), lightness
  encodes depth.
- Evolution (JS engine) runs in batches of generations through
  `setInterval` (2 generations per tick): the UI stays responsive and the
  fitness chart updates live. Every GA parameter is configurable in the
  Evolution section: population, generations, development cycles, genes per
  genome, max divisions per gene, mutation rate, direction jitter, elites,
  tournament size, seed and the three fitness penalties (blocked divisions,
  unexpressed genes, runaway growth) - the same defaults as the C# engine
  (`GaOptions`). The cell budget is not a knob: it is computed from the
  target scale (roughly `1.2 * 4*pi*R^2` cells, hard cap 32768), so compact
  shapes stay reachable at any scale. "Use best" activates as soon as the
  first generation is evaluated and loads the current best genome into the
  Development view, even if the evolution was stopped early. With the C#
  engine the same controls drive the server-side GA (see above) and "Use
  best" becomes available once the run is stopped or finished. Every field
  of the panel carries a tooltip (hover or long-press) explaining what the
  parameter does and how it affects the search.
- The fitness displayed under "Development" is the score of the full
  development of the current genome against the selected target, including
  the three development penalties (collision-blocked divisions, unexpressed
  genes, runaway growth - see the root README); the "expressed genes" stat
  shows how many of the genome's genes were actually read.

## Running

- Open `viewer/index.html` in a browser (JS engine, works from `file://`).
- Or serve it with the C# engine and switch the engine selector to
  "C# (server)":

  ```
  dotnet run --project engine/csharp/Morphogenesis.Console -- serve --port 8080
  ```

  then open http://localhost:8080/ .

## Rules

- No framework, no dependency, no build step: the scripts must stay runnable
  in the browser (globalThis) and the engine scripts under Node (`require`).
- The JS engine is a **faithful port** of the C# code
  (`engine/csharp/Morphogenesis.Core`): any change to the division rules or
  the JSON format must be applied on both sides and in both test suites.
- See `AGENTS.md` in this folder, `engine/js/AGENTS.md` and the root
  `README.md` for the JSON schema and the simulation rules.
