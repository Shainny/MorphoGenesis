# Morphogenesis.Tests

xUnit test suite for the C# engine. Mirrors the Node tests of the JS port
(`engine/js/tests/engine.test.mjs`) so both engines are held to the same behavior.

## Suites

- `SimulationTests.cs` - growth rules: chain growth rate, exhausted cells,
  determinism, cell limit, degenerate direction fallback.
- `GenomeJsonTests.cs` - JSON round trip, terse array import, rejection of
  empty/invalid genomes, human readable output.
- `GeneticAlgorithmTests.cs` - GA improves fitness on a sphere target and is
  reproducible for a given seed.

## Run

```bash
dotnet test Morphogenesis.sln
```

## Rules to respect

- Keep the mirrored JS tests in sync: any behavioral change must update both
  suites.
- Keep GA tests small (seconds, not minutes) so the suite stays fast.

## See also

- `AGENTS.md` in this folder.
