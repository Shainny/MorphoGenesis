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
| `samples/` | Example genomes, one human-readable JSON file per genome (`manifest.json` lists them) | - |
| `scripts/evolve-samples.mjs` | Regenerates the evolved genomes in `samples/` | - |
| `scripts/generate-samples.mjs` | Regenerates the `web/js/samples.js` embedded fallback from `samples/` | - |
| `scripts/render-gif.mjs` | Renders `docs/star-growth.gif` (viewer-style growth animation embedded in the README) | - |

## Project rules (binding for every agent, human or AI)

1. **AI commit prefix.** Every AI must start its commit messages with its
   name in brackets, e.g. `[Mistral]`, `[Claude]`, `[Codex]`.
   Example: `[Mistral] Add collision handling to the simulation`.
2. **Language policy.** Code, comments, documentation, README.md files and
   AGENTS.md files must be written in English. User-facing UI strings should
   be English too unless explicitly decided otherwise.

This AGENTS.md is the
authoritative in-repository copy and must be kept in sync.

## Key invariants

1. **Two engines, one format.** `src/Morphogenesis.Core` (C#) and `web/js`
   (JS) implement the same division semantics and the same
   `morphogenesis.genome` JSON schema (version 1). Change them together and
   update both test suites (`dotnet test`, `node web/tests/engine.test.mjs`).
2. **Determinism.** Simulations are pure and deterministic. Only the GA uses
   a seeded RNG. Same seed + same genome => same result, per engine.
3. **Safety bounds.** Every run must respect `MaxCycles` / `MaxCells` and
   terminate for any valid genome.
4. **Collision rule.** A division whose target position already hosts
   another cell (closer than half the cell spacing) is cancelled, and the
   dividing cell loses all its remaining energy. Divisions are processed in
   creation order (order of appearance); children become obstacles as soon
   as they are created.
5. **Fitness blocked-division penalty.** When the fitness is computed from a
   full development result, divisions cancelled by the collision rule add
   `weight * blocked / (divisions + blocked)` to the score (penalizing
   genomes whose lineages stop early and leave genes unexpressed). The
   weight defaults to 0.8 and is configurable per engine
   (`GaOptions.BlockedDivisionPenalty` / `GaOptions.blockedDivisionPenalty`);
   both engines must implement the same formula and default.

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
- Do not regenerate the evolved genomes in `samples/*.json` with different
  GA options without noting it in the commit message.
- Do not edit `web/js/samples.js` by hand; it is generated from
  `samples/*.json` by `scripts/generate-samples.mjs`.
- Do not add dependencies to any project without a strong reason; the C#
  side uses only the BCL.

## Known state

- CI is green: the C# solution builds and passes the xUnit suite (15/15) and
  the JS port passes its Node suite (14/14) on GitHub Actions
  (`.github/workflows/ci.yml`).
