# Underrail Balance Editor

Underrail Balance Editor changes single-player rules without Cheat Engine or save editing. The current plugin supports opt-in predefined weapon damage/AP rules and nine configurable firearm properties across four firearm families, 13 caliber subtypes and 16 crafted model families, on one exact mapped 1.3.1.2 executable. An independent opt-in merchant economy profile adds buy/sell multipliers, restock interval scaling, generated currency and demand multipliers, verified by detached engine tests. A scoped container loot profile supports ordinary currency, standard ammunition and selected consumable stack quantities. See the [weapon profiles runbook](docs/weapon-mod.md), [firearm rules](docs/firearm-rules.md), [engine tests](docs/engine-test-runner.md), [merchant economy rules](docs/merchant-economy.md) and the [roadmap](ROADMAP.md). The full combat-action, clean Steam and DOMINATING release checks remain incomplete. A separate crafting profile supports crafting skill requirements, firearm component-quality effectiveness and consumable material costs; see [crafting rules](docs/crafting-rules.md). A separate [melee profile](docs/melee-rules.md) supports damage and AP rules for 12 melee subtypes. Initial [feat rules](docs/feat-rules.md) cover Ripper and Shield Arm requirements and Expertise damage cap. A standalone Windows [balance editor](docs/editor.md) provides six plain-language settings pages, preset import/export, backups and game launch controls for an already prepared working copy.

The [Character Progression page](docs/progression.md) shows original
point awards and lets you customize starting points, future level-up
rewards and allocation limits on the mapped build.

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
