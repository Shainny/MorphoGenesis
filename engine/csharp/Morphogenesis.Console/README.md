# Morphogenesis.Console

Command line interface over `Morphogenesis.Core` (.NET 10, no dependencies
beyond the Core project).

## Commands

```bash
# Develop a genome JSON file into a cell cluster, export the cluster
dotnet run --project engine/csharp/Morphogenesis.Console -- simulate \
    --genome samples/genomes/sphere-evolved.json --cycles 40 --out cells.json

# Search a genome matching a target shape with the genetic algorithm
# (--target is a morphogenesis.target v1 JSON file, normalized to [-1, 1]
# and grown at --scale)
dotnet run --project engine/csharp/Morphogenesis.Console -- evolve \
    --target samples/targets/sphere.json --scale 10 --population 80 \
    --generations 150 --genes 24 --seed 1234 --out best-genome.json

# Serve the viewer on localhost with the C# engine as its backend
dotnet run --project engine/csharp/Morphogenesis.Console -- serve \
    --port 8080
```

- `simulate` options: `--genome` (required), `--cycles`, `--max-cells`,
  `--out`. Writes a `morphogenesis.cells` JSON file
  (`positions`: array of `[x, y, z]`) and prints a summary.
- `evolve` options: `--target` (path to a `morphogenesis.target` v1 JSON
  file, default `samples/targets/sphere.json`), `--scale` (grown size of the
  normalized target, default 10),
  `--population`, `--generations`, `--genes`, `--max-divisions`, `--cycles`,
  `--blocked-penalty` (collision-blocked divisions fitness penalty weight,
  default 0.8), `--unexpressed-penalty` (never-read genes penalty weight,
  default 0.5), `--runaway-penalty` (flat penalty for developments that
  never stop on their own, default 1.0; 0 disables any penalty), `--seed`,
  `--out`. Writes the best genome (same JSON format as the viewer) and
  prints the fitness curve every 10 generations.
- `serve` options: `--port` (default 8080), `--root` (viewer directory,
  default `viewer`), `--assets` (root for the whitelisted `engine/`,
  `samples/` and `docs/` static prefixes, default: parent of the viewer
  root). Binds to `127.0.0.1` only and serves `GET /` plus the engine API,
  so the viewer can drive the C# engine (pick "C# (server)" in the
  viewer's engine selector):
  - `GET /api/engine-info` identifies the C# engine;
  - `POST /api/simulate` develops a genome and returns cells, development
    stats and fitness (optional request fields: `maxCycles`, `maxCells` and
    the three fitness penalty weights `blockedDivisionPenalty`,
    `unexpressedGenePenalty`, `runawayGrowthPenalty`);
  - `POST /api/evolution/start | /stop | /reset` commands the genetic
    algorithm, which runs on a background thread (start accepts every GA
    option: population size, generations, genome length, `maxCycles`,
    `maxCells` (floor of the target-scale adaptive budget), max divisions,
    mutation rate, direction perturbation, elite count, tournament size,
    seed and the three penalty weights);
  - `GET /api/evolution/status` reports the current run (generation, best
    fitness, fitness history and the best genome once the run is over).

## Rules to respect

- This project is a thin shell: parsing, printing, file writing. All logic
  belongs to `Morphogenesis.Core`.
- Exit codes: 0 success, 1 usage error, 2 runtime/genome error.

## See also

- Root `README.md` for the genome JSON schema.
- `AGENTS.md` in this folder.
