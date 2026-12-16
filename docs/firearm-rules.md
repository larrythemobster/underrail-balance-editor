# Experimental firearm balancing rules

The existing reversible 5mm pistol read hooks now accept a versioned
multi-rule profile. Only the shared, mapped normal attack damage and base AP
reads are in scope. The new profile is opt-in, and all unspecified properties
stay vanilla. The code is still experimental; live validation of other
weapon families is pending.

Create BepInEx/config/underrailbalance.firearms.cfg in the isolated working copy:

```ini
schemaVersion=1

[category:pistol]
damagePercent=125
baseAttackAp=14

[subtype:Pistol_5]
damagePercent=150
baseAttackAp=12

[category:smg]
damagePercent=110

[subtype:AssaultRifle_762]
baseAttackAp=20
```

These are examples, not recommended default balance values. No profile is
enabled by default. All names are case-sensitive. The exact subtype overrides
only fields it specifies; absent fields inherit the category. Damage percent
100 cancels inherited damage scaling. AP is absolute base AP (not final AP).
Damage percent accepts 25-300 and base AP accepts 1-50. Duplicate, unknown,
empty or out-of-range sections reject the entire profile. Only a single
mechanical damage range is scaled; ambiguous ranges remain unchanged.

| Category | Selectable subtypes |
| --- | --- |
| pistol | Pistol_5, Pistol_762, Pistol_9, Pistol_44 |
| smg | Smg_5, Smg_762, Smg_86 |
| assaultRifle | AssaultRifle_762, AssaultRifle_86, AssaultRifle_9 |
| sniper | Sniper_762, Sniper_86, Sniper_127 |

These are caliber/subtype selectors, not individual model selectors. Energy,
chemical, melee, shotgun, heavy and special weapons are deliberately excluded
until mapped and tested. The original predefined Jackknife/Boning Knife
schema-2 profile stays independent. If the modern firearm file exists, it
supersedes the old pistol file (including an empty modern profile); they never
stack. Remove the modern file to restore legacy profile behavior. Restart the
game after edits. No saved definition is modified by these read hooks.

## Validation

The existing executable SHA-256/MVID and verified method IL mappings remain
unchanged. The new parser tests category inheritance, field overrides, missing
fields and invalid profiles. Separate exact-assembly probe processes exercise
legacy and modern profiles, install all four mapped transpilers and test actual
game definition types for all 13 included subtypes plus unaffected Knife and
Pistol_Laser. These probes verify mechanical bounds, AP and unchanged original
values; they do not run attacks or load game assets.

Live startup in Anode confirmed the new production plugin installed all
13 configured subtypes and logged the legacy-profile precedence warning. The
game reached its main menu. The subsequent connector input call was blocked;
no new live tooltip/combat results are claimed for this revision. Prior 5mm
combat, crafting and rollback evidence is in pistol-mod.md.

Next: load ubetest with the modern profile and verify Hawker override,
then generate and inspect representative SMG, assault rifle and sniper items,
including normal shots, burst/special attacks where applicable, NPC use,
merchant/loot generation and save rollback. Add individual model matching,
critical chance/damage, range and accuracy only after tracing their read
paths. Do not ship this as fully validated support.

## Live recipe catalog verification

The modern production profile was loaded in Anode. The existing saved Q60
Hawker displayed 23-37 mechanical damage and 10 base AP (175%, absolute AP
10). The test-only fixture now accepts the marker value "catalog", which
constructs each frame/barrel combination at quality 40 using the real game's
recipes and logs the actual weapon tooltip. Snipers use the ordinary scope.
It does not insert items into the inventory or modify any saves.

Use this specific temporary test profile to reproduce the catalog check:

```ini
schemaVersion=1
[category:pistol]
damagePercent=125
baseAttackAp=14
[subtype:Pistol_5]
damagePercent=175
baseAttackAp=10
[category:smg]
damagePercent=125
[category:assaultRifle]
damagePercent=125
[category:sniper]
damagePercent=125
```

Build and install the separate PistolGameplayFixture in the isolated game
copy, write "catalog" into its enable marker, launch via Anode, load Modtest,
and hover a weapon. Verify the fresh BepInEx log with:

```powershell
./tests/verify-firearm-catalog.ps1 -LogPath <fresh LogOutput.log>
```

All 33 valid recipe outputs were checked against the stored mechanical damage
bounds and AP using the exact configured rules. Every one matched, covering
all 13 firearm subtypes. Invalid frame/barrel pairings did not produce an
item. This establishes actual asset-backed recipe and tooltip behavior;
normal shots, burst attacks, NPC behavior, and AP overrides for non-pistols
are not yet verified in live combat.

| Family | Recipe outputs | Observed model family keys |
| --- | ---: | --- |
| Pistol | 9 | pistol.1 Hawker; pistol.2 Hammerer; pistol.3 Neo Luger; pistol.4 Falchion |
| SMG | 7 | smg.1 Jaguar; smg.2 Steel Cat; smg.3 Jackrabbit; smg.4 Impala |
| Assault rifle | 9 | rifle.1 Marauder; rifle.2 Huszar; rifle.3 Hornet; rifle.4 Chimera |
| Sniper rifle | 8 | sniper.1 Corsair; sniper.2 Harbinger; sniper.3 Reaper; sniper.4 Spearhead |

The serialized visual-model getter bk3.a3 (token 060089DE, IL SHA-256
f2c628b39c5cbf77aac3565ff7a6980da3f8bf421b1b1fbb49bcd7c91ecee85f)
returns the model key; the next numeric segment identifies caliber and
sniper keys also carry a scope segment. These are candidates for stable
model selectors, not yet implemented. Confirm enhancement suffix handling
and whether unique/predefined weapons share keys before enabling such rules.

Fixture removed after the test; all four original save slots were verified
unchanged against their backup. Full raw catalog evidence is local only.

## Individual model rules (plugin 0.3.0)

Schema 1 now accepts a model selector for any of the 16 named families in
the catalog table above. Rules resolve per field, in order: category,
subtype, model. For example:

```ini
schemaVersion=1
[category:pistol]
damagePercent=125
baseAttackAp=14
[subtype:Pistol_5]
damagePercent=150
baseAttackAp=12
[model:Hawker]
damagePercent=200
[model:Reaper]
baseAttackAp=27
```

This profile doubles Hawker mechanical damage, retains 12 base AP for 5mm
Hawkers and 14 for 7.62mm Hawkers, and sets Reaper base AP to 27. Other
pistols inherit their category or subtype. Model rules apply to supported
calibers of that model; they are not exact model/caliber pair selectors.
Model aliases are case-sensitive, including spaces in Neo Luger and Steel Cat.

Matching uses verified bk3.a3 and bk3.a5 getters, the known compatible
frame/caliber pairs, the exact subtype, and a recognized optional sorted
enhancement suffix. A populated technical ID excludes the item from the
model rule (existing category and subtype rules still apply). Unknown or
malformed visual keys fall back to the broader rule. No definition is
modified. Suffix matching is conservative; unrecognized combinations
fall back to broader rules rather than guessing.

Synthetic tests cover precedence, model-only profiles, valid suffixes,
malformed keys, incompatible subtypes and predefined exclusion. The
exact-game probe verifies model matching through real definition getters,
mechanical damage and inherited AP, plus a Reaper AP override.

Live validation: production plugin 0.3.0, without the fixture, loaded the
existing ubetest slot via Anode with the example profile above. Q20 Hawker
showed 20-34 damage and 12 base AP; Q60 showed 26-42 and 12 base AP.
Local screenshots: model-q20.png and model-q60.png. Actual attachment
variants and unique-item identity behavior have not yet been exhaustively
tested in gameplay. Non-pistol combat and special attacks remain pending.

## Non-pistol live combat checkpoint

The separate opt-in fixture now accepts marker value "combat". It creates
Q40 Jaguar (5mm), Marauder (7.62mm) and Reaper (7.62mm) using actual recipes
and inserts each with ten ordinary rounds into Modtest's disposable inventory.
No production code or save data is changed by this fixture operation.
Test profile: SMG 200% damage / 8 base AP; assault rifle 200% / 10 base AP;
sniper 200% / 20 base AP.

Live Jaguar combat against an ordinary Rathound:
- Six single shots consumed seven AP each (50 -> 43 -> 36 -> 29 -> 22 ->
  15 -> 8), and a later single shot consumed one round.
- Burst attack cost was 21 AP (51 -> 30 in the observed sequence), and the
  final three loaded rounds were discharged.
- All observed Jaguar attacks missed. No actual hit damage is established.
  The test character's displayed normal hit chance was 41%, burst 28%.
- Marauder and Reaper were generated and loaded; their live shots remain
  outstanding. Do not mark their combat behavior as verified.

Screenshots are retained locally as smg-actual-shot*.png, smg-close-shot.png,
smg-burst-aim.png and smg-burst-result.png. The four original save slots
matched their backup hashes; no test save was written. Next, use a suitable
disposable high-Guns character or a test-only skill setup to improve hit
probability, then capture damage and AP for all three weapons. Keep test
equipment and skills outside the production plugin.

## Extra firearm statistics (0.4.0)

Modern profile sections may also specify base targets:
- criticalChance: 0..100 percent.
- criticalDamageBonus: 0..500 percent extra damage on a critical hit.
- precisionBonus: -100..100 percent weapon precision (not final hit chance).

The same category/subtype/model precedence applies per field; absent fields
stay vanilla. These are runtime reads, not changes to the weapon definition.
In 0.33, recognized crafted pistols, SMGs, assault rifles and sniper rifles
retain native attachment differences relative to their original Q40 catalog
reference at category, subtype, model and variant scope. Sniper references
include the mandatory standard scope; switching scopes can change the
displayed result. Named items retain exact overrides. Rapid reloader AP
reductions are percentages of the customized AP, not the reference AP.
Historical customized reloader rates may be ambiguous because the native
definition stores the resulting AP rather than the original percentage;
the configured and vanilla rates are preferred when consistent with the
stored result.
Critical calculations can use either the weapon getters or the serialized
character offense cache. Both combat paths are patched; the cached path
adds only the difference between modified and original weapon values.
The underlying cache remains unchanged. Character-wide bonuses and
target defenses continue to apply. The separate character-stat display
and special attack-specific consumers have not been audited. Positive
precision remains subject to vanilla movement/close-range/skill penalties.

Exact mappings: bke.ai (06008980), bke.y (06008982), bke.ab (06008993),
dcu.a0 (06009C95), dcu.am (06009C9B); reviewed read sites cq4.g,
euf.a (06009D27, 06009D2B and 06009D28). Optional extra transpilers are
installed only if a profile requests these properties. Failed install
rolls back the firearm patch group rather than accepting partial rules.

Engine test: Q40 Hawker chance 0, bonus 150, precision -20; Jaguar,
Marauder and Reaper chance 100, bonus 200, precision +25. Actual forced
critical midpoint damage vanilla -> modified: 30->38, 20->30, 41->62,
110->147. Both direct and cached paths agree. Natural critical results
with zero added chance matched 0/100 test settings. Engine precision
-0.2/+0.25/0/0; the last two positive bonuses are suppressed by existing
movement penalties. Hawker hit chance fell from .95 to .80. Stored
weapon values and cached offense values were unchanged. These are
detached engine calculations, not full attack action or save tests.

## Maximum range (0.39)

The preferred optimalRangeTiles and maximumRangeTiles fields take actual
distances from 1 to 100 tiles, with up to two decimal places. More
specific selectors override inherited settings. Legacy percentage fields
remain supported. When a section has both, the tile value wins.

The legacy maximumRangePercent field accepts 25 to 300; 100 is the
original value. It is inherited through category, subtype, model and
individual weapon selectors. It scales the native maximum independently
of optimalRangePercent. The adjusted optimum cannot exceed the adjusted
maximum. Both controls are visible by default in the editor.

The maximum getter itself is not patched. MaximumRangePatch replaces
fingerprint-checked reads in targeting, navigation, AI, weapon stat
presentation and combat calculations, preserving native classification
sentinels and construction reads in c4r, eg3 and cfm. No stored weapon
range is mutated. Native vision, line of sight and special attack-specific
limits remain in force. Matching NPC weapons share the same overrides.

### Rapid Fire and Point Shot (0.42)

On Steam 1.3.1.2 (MVID `36eb253f-6e79-4887-af36-33cd9f957ba4`),
the x86 detour for the instance signature `double l9(cnm, double)` inserted
a return buffer before the context argument. With a maximum range configured,
the native accuracy query could fail at `cnm.b8()` before firing.

Keep both overrides of `bon.l9` native. The seven verified callers use a
managed adapter that scales only the distance beyond two tiles by the ratio
of original to edited maximum range. Both denominators retain the native
one-tile floor. The game still applies the limits and specialization.
At six tiles, a maximum of 10 gives a Rapid Fire multiplier of 0.736;
a maximum of 16 gives 0.835. These are multipliers, not final hit chances.

`tests/run-live-stealth.ps1 -Rapid` checks the native combat action in a
disposable campaign. Use `-Mode vanilla` for the original range, or
`-Attached` for a crafted pistol and custom AP rules. The repeated shot
advances the cooldown clock, not the combat turn.

## Optimal range (0.5.0; original implementation)

The modern profile supports optimalRangePercent from 25 to 300. This scales
the weapon's original optimal range, not its maximum targeting range. A
value of 100 leaves the original getter unchanged. Other values are capped
at the original maximum range; a zero original optimal range uses the
maximum as the scaling baseline. No serialized definition is changed.
Only the reviewed weapon tooltip and ranged accuracy read sites are
patched, using bke.h (0600897A) and bke.ad (06008978) as the original
optimal/maximum range getters. The original skill, distance, movement and
minimum/maximum hit chance logic remains intact. The separate character
stat panel and maximum-range target selection, movement and AI logic
remain unmodified.

Live engine range regression on Q40 representative firearms:
- Hawker: 150%, optimal 7 -> 10 (capped at maximum 10); hit chance at
  distance 10 changed .65 -> .82.
- Jaguar: 50%, optimal 6 -> 3; hit chance at distance 9 changed .64 -> .46.
- Marauder: 125%, optimal 10 -> 12.5; accuracy at the sampled distances
  remained unchanged, including the range-factor floor at distance 14.
- Reaper: 75%, optimal 14 -> 10.5; range factor at distance 14 changed
  .76 -> .62, and hit chance .46 -> .32. At distance 20 the hit chance
  floor masked the change in range factor.

The range verifier passed all four cases. A combined profile enabling
damage, AP, critical chance, critical bonus, precision and optimal range
passed the entire 594-sample damage/AP regression matrix and produced
the expected forced critical damage for all four representative firearms:
Hawker 38, Jaguar 60, Marauder 123, Reaper 294. Tests are detached engine
calculations, not full world actions. Maximum range is intentionally not
exposed: assembly review found numerous targeting, action, movement and
AI reads plus crafting reads, which need separate classification.

## Reload, burst and magazine follow-up (assembly research only)

The following methods were identified in the mapped game assembly. These
are candidates, not implemented settings or engine-tested features.

| Definition getter | Token | Serialized field | Reviewed consumers |
|---|---|---|---|
| bke.r (reload multiplier) | 06008991 | WI:RAC | cq4.g (2), a6u.cl (4) |
| bke.s (burst precision) | 06008995 | WI:BP | cq4.g (4), c91.a (1), d54.a (1) |
| bke.d (extra burst rounds) | 06008997 | WI:EB | cq4.g (4), c91.c (2), d54.a (2) |
| bke.f (magazine capacity) | inspect separately | WI:M | loading, capacity and crafting paths |

- Normal burst penalty c91.a (0600B200) and pistol burst penalty d54.a
  (060083F0) compute clamp(distance / maximum range, .15, .75), subtract
  burst precision, then clamp to .05..95 (fractional .05..0.95).
- Normal burst count c91.c (0600B201) starts at five rounds, incorporates
  feat, specialization, weapon and status-effect bonuses, and floors
  the result at one. Pistol burst d54.a (060083F2) has a different base
  and only adds positive weapon extra-round values. Its semantics must
  not be conflated with normal burst. Shotgun burst uses separate paths.
- a6u.cl (0600BCAC) reads reload multiplier for explicit weapon and
  actor/current-weapon targets. Preserve actor and ammo modifiers.
  This is distinct from a6u.te; trace the inherited action cost/time
  consumers before choosing a public setting name or claiming AP effects.
  Reload-current dg4 and reload-explicit a4o use as3.v for base costs.
- eoj(efk, object, object) implements cnm and can supply a detached actor,
  item and target to action calculations for runner validation.
- Magazine capacity is serialized separately from loaded rounds; testing
  must cover loading/unloading, reverting capacity with a full magazine,
  and save/reload. Do not simply modify the stored definition.

Next implementation: scoped burst read sites, actual engine penalty/count
comparison using detached contexts, and ammo/AP integration checks.
No new runtime patches were installed for these findings.

## Burst and reload rules (0.6.0)

Three additional optional per-field overrides use the same selector
precedence:
- burstPrecision: -100..100, base percentage-point weapon burst
  precision, not final hit chance. The engine retains its penalty caps.
- extraBurstRounds: 0..10, base weapon extra-round property. This
  is NOT the total burst count; feats/status effects and attack-specific
  base rounds remain intact. Does not grant the burst ability.
- reloadCostPercent: 25..300, base multiplier of the weapon
  reload cost. The engine retains actor/ammo multipliers and rounding.

Runtime-only reads at the mapped normal burst and pistol burst
calculation sites, reload action multiplier, and weapon tooltip.
Shotgun burst is outside the currently supported firearm families.
Reload action c3n.afh uses hi * cl; both explicit-weapon and current-
weapon reload were verified with detached contexts. The latter uses a
detached c5x/amc actor wrapper and does not attach it to the world.
No weapon definition fields are modified.

Q40 controlled engine comparison:

| Model | Burst precision | Extra rounds | Burst count | Penalty at half max range | Reload multiplier | Reload AP (both routes) |
|---|---|---|---|---|---|---|
| Hawker | +20% | 2 | 3 -> 5 | .50 -> .30 | 50% | 15 -> 8 |
| Jaguar | -15% | 3 | 5 -> 8 | .50 -> .65 | 150% | 15 -> 22 |
| Marauder | +30% | 1 | 5 -> 6 | .50 -> .20 | 80% | 15 -> 12 |
| Reaper | unchanged | unchanged | not applicable | not applicable | 200% | 15 -> 30 |

Pistol burst numbers exercise the capability calculator, not proof the
character has that capability unlocked. Both reload routes agree. The
test runner also checks the scaled action-resource value, not an actual
ammunition deduction. Full action execution, ammunition consumption,
and reload/save/reload testing remain outstanding. Combined profile
passed 594 deterministic damage/AP samples across 99 weapon variants
and the existing critical damage checks; Jaguar/Marauder combined burst
AP changed from 30/39 to 24/30. No magazine capacity changes are exposed.

## Named weapons and crafted caliber variants (0.8.0)

The shared runtime read patch now accepts these additional selectors:

```ini
[weapon:wep.beretta99@Weapon.Beretta99]
damagePercent=150
baseAttackAp=9
criticalChance=25
[variant:Hawker@Pistol_5]
damagePercent=200
baseAttackAp=7
```

Named rules use the exact technical ID plus visual identifier, compared
ordinally. Three crowbar assets share a technical ID, so the visual
identifier is required to distinguish them. Weapon rules are confined
to the supported firearm or melee subtypes in the corresponding
profile. Named definitions override subtype and category rules.
Crafted variant rules override model, subtype and category per field.
The shared read hooks do not edit the underlying definition. Existing
profile syntax remains compatible; schema stays 1. Named-only profiles
install the read patch even without any group settings. Firearm/melee
file size limits are now 32 KiB.

The native catalog command enumerated 141 weapon assets, obtained 126
weapon definitions with subtypes, and generated all 33 supported
crafted firearm/caliber pairs at quality 40 without optional upgrades.
89 named definitions have supported subtypes and a usable exact
identity (40 firearms, 49 melee). Unsupported families (crossbows,
shotguns, energy/chemical firearms, heavy weapons, thrown weapons,
natural/unarmed attacks) are not exposed by this feature. The local
catalog is not committed or distributed as a game asset.

Verified nine actual-engine cases under a combined group/model/variant/
named profile. The regular Bieretta 99 and refurbished variant remain
independently addressable; Super Steel Crowbar changes independently
from TiChrome and Tungsten Crowbars despite the shared technical ID.
5mm Hawker 11-19 -> 22-38, AP 16 -> 7; 7.62mm Hawker 11-28 -> 14-35,
AP 20 -> 12 (inherits group and model). Neo Luger inherits the group.
Balor's Hammer 100-200 -> 150-300, AP 30 -> 15. Named Bieretta 99
critical chance 25% verified in native tooltip. All nine actual
tooltip/AP comparisons passed, with unchanged raw definitions.
Existing exact assembly and synthetic smoke checks passed. Actual
damage execution and every named item/property combination have not
been tested; no expanded family coverage claimed.

## Simplified weapons page and expanded base statistics (0.9.0)

Firearm and melee configuration files remain separate internally, but
the editor now has one Weapons page. Its two views are Weapon groups
and Individual weapons. Individual weapons combines named items and
crafted caliber variants, searchable by name, caliber and family.
Existing subtype/model-only overrides are retained and displayed as
existing broad rules, rather than offering them as new editing modes.
Advanced settings are collapsed by default. Reset this page resets
both weapon profiles, with confirmation and the usual backup.

The original local catalog now exposes 126 predefined weapon assets
(including the exact ID-less 84mm DRL) and 33 existing crafted firearm
variants. Added groups: shotguns, crossbows, energy/sonic weapons,
chemical pistols, machine guns/miniguns, grenade/rocket launchers.
The enum also contains fusion cannon and other subtypes without
catalogued assets; these are not claimed as individually validated.
The fusion group is hidden unless an existing rule uses it.
For the new weapon families, only base damage and attack AP are
offered as new settings in the editor. Native energy and chemical
damage types are preserved; mixed energy/heat ranges scale separately.

The 37 additional actual weapon definitions were tested using the
native tooltip, base AP calculator and shared ranged calculation with
forced normal hit, fixed midpoint and a controlled ammo argument.
Both profiles yielded 74 calculated attacks total. All exact range,
damage-type, midpoint and AP comparisons passed; stored definitions
remained unchanged. A separate exact disposable launcher selector
matches only the known subtype and visual ID when technical ID is
absent. Existing mechanical weapon behavior is preserved.

This verifies base statistics, not every action implementation.
Actual shotgun pellet resolution, special ammunition effects, burst
execution for heavy weapons, rocket/grenade splash and backblast,
world AP deduction and save/load still need integration tests.
Newly supported crafted families have group rules but do not yet have
individual model/caliber references. The current catalog is derived
from local assets, not a complete catalog of every scripted or
generated weapon. No changes to enemy counts or quest logic.

## Additional crafted models (0.10.0)

A separate crafted selector identifies recipe definitions by subtype and
the verified model portion of the visual key; it never matches a
predefined item with a technical ID. Added five crossbows, twelve
standard/combat shotgun barrel variants, three energy pistols, three
chemical pistols, eight LMG model/caliber combinations, four miniguns,
eight grenade launcher barrel variants, five rocket launcher models
and one steel sledgehammer. Rocket mechanisms, LMG magazines and
minigun motors are grouped within the model where appropriate. This
adds 49 library entries to the previous 33 crafted firearm variants.

The catalog command generated 59 actual quality-40 recipe outputs
from compatible component combinations. The crafted-check suite
compared each against a schema-only baseline and group rules at 150%
damage/AP17, with nine crafted selectors at 200%/AP13. Eleven instances
matched the exact selectors (three Sting firing mechanisms); 48
inherited the broader rules. Every tooltip damage type/range and
native base AP matched; raw definitions stayed intact. Portable
editor tests round-tripped all 49 additional controls without writes.

The library now lists individual weapon names without misleading
"All ..." group suffixes; type remains searchable and visible in the
selection description. New crafted examples use quality 40 and
representative components, not fixed universal weapon stats.

Limits: other crafted melee materials/models, special ammo, full
shotgun pellet resolution, explosive splash/backblast and complete
world action execution still require dedicated coverage. Catalog
generation remains a local test command, not a first-run installer
feature. No commercial asset catalog is committed.

## Absolute damage bounds (0.11.0)

Individual named weapons and crafted variants accept damageMin and
damageMax, each 0..1000. Both fields, when set, must be ordered.
The runtime applies exact values only when the native definition has
one damage range, preserving the native damage type. An unset bound
retains its inherited multiplier/vanilla value, constrained to avoid
an inverted range. Multi-type and group rules continue to use
damagePercent. Individual crafted-model absolute bounds intentionally
replace quality-dependent base damage when configured.

Verified exact named and crafted tooltip ranges, actual normal
melee hit calculations for Balor's Hammer, fixed-roll normal
ranged calculations for 5mm Hawker, Phase Gun and XAL-001. Unrelated
weapons and underlying native definitions remained unchanged.


## Quality-relative individual bounds (0.12.0)

Existing schema-1 generated-model damageMin/damageMax settings retain their
entered values but are interpreted as targets at the local vanilla Q40
reference. At read time each native damage bound is independently multiplied
by target/reference, rounded to nearest with midpoint away from zero.
A zero reference uses a native delta instead of division by zero.
Predefined named definitions retain exact overrides. Unset bounds retain
native/inherited behavior; ordered results and damage types are preserved.

The production plugin binds only configured crafted selectors to the
original locally generated weapon catalog and rejects missing or invalid
references rather than silently falling back to fixed damage. Profiles and
game definitions are not rewritten. The original catalog is not distributed.

Synthetic fixture covers legacy-profile loading, matching models, separate
bound scaling, missing references and unchanged native stored damage.
Native multi-quality verification remains required before customer release.
