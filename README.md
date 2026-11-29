# Underrail Balance Editor

Underrail Balance Editor changes single-player rules without Cheat Engine or save editing. It supports one exact Underrail 1.3.1.2 build. The [Windows editor](docs/editor.md) works with a prepared game copy and has separate original and modded launch options. The editor can prepare a separate copy from a supported Steam or legitimate standalone installation. Complete storefront setup and full DOMINATING gameplay checks remain unverified.

The [Character Progression page](docs/progression.md) shows original
point awards and lets you customize starting points, future level-up
rewards and allocation limits on the mapped build.

The [Items page](docs/item-catalog.md) builds its searchable list from your installed game and supports individual carried weight, eligible base trade values, and predefined armor resistance, threshold and penalty. Other item statistics are reference only.

See the rules for [weapons](docs/firearm-rules.md), [crafting](docs/crafting-rules.md), [merchants](docs/merchant-economy.md), [loot](docs/loot-generation.md) and [feats](docs/feat-rules.md), plus the [roadmap](ROADMAP.md).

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
