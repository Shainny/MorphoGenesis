# Morphogenesis.Core

C# engine of the morphogenesis simulator (class library targeting .NET 10, no
external dependencies).

## Where to find things

- `Geometry/Vec3.cs` - immutable 3D vector (add, scale, distance, normalize).
- `Genome/Gene.cs` - one gene: `Direction`, `StartIndex`, `Divisions`.
- `Genome/Genome.cs` - ordered gene list, wrapping program counters,
  `Validate()`, `Clone()`.
- `Genome/GenomeJson.cs` - human readable JSON import/export
  (`Serialize`, `Deserialize`, `LoadFile`, `SaveFile`), tolerant reader
  (array form `[x,y,z,startIndex,divisions]` accepted).
- `Simulation/Cell.cs` - position, program counter, energy (remaining
  divisions), birth cycle, parent index.
- `Simulation/Simulation.cs` - the deterministic development engine
  (`Run(genome, options)`), including the collision rule: a division into an
  occupied position is cancelled and the dividing cell stops dividing for
  good. Divisions are processed in creation order. The returned
  `SimulationResult` reports which genes were read (`ReadGenes`/
  `ExpressedGenes`) and whether the development stopped naturally
  (`StoppedNaturally`).
- `Simulation/OccupancyGrid.cs` - spatial hash grid (3x3x3 bucket
  neighborhood, collision threshold = half the cell spacing) backing the
  collision rule at constant lookup cost.
- `Simulation/SimulationOptions.cs` - `MaxCycles`, `MaxCells` safety bounds.
- `Evolution/TargetShape.cs` - a target as an explicit point cloud (the
  only target form), validated non-empty, with `Scaled` to grow the
  organism at a comfortable size.
- `Evolution/TargetJson.cs` - human readable import/export for the
  normalized `morphogenesis.target` v1 JSON files (`Parse`, `LoadFile`,
  `Serialize`, `SaveFile`).
- `Evolution/Fitness.cs` - symmetric mean nearest-neighbor score (0 = perfect),
  plus three development penalties when scoring a full development
  (`SimulationResult`): collision-blocked divisions
  (`GaOptions.BlockedDivisionPenalty`, default 0.8), unexpressed genes
  skipped by start-index jumps (`GaOptions.UnexpressedGenePenalty`,
  default 0.5) and runaway growth (flat penalty,
  `GaOptions.RunawayGrowthPenalty`, default 1.0, applied when the
  development does not stop on its own).
- `Evolution/GaOptions.cs`, `Evolution/GeneticAlgorithm.cs` - the genetic
  algorithm (elitism, tournament, one-point crossover, per-gene mutation) and
  `Evolve(progress)` with early-stop callback. Individual evaluations are
  run in parallel (`Parallel.For`, one self-contained simulation per
  individual, results written per index) while staying deterministic: the
  RNG is only used by selection/mutation, never during evaluation. The cell
  budget adapts to the target scale: `GaOptions.MaxCells` is a floor, raised
  to roughly `1.2 * 4*pi*R^2` (target effective radius R, cell spacing 1,
  hard cap 32768) so compact shapes stay reachable at larger scales
  (`GeneticAlgorithm.EffectiveMaxCells`, issue #18).

## Rules to respect

- Keep the simulation deterministic: no wall-clock time, no unseeded RNG
  inside `Simulation`.
- Any change to the division semantics or to the JSON schema MUST be applied
  to both engines: this C# module and the JS port in `engine/js/`
  (`simulation.js`, `genome.js`). The web viewer is a faithful port; a drift
  between engines breaks genome exchange.
- Keep the JSON format `morphogenesis.genome` version 1 backward compatible;
  bump the version and document it if a breaking change is unavoidable.
- Validate genomes on import; never trust input (`InvalidGenomeException`).

## See also

- Root `README.md` for the exact cycle rules and JSON schema.
- `engine/csharp/Morphogenesis.Tests` for executable specifications.
- `AGENTS.md` at the repository root.
