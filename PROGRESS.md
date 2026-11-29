# Development progress

## Current milestone: crafted/generated pistol runtime reads — validated for 5mm Hawker

- Predefined Jackknife damage and Boning Knife AP verified previously.
- Synthetic and exact-game assembly smoke tests passed.
- Real game recipe outputs and inventory tooltips verified for quality 20 and 60.
- Normal crafting UI previews: Q20 15-26 damage / 12 AP, Q60 20-32 / 12 AP.
- Q20 created normally using Create; resulting item matched preview.
- Q60 UI creation not attempted: requires 49 Mechanics; recipe fixture verified output.
- Equipped Q60 calculated attack cost: 11 AP with 12 base.
- Actual combat: modded shots consumed 11 AP each (50 -> 39 -> 28)
  and dealt 53 critical and 25 non-critical mechanical damage.
- Vanilla control: 15 AP per shot (50 -> 35 -> 20), one miss and 20
  non-critical mechanical damage. Random damage rolls are not matched.
- Save rollback passed for both quality levels using ubetest; vanilla restored
  original damage and base AP, and production plugin alone reapplied changes.
- All four original save slots SHA-256 verified unchanged.
- Fixture removed from game copy; current game launch is vanilla.
- Working copy is not a verified clean Steam installation.

## Next action

Generalize the weapon rules and test additional weapon subtypes incrementally.
Keep game-specific mappings separate, preserve stored definitions, and check
vendor/loot generated items. DOMINATING and clean Steam tests remain open.
See docs/pistol-mod.md for exact evidence, screenshots and fixture instructions.

Anode: use interactive launch (anode run); verify cursor hover because
windowed coordinates are vertically scaled. Audio is unnecessary.

Repeat headless checks with PowerShell 7:

```powershell
. ./scripts/local-tools.ps1
. ./scripts/weapon-mod-tools.ps1
./tests/weapon-mod-smoke.ps1 -DotNet $DotNet -LoaderRoot (Get-WeaponModLoader) -GameAssembly C:\Games\Underrail\underrail.exe
```

## Phase 2: category and subtype firearm rules

- Implemented opt-in underrailbalance.firearms.cfg (schema 1).
- Four mechanical firearm categories, 13 selectable subtypes; per-field
  subtype overrides category rules, legacy pistol profile remains supported.
- Synthetic parser and existing regression checks passed; both legacy and
  modern exact-game probes passed with zero build warnings/errors.
- Live production plugin initialized 13 configured subtypes in Anode.
  Game reached main menu. Further input call was blocked by the connector;
  live modern-profile and non-Hawker gameplay validation remains pending.
- No real save or original installation was intentionally modified.

Next: verify modern-profile Hawker tooltip (Q60 23-37 / 10 base AP with
the temporary local 175% profile), then actual SMG/rifle/sniper recipe and
combat tests. See docs/firearm-rules.md for config semantics and limitations.

### Phase 2 checkpoint: actual recipe catalog

- Modern profile verified in-game on existing Q60 Hawker: 23-37 / 10 AP.
- Test-only catalog probe built with zero warnings/errors and exercised 33
  compatible Q40 firearm recipes (9 pistols, 7 SMGs, 9 assault rifles,
  8 sniper rifles) inside the running game.
- All 33 tooltip damage and base AP values matched the test profile;
  coverage includes all 13 subtypes and 16 model families.
- Captured serialized visual model identifiers for future model-specific
  rules. No production model selector added yet.
- Catalog fixture removed and four original saves hash-verified unchanged.
- Next: verify non-pistol actual shots and AP deduction; implement model
  matching with enhancement/unique-item safeguards. See docs/firearm-rules.md.

### Phase 2 checkpoint: individual firearm model rules

- Added opt-in model rules for all 16 catalog families, with per-field
  precedence model > subtype > category and support for model-only profiles.
- Verified model and technical identifier getters against exact build.
- Strict frame/caliber/subtype checks, conservative enhancement suffix
  handling and technical-ID exclusion from model overrides.
- Synthetic and real-assembly smoke checks passed; zero warnings/errors.
- Live Anode test, production plugin only: Q20 Hawker 20-34 / 12 AP and
  Q60 Hawker 26-42 / 12 AP on existing ubetest save, using 200% model rule.
- No save written; fixture remains removed. Attachment and unique-item
  gameplay checks and non-pistol combat still pending.
- Next: extend test fixture to supply loaded representative SMG, assault
  rifle and sniper items in disposable session. Verify actual shot/AP and
  burst behavior, then trace critical chance/damage and range/accuracy.

### Phase 2 checkpoint: non-pistol live combat

- Separate combat fixture built successfully with zero warnings/errors;
  generated loaded Q40 Jaguar, Marauder and Reaper in Modtest.
- Actual Jaguar single shots: 7 AP each with configured 8 base AP.
- Actual Jaguar burst: 21 AP and three remaining rounds consumed.
- All observed shots missed; damage remains unverified. Marauder/Reaper
  actual attacks remain pending.
- Four original save slots hash-verified unchanged. No save written.
- Next: use a disposable competent firearm test character or test-only
  skill setup. Complete Jaguar hit damage and rifle/sniper shot/AP checks.

### Phase 2 checkpoint: command-driven engine test runner

- Separate EngineTestRunner plugin built with zero warnings/errors.
- Verified local named-pipe CLI, game-thread dispatch (thread 1), no save
  loaded, and repeated commands at the main menu.
- Actual asset-backed recipes, tooltips and deterministic forced-hit
  ranged damage/AP calculation passed for Hawker, Jaguar, Marauder, Reaper.
- Vanilla/modified comparator passed 4/4 including repeated modified run:
  Jaguar 10->20 damage, 10->8 AP; Marauder 20->41, 13->10; Reaper
  49->98, 35->20; Hawker unchanged.
- These are engine calculations, not actual world attack deductions. Live
  rifle/sniper attack action validation remains outstanding.
- Main menu startup must finish before tooltip commands; ping alone does
  not prove assets/UI readiness. Old gameplay fixture removed.
- Next: extend this runner to broader firearm combinations, critical
  damage/chance, accuracy and range; add actual action and persistence
  integration separately. See docs/engine-test-runner.md.

### Phase 2 checkpoint: expanded engine regression matrix

- Runner 0.2.0 adds matrix command: 33 compatible model/caliber pairs,
  qualities 20/40/60, three deterministic damage rolls per case.
- New comparator verifies all 99 keys, subtype, stored values, tooltips
  and 594 damage/AP samples across vanilla and modified reports.
- Runner build and existing no-game/exact-assembly smoke checks passed.
  Comparator tested on synthetic good and deliberately corrupted reports.
- Live matrix NOT run: Anode Windows session sign-in failed (2055).
  New DLL staged in isolated copy. Production configuration unchanged.
- Next: restore Anode seat, run matrix with vanilla and modified profiles
  and investigate any discrepancy. Then extend tests to additional weapon
  properties. See docs/engine-test-runner.md.

### Phase 2 checkpoint: live matrix passed

- User approved running tests in the main desktop session without Anode.
- Isolated test copy launched directly in Windows session 1.
- Real vanilla and modified matrix reports: 99 configurations each.
- Comparator passed all 594 deterministic damage/AP samples, including
  tooltip and unchanged stored-definition checks.
- Original four save slots hash-verified unchanged; game closed and prior
  modified test profile restored.
- Next: critical chance/damage, accuracy and range mapping and tests.

### Phase 2 checkpoint: critical and precision stats

- Added criticalChance, criticalDamageBonus and precisionBonus rules.
- Real engine stats comparison passed for four representative firearms
  including direct/cached critical calculations, natural 0/100 critical
  outcomes, original precision penalty conditions, stored values and
  tooltips. Existing exact-assembly smoke suite passed.
- Full damage/AP regression matrix passed 594/594 again.
- Character stat panel, special attack paths, real save/reload for extra
  stats and maximum/optimal range remain outstanding.

### Phase 2 checkpoint: optimal range and combined regression

- Added optimalRangePercent with category/subtype/model inheritance
  and maximum-range clamping. Plugin 0.5.0.
- Live range comparison passed four representative cases. The engine
  applies actual changed range penalties where not masked by its caps.
- Combined six-property profile passed full 594-sample damage/AP
  matrix plus direct and cached critical damage on all four models.
- Zero build warnings/errors; existing exact-assembly smoke suite passed.
- Next: audit maximum-range targeting/AI/movement reads, character
  stat panel, reload/burst/magazine mechanics and merchant economy.
  Full world-action and save/reload tests for new stats remain outstanding.

### Follow-up assembly map

- Identified burst precision, extra-round count, and reload multiplier
  getters and reviewed consumers; documented tokens and serialized fields
  in docs/firearm-rules.md.
- Found detached cnm action context implementation eoj for engine tests.
- Reload multiplier path must be distinguished from base action AP;
  magazine capacity requires loaded-round and rollback validation.
- No additional runtime settings enabled in this research checkpoint.

### Phase 2 checkpoint: burst/reload rules

- Plugin 0.6.0: burstPrecision, extraBurstRounds, reloadCostPercent.
- Real engine action-calculator comparison passed 4 models / 2 reload
  paths / 3 burst cases. Both reload routes agree; tooltip and raw
  definition checks passed. Does not unlock capabilities.
- All nine properties combined: 594/594 deterministic damage/AP
  samples, four direct/cached critical cases and burst AP checks passed.
- Zero build warnings/errors. Exact assembly smoke passed.
- Actual firing/reloading, ammunition deduction and save/reload remain
  outstanding. Capacity and maximum range intentionally not exposed.

### Phase 3 research: merchant pricing

- Traced the trade context, independent buyer/seller factors, basket
  valuation, fixed-value and accepted currency exemptions, auto-balance
  and selected-stack transfer. Recorded candidate tokens/signatures/
  fingerprints and next tests in docs/merchant-economy.md.
- Located stock refresh, stored deadlines, purchase eligibility and
  demand accounting. No economy runtime changes enabled yet.

### Phase 3 checkpoint: merchant pricing and interval rules

- Separate EconomyPlugin 0.2.0, opt-in schema 1 with buyPricePercent,
  sellPricePercent and restockIntervalPercent.
- Actual engine buy/sell factors, accepted currency and mixed baskets,
  Mercantile 50, and raw item values verified with vanilla/modified
  comparison. Native rounding and difficulty path left intact.
- Six restock getter cases and Big Bret/Blaine/Derica store assets
  passed; underlying interval unchanged. Existing saved deadlines
  intentionally not rewritten.
- Parser/scale synthetic tests and previous assembly smoke checks
  passed. Build zero warnings/errors. Game closed, previous economy
  configuration restored, original four save slots unchanged.
- Next: actual trade UI/transfer and timed refresh tests with a
  disposable world; merchant currency quantities and demand restrictions;
  loot generation. No completed-world-transaction claims yet.

### Phase 3 checkpoint: merchant cash and demand

- EconomyPlugin 0.3.0 adds merchantCurrencyPercent and
  merchantDemandPercent, each 25..300.
- Native shipment and demand tests passed: 37->74 accepted charons,
  unaccepted SGS credits and weapon unchanged; finite demand 4->6;
  unlimited/zero unchanged. Repeated generation and demand depletion
  checks passed. All previous economy tests passed with combined profile.
- Build zero warnings/errors, existing assembly smoke passed.
- World refresh, actual trade execution and save rollback of generated
  quantities still outstanding; past economic transactions are not undone.
- Test game closed, economy profile restored to absent, original four
  save slots unchanged.

### Phase 3 follow-up: loot generation research

- Mapped shared opportunity generation and all five direct consumers.
- Identified generated-container ery.mx call site and character vs
  non-character container distinction; documented exact fingerprints
  and exclusions in docs/loot-generation.md.
- No loot setting installed yet. Next: scoped non-character container
  stack rules, actual insertion tests and disposable world integration.

### Phase 3 checkpoint: scoped container loot

- LootPlugin 0.1.0 adds currencyPercent, ammoPercent and
  consumablePercent. Conservative 13-ID allowlist; no global RNG or
  NPC equipment changes.
- Exact ery.mx generation-call transpiler installed. Native opportunity
  generation and insertion passed 10 cases in five detached contexts,
  with unchanged templates, flags and character/no-container results.
- Combined loot/economy/stock/restock and 594-sample firearm matrix
  passed. Zero build warnings/errors. Actual world generation and
  save/reload remain pending.

### Phase 4 checkpoint: crafting skill and quality

- CraftingPlugin 0.1.0 adds skillRequirementPercent and
  firearmQualityEffectPercent, 25..200.
- Eight firearm configurations passed actual recipe and native
  eligibility tests; 64 outputs across both profiles. Input quality,
  stacks and leftovers unchanged. Null-actor generation isolated.
- Full 594-sample firearm matrix passed with crafting enabled.
- Build zero warnings/errors; existing smoke passed.
- Pending material/batch cost, other recipe families, UI/create,
  disassembly and save/reload. Creation-time output stats persist.

### Phase 4 checkpoint: consumable material costs

- CraftingPlugin 0.2.0 adds consumableMaterialPercent, 25..200.
- Scoped Ammo/Medicine multi-unit requirements, unchanged single-unit
  ingredients and native output counts. Null-actor generation unchanged.
- 20 actual recipe cases across two profiles passed; UI slot prefix,
  native tooltip, insufficient material, leftovers and input preservation
  agree. Full visible world UI and save transactions not yet tested.
- 64-result crafting regression and 594-sample firearm matrix passed
  with all three crafting settings. Zero build warnings/errors.
- Next: general melee rules and feat mapping, broader crafting and world
  integration. Do not expose untested controls in the standalone GUI.

### Phase 5 checkpoint: melee category rules

- Shared weapon read plugin 0.7.0, separate melee schema 1.
- Five categories, 12 subtypes, two properties (damagePercent,
  baseAttackAp); category/subtype precedence and no legacy stacking.
- 15 instances / 90 native attack calculations, tooltip and raw
  definition preservation passed. Unarmed and dagger neutral damage
  controls passed. Combined firearm 594-sample matrix passed.
- Build zero warnings/errors, original saves unchanged.
- Pending NPC/world and special attack coverage, feats and editor GUI.

### Phase 6 checkpoint: individual feats

- FeatPlugin 0.1.0, five settings for Ripper prerequisites,
  Shield Arm Strength and Expertise damage cap.
- Native requirement text and eligibility, derived minimum level,
  normal melee/ranged damage and description verified.
- Seven actor cases per profile; 16 level/attack comparisons
  (32 attack calculations); prior melee and firearm regressions passed.
- Existing feat ownership is not modified by production.
- Remaining: specialization and critical cases, actual level-up UI,
  more feat mappings, standalone editor GUI, release integration.

### Standalone editor usability pass

- Replaced spreadsheet-like configuration grids with six sidebar
  pages and individual settings cards, descriptive names, examples,
  numeric controls, explicit customization/default states and
  readable category/caliber/model selection.
- Preserved shared parsers, backups, restore, presets, stale-write
  protection and separate original/modded launch modes.
- Actual control and scope-switching self-test passed, along with
  read-only roundtrip of the prepared game copy.
- Visual preview inspected. No game configuration or save writes
  during the read-only verification. Full release installation and
  gameplay validation remain outstanding.

### Individual weapon editing checkpoint

- Shared read plugin 0.8.0 supports exact named rules (technical ID
  plus visual identifier) and crafted model/caliber overrides.
- Local actual asset catalog: 89 supported named weapons (40 firearm,
  49 melee) and 33 crafted firearm variants. Other weapon families
  remain unsupported. No commercial catalog data committed.
- Editor adds named and crafted caliber selection with original stats,
  damage preview, and inherited values. Portable build and actual
  named/variant control roundtrip passed.
- Nine engine tooltip/AP cases and exact-assembly smoke passed;
  original four saves hash-verified unchanged. Test game closed and
  temporary profiles restored. Automated fresh-install catalog
  generation and broad gameplay integration remain pending.

### Unified Weapons and missing-family checkpoint

- Single Weapons page, group or searchable individual library, basic
  settings first and advanced collapsed. Existing broad overrides
  preserved. 126 predefined assets plus 33 crafted variants.
- Expanded native base damage/AP support: 37 additional assets, 74
  shared ranged attack calculations; all regression comparisons passed.
- Energy/chemical ranges preserve native types; exact ID-less
  disposable launcher override verified. Advanced new-family controls
  withheld pending action-specific tests.
- Portable editor and read-only actual control tests passed; original
  four saves unchanged, test profile restored, game closed.
- Remaining: additional crafted models, special attack execution,
  automated catalog creation and full world integration.

### Expanded crafted model checkpoint

- Fixed misleading "All spears" etc. suffixes in individual names.
- Runtime 0.10.0 adds 49 crafted entries from 59 actual recipe
  outputs; 82 crafted entries total, with representative component
  configurations rather than duplicate magazine/motor choices.
- Verified 59 native tooltip/AP comparisons and all 49 new editor
  controls. Build, exact assembly smoke and portable self-test passed.
- Additional crafted melee variants, special actions and automatic
  first-run catalog generation remain pending.

### Original stats and direct recipe/feat libraries checkpoint

- Local native catalog: 239 feats, 119 crafting blueprints, no errors.
- 273 numerical requirements across 164 feats verified; Expertise
  cap and existing feat eligibility regression passed.
- Exact ingredient and skill settings replace the selected native
  requirement rather than global percentages. Two materials recipes
  and quality-20/60 pistol eligibility verified; unrelated recipes
  and null-actor generation unchanged.
- Editor displays 274 feat fields, 205 recipe fields, recipe/feat
  search and original reference values. Full direct field codec
  roundtrip and representative actual UI controls/reset passed.
- Original weapon reference now includes native tooltip and item
  value, weight, durability/energy. 218 source rows unchanged.
- Portable build/self-test/read-only verification passed. Still
  pending full recipe component samples, output quantities, more
  feat effects/cooldowns, absolute weapon damage, item/merchant/loot
  editing, installation and actual-world DOMINATING testing.

### Direct editing and recipe coverage checkpoint

- Replaced selectable read-only text boxes with non-editable reference
  labels in scroll panels. Crafting and feat controls now use compact
  original-value/custom-value rows, explicit override and reset.
  Default lists contain editable entries; full reference catalog can
  be included optionally, with search result counts.
- Native component-filter sampler builds compatible recipe input sets
  and runs actual generation. 118 of 119 blueprints have validated
  sample requirements and outputs; names of example components and
  all output items shown. Fusion Cannon missing frame/emitter assets
  in installed local catalog, not given invented requirements.
- 485 direct crafting controls. Exact skill overrides tested for 175
  keys (183 comparisons at sample qualities). Absolute output quantity
  per batch implemented for single-output Ammo/Medicine/Grenades/Traps:
  68 exact output comparisons passed with native actor recipe calls.
  Exact ingredient counts extended to the same categories; representative
  ammo/medicine cost and output tests passed. Other ingredient slots
  not exhaustively tested. Multi-output, equipment/disassembly output
  counts remain native.
- Single-damage-type individual weapons now support actual minimum
  and maximum damage, rather than defaulting to multipliers. Exact
  bounds supersede the corresponding scaled bound. Both specified
  bounds must be ordered; a lone bound constrains the other when
  necessary. Multi-type damage and broader groups retain multipliers.
  Native tooltip, ranged, melee, energy and acid calculations passed;
  stored weapon definitions unchanged.
- Portable editor self-test, read-only direct control roundtrip and
  exact assembly smoke passed. Original game/save hashes checked.
- Remaining: individual merchant/item/loot settings, additional feat
  bonuses/cooldowns, multi-damage-type bounds, all crafting component
  combinations, special attacks and full-world/installer validation.

### Recipe interface and equipment cost refinement

- Recipe controls now come first: required skills, output, and a
  compact ingredient list. Fixed components are marked as such;
  optional attachment slots have distinct names. Detailed recipe
  information and component examples are collapsed by default.
- Removed repeated quality-40 labels from weapon cards. A single
  reference note explains the quality-dependent statistics. Shorter
  weapon descriptions and smaller settings cards reduce scrolling.
- Crafting 0.5.0 exposes ten additional multi-unit equipment/device
  costs, reduction-only, preserving the required component identity.
  Includes minigun barrels, scraps, optical fiber, boot soles and TNT
  charge ingredients. Single structural components stay required.
- Boots and Tabi Boots have separate hard-coded sole-count checks.
  Exact-build verified hooks replace only those two constants when
  actor-based crafting is configured; characterless generation is
  unchanged. All ten costs passed 100 recipe calls, including UI
  insufficient-material checks, output count and leftover quantities.
- 495 crafting controls; portable self-test and read-only actual
  editor control tests passed. Installation, broader individual
  item/economy/loot controls and full-world validation remain pending.

### Character progression

- Added a dedicated page with 13 optional settings for starting points,
  level-up amounts and schedules, Expedition specialization rewards,
  and starting attribute and per-skill allocation limits.
- The exact-build plugin changes only native awards and the two
  allocation checks. Existing saves are not modified on load. Reset
  restores future rewards; allocated points remain on the character.
- Isolated native baseline, custom and reset runs matched expected
  results across all 30 Expedition levels. Attribute and skill
  increment/undo, level-up cancel/retry, confirmation after settling
  the pools, unchanged XP and in-memory native save/load at levels 1
  and 16 passed. The real save directory hashes stayed unchanged.
- Portable editor self-test passed, including edited/reset progression
  controls, older preset import, export and restore. Inspected the
  editor at 960×650 and 1210×850.
- Full-world character creation, feat allocation, save/reload and
  DOMINATING validation are not covered by the detached tests.
  See [the progression runbook](docs/progression.md).

### Disposable gameplay and item catalog

- The test runner can redirect the game's save directory to a named
  local disposable session while Steam is closed. The native save list,
  named slot and previous-slot paths all resolved to the test folder.
  An invalid session ID stopped the launch. Real save hashes matched.
- The native item catalog returned 954 installed definitions across
  12 groups. Every accepted definition exposed a distinct library path,
  including 49 without a technical ID. No item overrides or controls
  have been added. See [the item catalog map](docs/item-catalog.md).
- The disposable game reached its menu but could not take desktop
  focus for input. No campaign, DOMINATING or save-slot test is claimed.

### Individual item weight

- Added a searchable Items page. First modded launch builds its native
  catalog automatically, with 954 definitions in the isolated install.
  Original value, stack size, durability and energy are read-only.
- Optional weight changes affect carrying and equipped weight and the
  item tooltip. Native definition fields, crafting value reads, currency,
  independently crafted items and mounted vehicle weight stay original.
- Baseline, modified and reset engine runs passed for three changed items
  and three controls. Detached carried weight changed from 0 to 21 under
  the native rounding rule; reset restored the same original reports.
- Portable editor self-test and the read-only prepared-copy check passed.
  Inspected the Items page at 960×650 and 1210×850. The latest production
  plugin is staged only in the isolated test copy; real save hashes match.
- Other individual item properties and full gameplay load/encumbrance
  testing remain open. See [Items and carried weight](docs/item-catalog.md).

### Individual container loot limits

- The Loot page now searches the 13 supported ordinary items and
  offers optional minimum and maximum stack sizes. Global modifiers
  remain available under a collapsed section.
- Both global and direct profiles passed the ten native-generation
  cases. Limits preserve RNG, native stack caps and quest exclusions.
  Reset reproduced the baseline report byte for byte.
- Existing loot, enemy drops and drop chances are unchanged.
  Full campaign integration and broader loot rules remain open.

### Individual item trade values

- Reviewed and committed the prior agent's individual loot limits
  after both global/direct comparisons and reset passed.
- Items now offers 763 explicit editable base trade values alongside
  954 original item weights. Fixed-value, quest, currency and
  independently crafted items are excluded from price overrides.
- Native trade basket and tooltip are consistent, preserving condition
  and merchant modifiers. Nine detached cases, including a damaged
  knife, passed with combined weight rules. Reset identical.
- Version-3 native item catalog refreshes automatically and fixes
  the original durability reference flag. Portable build/self-test
  and prepared-copy control validation passed.
- Full world trade confirmation, individual merchants, remaining
  item properties, feats, fishing and other special mechanics remain.

### Fishing timing controls

- Added Gameplay page with independent fishing bite-check delay
  and reel-in window. Original averages are 5 and 4 seconds.
- Exact-build native timer hooks preserve randomness and fish
  selection/catch conditions.
- 768 native timer evaluations passed across baseline, custom and
  restored profiles. Portable editor and profile verification passed.
- Full-world fishing, caliber/armor interactions, expanded feat
  effects, individual merchant rules and installer remain outstanding.

### Feat effects and eligibility

- Added nine optional native effect settings across Aimed Shot,
  Rapid Fire, Point Shot, Sharpshooter and Recklessness.
- Sharpshooter can optionally include fully focused assault rifles;
  original eligibility remains unchanged when reset. Numeric
  descriptions update, but the localized weapon-class list remains
  original; the editor explains the additional eligibility.
- The Feats page presents effects and requirements first and moves
  the full original description to optional details.
- Native cooldown objects, AP factors, bonus objects and ten
  focused/unfocused weapon cases passed. Reset matched baseline
  byte for byte. Portable editor and all 283 feat field roundtrips
  passed. In-world attack and cooldown execution remain untested.
- Individual merchants, armor statistics, other feat effects,
  caliber/ammo behavior, installation and full campaign testing
  remain outstanding.

### Psionics

- Added separate Psionics page: 39 abilities, 106 direct controls,
  four school filters and automatic local catalog generation.
- Exact-build native overrides for 37 base AP values, 37 base
  psi costs and 32 independent cooldowns; retain other modifiers.
- Native baseline/custom/reset comparisons and editor profile/control
  tests passed. Reset byte-identical. Nine effective AP calculations
  require an actor, so only their base AP reads were tested.
- Damage/effects, learning requirements, sustained resource
  rules and actual in-world cast validation remain pending.

### Sharpshooter multi-weapon selection

- Six independent weapon category checkboxes, original selections
  marked and resettable. Legacy rifle setting remains compatible.
- Tested sixteen weapon/focus combinations with multiple original
  categories disabled and multiple new categories enabled.
- Original category/focus checks remain in effect for enabled
  original types. Added categories require full focus.
- Native effect report restored byte for byte; editor tests passed
  with 288 feat fields and 106 psionic controls.
- Generalization to other compatible feats remains pending; no
  arbitrary weapon eligibility is claimed.

### Automatic catalog generation and 0.16 release preview

- Added production generation of original weapon, recipe and feat
  catalogs, guarded against active balance profiles; wait for native
  tooltip service initialization before generating.
- Existing isolated development-copy test regenerated 218 weapon
  source records, 239 feats, 119 recipes (118 sampled). Original
  weapon numerical references and feat/recipe identities matched
  the previous catalogs; prepared-copy editor verification passed.
- Added Prepare game copy UI, supported Steam app and hash validation,
  pinned loader download/checksum, separate staging and client guide.
- Release builder and synthetic setup tests passed; preview ZIP
  includes production plugin and editor/runtime only, no commercial
  game files or test runner.
- No official registered Steam installation was found locally. Full
  supported-install preparation, in-world regression and DOMINATING
  campaign validation remain outstanding.

### Individual merchant customization (verified earlier)

- 105 native store definitions and 520 individual merchant controls:
  buy/sell, generated accepted currency, finite purchase limits, and
  100 ordinary positive restock intervals.
- Five detached merchant contexts passed baseline/custom/reset tests.
  Individual factors replace global factors; native difficulty,
  character and currency calculations remain. Store labels derive
  from asset identities, not localized NPC names. Actual campaign
  trades, restocking and item-specific inventories remain untested.

### Setup compatibility (0.17 preview)

- Steam discovery is optional for separately installed game copies.
  Steam library paths still require the matching native app manifest.
  Added GOG registry discovery and manual folder selection for
  legitimate standalone installations. Exact executable fingerprint,
  clean-source, linked-file and unsupported distribution checks remain.
- Synthetic tests verify standalone selection reaches build validation,
  incompatible builds are rejected, nested files copy without changing
  the source, overlapping paths and overwrites are refused, and the
  pinned loader extracts with its expected x86 launcher flags.
- Release build and prepared-copy editor verification passed.
  No genuine supported storefront installation was available locally;
  full setup, launch and storefront integration remain unverified.
  No claim of GOG build compatibility beyond the pinned fingerprint.

### Psionic base damage

- Added twelve direct base range bounds for five abilities, including
  independent cold/mechanical Cryokinesis damage. Original skill
  scaling remains visible and unchanged.
- Twenty native calculations per profile at four skill levels
  passed (60 total); reset byte-identical. Validated range ordering.
- Portable editor self-test and prepared-copy verification passed;
  psionics now lists 39 abilities and 118 editable settings.
- Other psionic effects, sustained costs, armor/ammo statistics,
  broader feat eligibility and full campaign validation remain.

### Individual armor statistics

- 63 predefined armor definitions, 265 direct resistance, threshold
  and penalty controls. Original catalog version 4 generated locally.
- Seven modified values across four native defense contexts passed,
  with matching tooltips, untouched raw definitions and identical reset.
- Existing weight and price rules continued working in the same profile.
  Editor self-test and prepared-copy verification passed.
- Crafted armor, two separate feat raw-penalty checks, actual incoming
  damage execution and ammunition effects remain pending.

### Release preview 0.18

- Rebuilt the portable distribution with the committed direct psionic
  damage and predefined armor controls.
- Portable editor self-test, plugin build (zero warnings/errors), and
  synthetic setup self-test passed. Extracted the completed ZIP into
  a new temporary directory, verified its plugin checksum, and reran
  the portable self-test successfully. The archive contained no game
  files, catalogs, loader or test runner.
- Rechecked saved baseline/custom/reset armor, psi damage and individual
  merchant engine reports with their committed comparison scripts. All
  passed; this revalidates existing evidence, not a new gameplay run.
- Full supported storefront installation and campaign checks are still
  outstanding. No original game installation or saves were changed.

### Final preview 0.19

- Added test-only native DOMINATING difficulty context and completed
  26 engine suites across baseline, combined custom and reset profiles.
  24 reset reports were identical; fishing statistics and the native
  random critical result account for the two exceptions. See
  docs/engine-test-runner.md for scope and remaining campaign checks.
- Refined the editor sidebar, shortened the open-copy and unmodded
  launch labels, moved status above actions to avoid narrow-window
  clipping, and updated the version label.
- All nine editor pages rendered at 960x650 and 1210x850. Portable
  self-test, prepared-copy control checks and setup self-test passed.
  Plugin build completed with zero warnings or errors.
- Built UnderrailBalanceEditor-0.19-preview-96392499.zip. No new
  gameplay mechanics or commercial files were added. Full in-world
  campaign and storefront setup tests remain outstanding.
