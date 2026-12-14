# AGENTS.md - Morphogenesis.Console

## Layout

| Functionality | File |
|---|---|
| Entry point, command dispatch, arg parsing | `Program.cs` |

## Do

- Keep this project a thin shell over `Morphogenesis.Core`: no engine logic
  here.
- Keep command output stable (tests and docs may rely on the wording).
- Any new CLI option should have a default value so existing commands keep
  working.

## Do not

- Do not add GUI or interactive features; use the web viewer for that.
- Do not swallow exceptions silently; map them to exit code 2 with a clear
  message on stderr.
- Do not duplicate genome/cell serialization formats; reuse `GenomeJson` and
  the `morphogenesis.cells` writer in `Program.cs`.
