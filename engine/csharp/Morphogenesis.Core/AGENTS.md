# AGENTS.md - Morphogenesis.Core

## Layout

| Functionality | File |
|---|---|
| 3D vector math | `Geometry/Vec3.cs` |
| Gene model | `Genome/Gene.cs` |
| Genome model + validation | `Genome/Genome.cs` |
| JSON import/export | `Genome/GenomeJson.cs` |
| Cell model | `Simulation/Cell.cs` |
| Development engine | `Simulation/Simulation.cs` |
| Collision detection (occupancy grid) | `Simulation/OccupancyGrid.cs` |
| Run bounds | `Simulation/SimulationOptions.cs` |
| Target shape (point cloud + scaling) | `Evolution/TargetShape.cs` |
| Target JSON import/export (morphogenesis.target v1) | `Evolution/TargetJson.cs` |
| Fitness score (development penalties) | `Evolution/Fitness.cs` |
| GA options/result | `Evolution/GaOptions.cs` |
| Genetic algorithm | `Evolution/GeneticAlgorithm.cs` |

## Do

- Keep everything deterministic (seeded RNG only in the GA).
- Mirror every semantic change in the JS port (`engine/js/simulation.js`,
  `engine/js/genome.js`, `engine/js/ga.js`) and its Node tests
  (`engine/js/tests/engine.test.mjs`).
- Add/adjust xUnit tests in `engine/csharp/Morphogenesis.Tests` for any behavior change.
- Use Allman braces, English identifiers and comments.

## Do not

- Do not change the collision semantics (cancellation + cell stops dividing,
  order of appearance) without mirroring the change in `engine/js/simulation.js`
  and both test suites.
- Do not add external dependencies (System.Text.Json is enough).
- Do not change the JSON schema without bumping `Genome.Version` and updating
  both engines and their tests.
- Do not let `Simulation` throw on odd genomes; it must respect
  `MaxCycles` / `MaxCells` and terminate for any valid genome.
- Do not couple this library to console I/O or UI concerns.
