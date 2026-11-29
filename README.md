# Underrail Balance Editor

Customize Underrail's single-player balance from a Windows desktop editor. Change the rules you want, leave the rest alone, and switch back to the unmodded game without editing saves or the original executable.

**[Download the Windows preview](https://github.com/larrythemobster/underrail-balance-editor/releases)** · [Setup guide](docs/client-guide.txt) · [Report a bug](https://github.com/larrythemobster/underrail-balance-editor/issues/new)

> **Preview.** Requires Windows x64 and the exact supported Underrail 1.3.1.2 build. The editor checks the executable before it copies anything. Native engine tests cover DOMINATING; a full campaign and clean storefront setup have not been verified.

![Character Progression in the Underrail Balance Editor](docs/editor-preview.png)

## What you can change

| Page | Supported changes |
| --- | --- |
| [Character Progression](docs/progression.md) | Starting points, level-up rewards, award intervals, and allocation limits |
| [Weapons](docs/firearm-rules.md) | Damage, attack and reload costs, critical stats, accuracy, and burst settings for supported weapons |
| [Items](docs/item-catalog.md) | Individual weight, eligible trade values, and [predefined armor stats](docs/armor.md) |
| [Crafting](docs/crafting-rules.md) | Recipe requirements, ingredient counts, output quantities, and selected quality effects |
| [Merchants](docs/merchant-economy.md) | Individual and global prices, restock timing, currency, and purchase limits |
| [Loot](docs/loot-generation.md) | Stack quantities for selected items in newly generated containers |
| [Feats](docs/feat-rules.md) | Selected requirements, effects, and cooldowns |
| [Psionics](docs/psionics.md) and [Gameplay](docs/fishing.md) | Psi costs, cooldowns, selected damage ranges, and fishing timing |

## Get started

1. Download the **Windows ZIP** from Releases, not GitHub's source archive. Extract the entire ZIP and open `UnderrailBalanceEditor.exe`.
2. Choose **Prepare game copy**. Select your clean Underrail installation and a location with room for a second copy. Setup downloads the mod loader and leaves the original installation untouched.
3. Choose **Play with changes** once with all settings at their defaults. When Underrail reaches the main menu, close it and choose **Reload settings** to load the item and recipe lists.
4. Customize a setting, then choose **Save changes**. Restart the game to apply it. Use **Reset** to restore a setting, or **Play unmodded** to launch without the loader.

**Back up your saves.** The prepared copy may share the original game's save directory. Resetting settings does not undo spent character points, completed trades, or items already generated or crafted.

## Build and test

See the [developer guide](docs/development.md) for the Windows build, test commands, and exact-build mapping rules. This repository and its releases do not include Underrail, its assets, or its saves.
