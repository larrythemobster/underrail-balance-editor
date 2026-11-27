# Underrail Balance Editor

Preparation for a standalone Windows tool that changes Underrail's single-player rules without Cheat Engine, save editing or manual game-file changes. This repository currently contains research and no-game inspection tools. It does not include a launcher, a mod plugin, any supported game build, or an editor GUI.

From the repository root in PowerShell 7 on Windows x64:

```powershell
pwsh -NoProfile -File scripts/setup.ps1
pwsh -NoProfile -File scripts/verify-environment.ps1
```

Use `-LaunchGui` on the verification command to smoke-test the two decompiler windows. Setup uses pinned upstream downloads under `.local/`. Verification builds a synthetic fixture and does not need Underrail installed.

When the game is installed and the normal game is closed:

```powershell
. ./scripts/local-tools.ps1
./tools/game/prepare.ps1 -Action Discover | ConvertTo-Json -Depth 5
```

The [inspection runbook](docs/game-inspection.md) covers explicit paths, metadata export, candidate comparisons and rollback. See [research](RESEARCH.md) for source evidence, [environment](ENVIRONMENT.md) for tool versions and decisions, and the [roadmap](ROADMAP.md) for the weapon, feat and global-rule proof. The [project layout](docs/project-layout.md) describes the provisional source directories.

Do not add the game, saves, mod bundles, or decompiled game code to this repository.
