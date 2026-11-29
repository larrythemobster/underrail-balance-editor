# Development

Build on Windows x64 with PowerShell 7.2 or newer. The setup script installs pinned tools into `.local/` without changing the system `PATH`.

```powershell
pwsh -NoProfile -File scripts/setup.ps1
pwsh -NoProfile -File scripts/verify-environment.ps1
pwsh -NoProfile -File scripts/build-release.ps1
```

The environment check uses synthetic fixtures and does not need Underrail. The release build tests the editor and setup, builds the x86 BepInEx plugin, and writes a portable ZIP to `artifacts/`. For an editor-only build, run `scripts/build-editor.ps1`.

## Code and tests

| Path | Purpose |
| --- | --- |
| `src/editor/` | WinForms editor, profile storage, game-copy setup and launch controls |
| `src/plugin/` | .NET Framework runtime patches for the exact supported executable |
| `src/core/` | Shared configuration code |
| `tests/` | Synthetic fixtures, native engine runner and baseline comparisons |
| `tools/` | Read-only assembly inspection and isolated game preparation |

Each patch must record the executable fingerprint, method signatures, IL fingerprints, and original behavior. See the [inspection runbook](game-inspection.md) and [native engine test guide](engine-test-runner.md). Keep storefront installs read-only. Confirm the save directory and cloud sync settings before gameplay tests, and use disposable saves.

Do not add commercial files, saves, extracted assets, loader archives, or decompiled source to the repository. Keep them local and publish only independently written mapping notes and synthetic fixtures.

See the [development log](../PROGRESS.md), [roadmap](roadmap.md), [toolchain notes](toolchain.md), and [initial research](research.md).
