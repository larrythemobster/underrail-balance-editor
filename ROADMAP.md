# Roadmap

The goal is to reduce midgame tedium without removing DOMINATING encounters, reducing enemy stats by default, or turning the game into a character trainer. Missing settings leave vanilla mechanics alone. Shared weapon and action logic must apply consistently to players and NPCs. Test on disposable saves before extending support to a new executable hash.

| Order | Work | Acceptance |
| --- | --- | --- |
| Current priority | Character progression awards, allocation caps and specialization. | Verify native creation and level-up amounts, UI allocation, confirmation, cancel/retry, and disposable save/reload with and without a profile. |
| 1 | Predefined weapon damage, AP, criticals, range and accuracy; individual and category rules. Then burst, special attacks, reload and switching. | Compare tooltips, combat rolls and actual AP charged. Verify shared NPC paths, especially for burst and reload. |
| 2 | Crafted and generated equipment, component effectiveness and quality scaling, skill requirements and bonuses. | Compare preview to the crafted item, including two component qualities. Document what happens to existing items when rules change or are disabled. |
| 3 | Merchant prices, currency, restock interval, buying restrictions and quantities. | Test both trade directions and compare the quoted price with the amount actually transferred. Check stock and money across refresh and reload. |
| 4 | Item values, currency sources, ordinary loot frequency, quantity and quality. | Keep unique and quest rewards out of generic loot tuning. Compare new rolls and existing inventories across reloads. |
| 5 | Feat requirements, numeric bonuses, activation costs, cooldowns and effects. | Catalogue each feat's hooks. Do not silently regrant, remove, or rewrite feats in existing saves. |
| 6 | Additional gameplay rules. | Expose individual settings only after tracing their consumers and confirming the effect in-game. |
| 7 | Standalone Windows editor. | Generate validated versioned profiles, report unsupported builds, and provide separate vanilla and modded launches. Do not add controls for unverified mechanics. |

Release checks include a verified Steam install and a DOMINATING midgame test with a disposable save. Keep the storefront install read-only and don't distribute game files or test saves.
