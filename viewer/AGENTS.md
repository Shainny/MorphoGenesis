# AGENTS.md - viewer

## Layout

| Functionality | Where |
|---|---|
| Page + styles | `index.html` |
| 3D canvas renderer | `js/viewer3d.js` |
| Sample genomes (source of truth) | `../samples/genomes/*.json`, listed in `../samples/genomes/manifest.json`; the viewer fetches them live |
| Sample target shapes (source of truth) | `../samples/targets/*.json` (normalized `morphogenesis.target` v1), listed in `../samples/targets/manifest.json`; the viewer fetches them live |
| Embedded fallbacks | `js/samples.js` and `js/targets.js` (generated: `node scripts/generate-samples.mjs` / `node scripts/generate-targets.mjs` - do not edit) |
| UI wiring (engine selection, play/step, target, GA) | `js/app.js` |
| Engine scripts loaded by the page | `../engine/js/` (docs there) |
| Evolved example genomes | `../samples/*-evolved.json` (regenerate: `node scripts/evolve-samples.mjs`) |

## Do

- Keep the page build-free and framework-free; classic scripts only, so
  `index.html` works from `file://` and on Android browsers.
- Keep the engine selector honest: the JS engine always works; the C# option
  is enabled only when `/api/engine-info` answers with `engine: csharp`,
  and then selected as the default engine.
- Keep the C#-engine path stateless on the viewer side: one
  `POST /api/simulate` per genome/cycles/target/penalty change; each fetch
  shows the development paused at cycle 0 and only play/step advance
  through it (reset goes back to cycle 0), matching the JS engine's
  behavior (play/step/reset slice the returned cells on their birth
  cycle).
- Send targets to the server as normalized point clouds plus the scale
  (`target: {points, scale}`); apply the scale locally (via
  `Morpho.TargetShapes.scaled`) only in the JS engine path.
- Keep imported targets client-side only: a user-imported target JSON is
  held in memory ("custom" entry), never written back into `samples/`.
- Keep the remote evolution polling-driven: commands (`/api/evolution/start`,
  `/stop`) are fire-and-forget, progress comes from polling
  `/api/evolution/status` at a low rate (150 ms), never per frame.
- Run the engine tests before committing changes that touch
  `../engine/js/` (`node engine/js/tests/engine.test.mjs`).

## Do not

- Do not introduce frameworks, bundlers, npm dependencies or build steps.
- Do not fetch external resources at runtime (everything is embedded or
  user-imported).
- Do not implement engine semantics here; the viewer only renders results
  and delegates to `../engine/js/` or the C# API.
- Do not block the UI: long work (GA) must stay incremental
  (`GaRunner.step()` for the JS engine, polling for the C# engine); remote
  developments are fetched once, not per frame.
