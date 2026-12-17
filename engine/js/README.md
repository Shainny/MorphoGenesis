# engine/js - JavaScript engine port

Faithful JavaScript port of the C# engine (`engine/csharp/Morphogenesis.Core`),
runnable in the browser (plain scripts on the shared `Morpho` global) and
under Node (`require`). No dependencies, no build step.

## Files

| File | Purpose |
|---|---|
| `morpho.js` | `Morpho` namespace, `Vec3`, deterministic PRNG (mulberry32) |
| `genome.js` | Genome model + JSON import/export (same `morphogenesis.genome` v1 schema as the C# engine) |
| `simulation.js` | Faithful port of `Morphogenesis.Core.Simulations` (`run` + incremental `step`, collision rule included) |
| `fitness.js` | Point-cloud target helpers (`fromPoints`, `scaled`) + symmetric fitness with the three development penalties (blocked divisions 0.8, unexpressed genes 0.5, runaway growth 1.0 by default) |
| `ga.js` | Genetic algorithm with one-generation steps (`GaRunner`) so a UI can animate the search without blocking; the cell budget adapts to the target scale (`runner.maxCells()`, same formula as the C# engine) |
| `tests/engine.test.mjs` | Node tests mirroring the xUnit suite: `node engine/js/tests/engine.test.mjs` |

The viewer (`viewer/`) loads these files with plain script tags; Node callers
`require` them in the same order (morpho, genome, simulation, fitness, ga).

## Rules

- This engine is a **faithful port**: any change to the division semantics,
  the fitness or the JSON schema must be applied to
  `engine/csharp/Morphogenesis.Core` at the same time, and to both test
  suites (`dotnet test` and `node engine/js/tests/engine.test.mjs`).
- Determinism: same seed + same genome => same result, per engine.
- See the root `README.md` for the exact cycle rules and the JSON schema.
