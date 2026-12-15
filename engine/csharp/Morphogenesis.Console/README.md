# Morphogenesis.Console

Command line interface over `Morphogenesis.Core` (.NET 10, no dependencies
beyond the Core project).

## Commands

```bash
# Develop a genome JSON file into a cell cluster, export the cluster
dotnet run --project engine/csharp/Morphogenesis.Console -- simulate \
    --genome samples/sphere-evolved.json --cycles 40 --out cells.json

# Search a genome matching a target shape with the genetic algorithm
dotnet run --project engine/csharp/Morphogenesis.Console -- evolve \
    --target sphere --size 3 --population 80 --generations 150 \
    --genes 24 --seed 1234 --out best-genome.json

# Serve the viewer on localhost with the C# engine as its backend
dotnet run --project engine/csharp/Morphogenesis.Console -- serve \
    --port 8080
```

- `simulate` options: `--genome` (required), `--cycles`, `--max-cells`,
  `--out`. Writes a `morphogenesis.cells` JSON file
  (`positions`: array of `[x, y, z]`) and prints a summary.
- `evolve` options: `--target` (`sphere` | `box` | `cylinder`), `--size`,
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
  root). Binds to `127.0.0.1` only and serves `GET /` plus the engine API
  (`GET /api/engine-info`, `POST /api/simulate`), so the viewer can drive
  the C# engine (pick "C# (server)" in the viewer's engine selector).

## Rules to respect

- This project is a thin shell: parsing, printing, file writing. All logic
  belongs to `Morphogenesis.Core`.
- Exit codes: 0 success, 1 usage error, 2 runtime/genome error.

## See also

- Root `README.md` for the genome JSON schema.
- `AGENTS.md` in this folder.
