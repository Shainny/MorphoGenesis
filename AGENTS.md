# AGENTS.md - Morphogenesis (repository root)

Cell-division organism simulator inspired by LVBCell: cells read a genome
gene by gene; each gene encodes a 3D division direction, the genome start
index of the child cell and the child's division budget. A genetic algorithm
evolves genomes whose development approximates a target shape.

## Module map

| Path | What lives there | Docs |
|---|---|---|
| `src/Morphogenesis.Core` | C# engine: genome, simulation, targets, fitness, GA, JSON I/O | `README.md`, `AGENTS.md` in the folder |
| `src/Morphogenesis.Console` | .NET CLI (`simulate`, `evolve`) | same pattern |
| `src/Morphogenesis.Tests` | xUnit suite for the C# engine | same pattern |
| `web/` | Zero-build browser viewer + faithful JS port of the engine | `web/README.md`, `web/AGENTS.md` |
| `scripts/evolve-samples.mjs` | Regenerates `web/genomes/*.json` example genomes | - |

## Key invariants

1. **Two engines, one format.** `src/Morphogenesis.Core` (C#) and `web/js`
   (JS) implement the same division semantics and the same
   `morphogenesis.genome` JSON schema (version 1). Change them together and
   update both test suites (`dotnet test`, `node web/tests/engine.test.mjs`).
2. **Determinism.** Simulations are pure and deterministic. Only the GA uses
   a seeded RNG. Same seed + same genome => same result, per engine.
3. **Safety bounds.** Every run must respect `MaxCycles` / `MaxCells` and
   terminate for any valid genome.

## Build / test commands

- C#: `dotnet build Morphogenesis.sln && dotnet test Morphogenesis.sln`
- JS engine: `node web/tests/engine.test.mjs`
- Web viewer: open `web/index.html` (no build, works from `file://`).
- CI: GitHub Actions runs both suites on every push/PR
  (`.github/workflows/ci.yml`).

## Do

- Keep code Allman-braced, identifiers and comments in English, no trailing
  whitespace.
- Keep `Morphogenesis.Core` free of I/O and UI concerns.
- Keep the web folder dependency-free and build-free.

## Do not

- Do not create new repositories or push without being asked.
- Do not regenerate `web/genomes/*.json` with different GA options without
  noting it in the commit message.
- Do not add dependencies to any project without a strong reason; the C#
  side uses only the BCL.

## Known state

- The C# code was written without a .NET SDK available in the creation
  environment; it compiles by construction but has not been compiled here.
  The JS port (same semantics) passes its full Node test suite, including GA
  convergence. Run `dotnet test` first when picking this up.
