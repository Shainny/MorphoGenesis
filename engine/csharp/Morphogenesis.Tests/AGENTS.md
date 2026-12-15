# AGENTS.md - Morphogenesis.Tests

## Layout

| Functionality | File |
|---|---|
| Simulation growth rules | `SimulationTests.cs` |
| Genome JSON import/export | `GenomeJsonTests.cs` |
| Genetic algorithm | `GeneticAlgorithmTests.cs` |

## Do

- Mirror every engine behavior change here AND in the JS tests
  (`engine/js/tests/engine.test.mjs`).
- Keep tests deterministic (fixed seeds, no timing assertions).
- Keep the suite fast: small GA configurations are enough to prove progress
  and reproducibility.

## Do not

- Do not test private implementation details; test public behavior
  (cell counts, positions, fitness values, JSON output).
- Do not raise GA sizes just to make a test "more thorough"; minutes-long
  tests will not be run.
