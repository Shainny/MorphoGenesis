# AGENTS.md - engine/js

## Layout

| Functionality | File |
|---|---|
| Vector math, deterministic RNG, shared namespace | `morpho.js` |
| Genome model + JSON I/O | `genome.js` |
| Development engine (full run + one-cycle step, collision rule) | `simulation.js` |
| Point-cloud targets + fitness (three development penalties) | `fitness.js` |
| Genetic algorithm (steppable runner) | `ga.js` |
| Engine tests (Node) | `tests/engine.test.mjs` |

## Do

- Keep the engine a faithful port of `engine/csharp/Morphogenesis.Core`;
  update both engines and both test suites together (`dotnet test` for C#,
  `node engine/js/tests/engine.test.mjs` for JS).
- Keep scripts classic (no ES modules) so they work in the browser
  (shared `Morpho` global on `globalThis`) and under Node (`require`).
- Run the Node tests before committing any engine change.

## Do not

- Do not introduce frameworks, bundlers, npm dependencies or build steps.
- Do not change the genome JSON schema here independently of the C# side.
- Do not put viewer/UI code in this folder (that lives in `viewer/`).
