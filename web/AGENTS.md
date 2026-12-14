# AGENTS.md - web

## Layout

| Functionality | Where |
|---|---|
| Vector math, deterministic RNG | `js/morpho.js` |
| Genome model + JSON I/O | `js/genome.js` |
| Development engine (full run + one-cycle step) | `js/simulation.js` |
| Target shapes + fitness | `js/fitness.js` |
| Genetic algorithm (steppable runner) | `js/ga.js` |
| 3D canvas renderer | `js/viewer3d.js` |
| Sample genomes (source of truth) | `../samples/*.json`, listed in `../samples/manifest.json`; the viewer fetches them live |
| Embedded samples fallback | `js/samples.js` (generated: `node scripts/generate-samples.mjs` - do not edit) |
| UI wiring | `js/app.js` |
| Evolved example genomes | `../samples/*-evolved.json` (regenerate: `node scripts/evolve-samples.mjs`) |
| Engine tests (Node) | `tests/engine.test.mjs` |

## Do

- Keep the JS engine a faithful port of `src/Morphogenesis.Core`; update both
  engines and both test suites together
  (`dotnet test` for C#, `node web/tests/engine.test.mjs` for JS).
- Keep scripts classic (no ES modules) so `index.html` works from `file://`
  and on Android browsers; expose everything on the shared `Morpho` namespace
  via the `globalThis` pattern used by every file.
- Run the Node tests before committing any engine change.

## Do not

- Do not introduce frameworks, bundlers, npm dependencies or build steps.
- Do not fetch external resources at runtime (everything is embedded or
  user-imported).
- Do not change the genome JSON schema here independently of the C# side.
- Do not block the UI: long work (GA) must stay incremental
  (`GaRunner.step()`).
