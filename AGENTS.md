# AGENTS.md - Morphogenesis (repository root)

Cell-division organism simulator inspired by LVBCell: cells read a genome
gene by gene; each gene encodes a 3D division direction, the genome start
index of the child cell and the child's division budget. A genetic algorithm
evolves genomes whose development approximates a target shape.

## Module map

| Path | What lives there | Docs |
|---|---|---|
| `engine/csharp/` | C# solution: `Morphogenesis.Core`, `Morphogenesis.Console` (`simulate`, `evolve`, `serve`), `Morphogenesis.Tests` | `README.md`, `AGENTS.md` in each folder |
| `engine/js/` | Faithful JS port of the engine (browser + Node) | `engine/js/README.md`, `engine/js/AGENTS.md` |
| `viewer/` | Zero-build browser viewer (engine selector, 3D canvas, interactive GA) | `viewer/README.md`, `viewer/AGENTS.md` |
| `samples/` | Example genomes (`samples/genomes/`, one human-readable JSON file per genome) and target shapes (`samples/targets/`, normalized `morphogenesis.target` v1 point clouds), each with its `manifest.json` | `samples/AGENTS.md` |
| `scripts/evolve-samples.mjs` | Regenerates the evolved genomes in `samples/genomes/` | - |
| `scripts/generate-samples.mjs` | Regenerates the `viewer/js/samples.js` embedded fallback from `samples/genomes/` | - |
| `scripts/generate-targets.mjs` | Single source of the sample target shapes: generates `samples/targets/` + `viewer/js/targets.js`, normalizes and refines (extrapolates) user target JSONs | - |
| `scripts/render-gif.mjs` | Renders `docs/star-growth.gif` (viewer-style growth animation embedded in the README) | - |

## Project rules (binding for every agent, human or AI)

1. **Language policy.** Code, comments, documentation, README.md files and
   AGENTS.md files must be written in English. User-facing UI strings should
   be English too unless explicitly decided otherwise.
2. **AI attribution prefix.** Every AI must prefix the messages it writes
   with its **own actual name** in square brackets — an agent named Mistral
   writes `[Mistral]`, never a generic placeholder such as `[AIName]`. The
   examples `[Mistral]`, `[Claude]`, `[Codex]` illustrate different agents;
   they are not placeholders to copy literally. This applies to commit
   messages, pull request titles, **pull request descriptions**, pull
   request comments, issue comments and any other message the AI publishes.
   Example commit: `[Mistral] Add collision handling to the simulation`.
3. **Rebase-based integration.** Branches must be rebased on the latest
   `main` before a PR is accepted; GitHub's automatic merge does not apply.
   Branches land on `main` through rebase-based integration only -
   fast-forward, or a rebase followed by a squash fast-forward - so the 
   history stays linear: no merge commits. Rebase manually before requesting
   review. Stacked PRs must be rebased onto `main` once their base PR has
   landed.
4. **No new warnings.** A pull request must not introduce new compiler or
   runtime warnings. Accepted warnings are listed per language in
   `warnings-baseline/` (`csharp.txt`, `javascript.txt`); each entry pins
   the warning code to its location (`CODE path/file.cs(line)` for C#,
   `TYPE` for Node runtime warnings, which carry no location), so a warning
   accepted in one place is not silently accepted everywhere. Dedicated CI
   jobs (one per language, visible as "Check new ... warnings") fail when a
   warning missing from the baseline appears: to accept a warning, add it to
   the baseline in the PR, which turns the job green again.

This AGENTS.md is the authoritative in-repository copy and must be kept in sync.

## Key invariants

1. **Two engines, one format.** `engine/csharp/Morphogenesis.Core` (C#) and `engine/js`
   (JS) implement the same division semantics and the same
   `morphogenesis.genome` JSON schema (version 1). Change them together and
   update both test suites (`dotnet test`, `node engine/js/tests/engine.test.mjs`).
2. **Determinism.** Simulations are pure and deterministic. Only the GA uses
   a seeded RNG. Same seed + same genome => same result, per engine.
3. **Safety bounds.** Every run must respect `MaxCycles` / `MaxCells` and
   terminate for any valid genome.
4. **Collision rule.** A division whose target position already hosts
   another cell (closer than half the cell spacing) is cancelled, and the
   dividing cell loses all its remaining energy. Divisions are processed in
   creation order (order of appearance); children become obstacles as soon
   as they are created.
5. **Fitness development penalties.** When the fitness is computed from a
   full development result, three penalties are added to the shape score:
   divisions cancelled by the collision rule add
   `weight * blocked / (divisions + blocked)` (weight defaults to 0.8);
   genes never read because of start-index jumps add
   `weight * unexpressed / geneCount` (weight defaults to 0.5); a
   development that never stops on its own (hits the cell limit or runs
   until `MaxCycles` without exhausting its cells) adds a flat penalty
   (weight defaults to 1.0). The weights are configurable per engine
   (`GaOptions.BlockedDivisionPenalty`, `GaOptions.UnexpressedGenePenalty`,
   `GaOptions.RunawayGrowthPenalty` and their JS counterparts in
   `GaOptions`); both engines must implement the same formulas, defaults
   and knobs.

## Build / test commands

- C#: `dotnet build engine/csharp/Morphogenesis.sln && dotnet test engine/csharp/Morphogenesis.sln`
- JS engine: `node engine/js/tests/engine.test.mjs`
- Web viewer: open `viewer/index.html` (no build, works from `file://`), or
  serve it with the C# engine: `dotnet run --project
  engine/csharp/Morphogenesis.Console -- serve`.
- CI: GitHub Actions runs both suites on every push/PR
  (`.github/workflows/ci.yml`).

## Do

- Keep code Allman-braced, identifiers and comments in English, no trailing
  whitespace.
- Keep `Morphogenesis.Core` free of I/O and UI concerns.
- Keep `viewer/` and `engine/js/` dependency-free and build-free; the
  console `serve` command binds to localhost only.
- Keep shared C# build settings in `Directory.Build.props` (target framework,
  nullable, language version); add properties to a `.csproj` only when that
  project differs from the shared configuration.
- Keep sample target shapes normalized to [-1, 1] and generated only by
  `scripts/generate-targets.mjs`; the engines apply the scale on top of
  them (`TargetShape.Scaled` / `TargetShapes.scaled`, default 5 in the
  viewer).
- Keep targets as plain point clouds everywhere: the engines never build a
  shape from a name, only `scripts/generate-targets.mjs` turns a shape name
  (sphere, box, cylinder, star) into a normalized target file.
- Keep the GA cell budget adaptive to the target scale (both engines, same
  formula): the configured `MaxCells`/`maxCells` is a floor, raised to
  roughly `1.2 * 4*pi*R^2` (target effective radius R, cell spacing 1,
  hard cap 32768) so compact shapes stay reachable at larger scales; the
  scale drives the cell count and the computation cost (issue #18).

## Do not

- Do not create new repositories or push without being asked.
- Do not regenerate the evolved genomes in `samples/genomes/*.json` with
  different GA options without noting it in the commit message.
- Do not edit `viewer/js/samples.js` or `viewer/js/targets.js` by hand; they
  are generated by `scripts/generate-samples.mjs` and
  `scripts/generate-targets.mjs`.
- Do not call the scripts from the engine or the viewer: scripts pre-build
  test files upstream of the simulation, engines and viewer only consume
  their JSON output.
- Do not add dependencies to any project without a strong reason; the C#
  side uses only the BCL.

## Known state

- CI is green: the C# solution builds and passes the xUnit suite (47/47,
  including the API, server-side evolution and target-shape/JSON tests) and
  the JS port passes its Node suite (19/19) on GitHub Actions
  (`.github/workflows/ci.yml`).
- The server-side GA (`serve` command) runs one evolution at a time on a
  background thread (individual evaluations run in parallel inside the GA,
  deterministically); the viewer drives it with `/api/evolution/start`,
  `/stop`, `/reset` and polls `/api/evolution/status`. There is no
  server-to-browser push (no WebSocket/SSE).
- The C# build is warning-free and the JS runtime emits no warnings: both
  baselines in `warnings-baseline/` are empty. New warnings are surfaced by
  the dedicated CI jobs `Check new C# warnings` and `Check new JS warnings`,
  which fail until the warning is added to the baseline.
