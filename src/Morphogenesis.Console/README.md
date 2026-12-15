# Morphogenesis.Console

Command line interface over `Morphogenesis.Core` (.NET 10, no dependencies
beyond the Core project).

## Commands

```bash
# Develop a genome JSON file into a cell cluster, export the cluster
dotnet run --project src/Morphogenesis.Console -- simulate \
    --genome samples/sphere-evolved.json --cycles 40 --out cells.json

# Search a genome matching a target shape with the genetic algorithm
dotnet run --project src/Morphogenesis.Console -- evolve \
    --target sphere --size 3 --population 80 --generations 150 \
    --genes 24 --seed 1234 --out best-genome.json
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

## Rules to respect

- This project is a thin shell: parsing, printing, file writing. All logic
  belongs to `Morphogenesis.Core`.
- Exit codes: 0 success, 1 usage error, 2 runtime/genome error.

## See also

- Root `README.md` for the genome JSON schema.
- `AGENTS.md` in this folder.
