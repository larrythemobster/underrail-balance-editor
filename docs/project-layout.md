# Project layout

| Path | Responsibility |
| --- | --- |
| `src/editor/` | Windows desktop editor and launch controls, after the gameplay proof. |
| `src/plugin/` | Version-gated game-loaded adapter, after the runtime check. |
| `src/core/` | Config schema, limits and parsing. Avoid a modern-only runtime dependency in game-loaded code. |
| `tools/` | Read-only PE inspection and game preparation commands. |
| `research/` | Independently written mapping evidence and per-build fingerprints. No exported game code. |
| `tests/` | Synthetic, no-game fixtures. In-game results go in notes, not fixtures. |
| `scripts/` | Portable setup and no-game verification. |
