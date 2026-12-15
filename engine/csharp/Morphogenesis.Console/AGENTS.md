# AGENTS.md - Morphogenesis.Console

## Layout

| Functionality | File |
|---|---|
| Entry point, command dispatch, arg parsing | `Program.cs` |
| Local HTTP server (loopback only) | `Serving/HttpServer.cs` |
| Viewer static files + engine API (`/api/engine-info`, `/api/simulate`, `/api/evolution/*`) | `Serving/ApiRouter.cs` |
| Background genetic algorithm behind `/api/evolution/*` | `Serving/EvolutionRunner.cs` |

## Do

- Keep this project a thin shell over `Morphogenesis.Core`: no engine logic
  here (the serve command only parses requests and calls the engine).
- Keep `serve` bound to the loopback interface only; it is a local
  development tool, not a hosted web service.
- Keep every mutable state behind `EvolutionRunner`'s lock; the GA thread
  and the HTTP request threads must only exchange snapshots.
- Keep command output stable (tests and docs may rely on the wording).
- Any new CLI option should have a default value so existing commands keep
  working.

## Do not

- Do not add GUI or interactive features; use the web viewer for that.
- Do not widen the static-file whitelist in `Serving/ApiRouter.cs` without
  checking the traversal guards.
- Do not swallow exceptions silently; map them to exit code 2 with a clear
  message on stderr.
- Do not duplicate genome/cell serialization formats; reuse `GenomeJson` and
  the `morphogenesis.cells` writer in `Program.cs`.
