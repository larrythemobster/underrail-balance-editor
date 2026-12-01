# Individual feat rules (FeatPlugin 0.1.0)

Independent opt-in BepInEx/config/underrailbalance.feats.cfg:

```ini
schemaVersion=1
ripperDexterity=7
ripperWill=4
ripperSkill=30
shieldArmStrength=6
expertiseDamageCap=8
```

These are deliberately varied test values, not final balance.
Unspecified fields retain native behavior; invalid profiles are rejected.

| Setting | Native | Range |
|---|---:|---:|
| ripperDexterity | 10 | 3..18 |
| ripperWill | 5 | 3..18 |
| ripperSkill | 50 | 0..160 |
| shieldArmStrength | 8 | 3..18 |
| expertiseDamageCap | 20 | 0..40 |

Ripper retains the Melee OR Throwing requirement, base-stat checks and
native DLC/purchase eligibility. Shield Arm retains the native Strength
check. Only selected requirements in newly returned native lists are
replaced. Minimum level metadata follows the original derived-level
formula; the game's cached level is initialized normally after startup.
Existing feats are neither removed nor granted. This does not alter
Ripper or Shield Arm's combat effects.

Expertise changes the cap in the native noncritical melee and ranged
calculations and description. Character level limit and specialization
contribution are preserved. Original static field remains 20. This is
the base cap before specialization, not a cap on total attack damage.
No direct character or save mutations are performed by production code.

## Exact mapped hooks

- cln.j0 0600A049 IL
  1a91f8885d2043e348aa8aa3f11609b72e7f01c6bea92833d6b33fe01476f280.
- e2c.j0 0600A20F IL
  c25a3cddec323c3ec93df79895c25bb55c0eb5faa62bdd50696775b3172bfeac.
- b6t.at 0600A039 IL
  55e04e5267fa7cbeaab4971c72302350ca21ac877ded4214e36ea958edc34568.
- euf.a 06009D27 and 06009D2B, existing verified normal melee/ranged
  attack mappings. One exact Expertise static-field read in each
  consumer and description is replaced; no global field write.
- ai8.a 06009DE6, ai8.a 06009DEF, awr.oh 0600AB32, bap.oh
  0600AB42 also verified. Requirement constructors and exact types
  are resolved from the pinned assembly.

## Verified detached engine tests

Native requirement text, minimum level metadata and seven actor
cases per profile. Ripper minimum level changed 8 -> 4. At the new
threshold, both Melee and Throwing alternatives pass independently;
one point below each requirement fails. Shield Arm threshold 8 -> 6,
one below fails.

Expertise native normal attack calculations, with and without feat
on detached actors, for melee and ranged at levels 1, 5, 15 and 30.
Vanilla bonus 1/5/15/20, test cap bonus 1/5/8/8. Description changes
20 -> 8; original field remains 20. Test character grant is detached
only. All 16 level/attack comparisons passed, along with combined
15-instance melee and 594-sample firearm regressions.

Outstanding: actual level-up UI, save/load, critical-hit and
specialization test cases, broader feat list and activation/cooldown
rules. No claim of full feat coverage or live purchase validation.

## Generalized numeric prerequisites (0.2.0)

Schema 1 supports feat.<exact feat type>.ability.<index> (3..18)
and feat.<exact feat type>.skill.<index> (0..160). Runtime uses the
pinned executable, verifies the native eligibility paths, patches
only the declared requirement method for configured types, and
clones the returned list and selected numeric requirement objects.
The type and original list index must match the supported requirement
kind. Other requirements remain native. Direct values take precedence
over the older Ripper/Shield Arm fields. All 273 numeric prerequisites
of 164 selectable feats passed the native comparison. Original
descriptions and nonnumeric prerequisites are preserved. This does
not generalize cooldowns, effects or specialization editing.

## Editable feat effects (0.3.0)

Five feats now expose nine additional optional effect settings:
Aimed Shot cooldown; Rapid Fire cooldown and base AP factor;
Point Shot cooldown and base AP factor; Sharpshooter critical
damage bonus and optional focused assault-rifle eligibility;
Recklessness outgoing and incoming critical hit chances.

The hooks verify exact-build native methods and replace only
the corresponding static field reads. No static definition
is mutated. Native specialization, feat ownership and the
other ability requirements remain in effect. Cooldowns are
in five-second game turns and retain the native shared
cooldown entries. The AP factors remain relative to the
normal attack cost. Sharpshooter's new eligibility changes
only that feat's local category check, and retains its focus
requirement. The original pistol, crossbow and sniper branches
are unchanged. Its localized in-game description still lists
the original weapon classes; the editor documents the optional
rifle extension.

    ./tests/engine-test.ps1 feat-effects -ReportPath effects.json
    ./tests/verify-engine-feat-effects.ps1 -Vanilla baseline.json -Modified custom.json -Restored restored.json

Test profile: Aimed Shot 2 turns; Rapid Fire 4 turns, 125%;
Point Shot 3 turns, 75%; Sharpshooter 45% including focused
assault rifles; Recklessness 12% outgoing, 5% incoming.

Native cooldown objects and AP factors, numerical descriptions,
Recklessness effect objects, ten weapon/focus combinations and
unchanged original field values passed. Reset matched baseline
byte for byte. These are detached engine calculations and effect
construction, not completed attacks or campaign-level gameplay.

## Sharpshooter weapon selection (0.4.0)

Sharpshooter now has six independent weapon-type checkboxes.
Pistols, sniper rifles and crossbows default to enabled;
assault rifles, SMGs and shotguns default to disabled.
Unchecking an original weapon category removes the feat's bonus
for that category. Added categories use the existing fully focused
ranged branch. The original conventional-pistol exception and
other original focus rules remain unchanged when enabled.

The previous sharpshooterRifles setting remains compatible.
Only Sharpshooter's eligibility check is affected, not actual
weapon classifications or other feats. Other feats require separate
verification before enabling additional weapon types.

The expanded feat-effects test compared sixteen weapon/focus
cases with pistols/snipers disabled and assault rifles, SMGs,
shotguns and crossbows enabled. Native effect objects, original
categories, cooldowns, AP factors, and reset passed.
Use -WeaponSelection with the expanded verifier for this profile.
The localized in-game weapon-class description remains original.


## Reviewed numeric mapping table (0.5.0)

The first table-driven additions are Bullet Time's base AP reduction and
cooldown and Gunslinger's base AP reduction and initiative bonus. They
patch reviewed static-field reads in the descriptions and native
consumers, preserving the original fields and specialization logic.
Weapon eligibility remains unchanged.

The local read-only script scripts/audit-feat-mappings.py inventories
numeric static fields read by feat descriptions and lists other readers.
For the supported local catalog it found candidates in 166 of 194
selectable feats, covering 327 distinct fields. These are candidates,
not automatically safe gameplay mappings: shared constants and indirect
consumers must be reviewed. Keep its report outside tracked files.

The exact-assembly probe checks Bullet Time's native base AP factor
and cooldown before, during and after patching; Gunslinger's description
values, patched effect method and untouched static fields are also
checked. Full Gunslinger combat and feat weapon eligibility require
additional tests.

## Expanded reviewed mappings (0.23 editor)

Thirteen additional numeric effect fields: Snipe damage, stealth scaling
and cooldown; Versatility effectiveness; Critical Power step, threshold
and bonus; Suppressive Fire accuracy, AP, MP and duration; Spec Ops burst
and grenade cooldown reduction. The exact-assembly fixture verifies
the reviewed method fingerprints, installation, changed description
parameters and preservation of original constants. Full gameplay and
weapon eligibility changes remain unverified and are not represented
as complete.

The optional preset assembly fixture uses the customer's locally
provided preset, locally generated original catalog and recorded
native quality matrix. It does not distribute or commit those inputs.


## 0.25: expanded feat effects and Gunslinger eligibility

Sprint exposes native movement, status duration (seconds), and cooldown
(turns). Pack Rathound exposes carry capacity. Nimble exposes armor
penalty reduction and dodge/evasion bonus. The table-driven mappings
verify the original field values and exact method IL fingerprints; numeric
description parameters use the same overrides as the gameplay consumers.

Gunslinger independently selects conventional firearm pistols, SMGs,
assault rifles, sniper rifles, shotguns and crossbows. The patched feat
consumer checks the equipped category and constructs the AP modifier
with that category, rather than retaining the original pistol-only filter.
The original firearm predicate is preserved for pistols. No weapon is
globally reclassified. Without an override the original code is used.

Disposable native DOMINATING regression (vanilla, modified, restored):
Sprint 30/55 MP, 7/12 seconds, 10/4 cooldown turns; Pack Rathound 50/90;
Nimble 15/25% penalty reduction and 15/40% dodge/evasion. For Gunslinger,
the conventional pistol was disabled and five other categories enabled:
the engine applied a 5 AP reduction and +12 initiative to each selected
weapon. The pistol, laser pistol and knife received neither bonus.
Eight weapon cases were tested using native effect construction and
application to detached actors. Unrelated feat results were unchanged
and the restored report was byte-identical to vanilla.

Run tests/verify-engine-expanded-feats.ps1 with the vanilla, modified
and restored feat-effects report paths to verify this scenario.

Limitations: this does not establish full campaign combat or weapon
switching behavior. Numeric description parameters update, but the
localized eligibility wording is still original. Bullet Time eligibility
and generated armor remain unimplemented.

## 0.29: Bullet Time eligibility, Blitz and Fast Metabolism

Bullet Time's native status effect consumer ejr.in(ll), token
06008D8B, SHA-256
c29c9045a61bc29d1e21f5ef57bbc7564f3858c8434bebf93d0dc151ac5fbff0,
now has optional per-weapon category selection. The reviewed local
gate is replaced with a category check and the original conventional
pistol subtype predicate. The native AP multiplier and existing
specialization, cooldown and minimum AP behavior are unchanged.
No global weapon classifications are changed. Status duration is
unchanged. Numeric descriptions use the configured numeric values;
localized weapon-category wording is still vanilla.

Blitz maximum AP and cooldown patch cn3.a and cn3.bq as well as
bk8.at. Fast Metabolism healing patches b8s.cy and b8s.at.
The native movement conversion, specialization and psi-booster
bonus are unchanged. These three numeric settings passed the
exact-assembly probe and detached native engine calls.

The 0.29 modified DOMINATING regression used eight weapons at
DEX 5/10/15. With conventional pistols disabled and five additional
categories enabled, Bullet Time applied a .6 attack AP factor
to SMGs, assault rifles, sniper rifles, shotguns and crossbows.
Pistol, laser pistol and knife were unaffected. Native status
construction, actual effect application, AP calculations and
the cooldown object were exercised. Blitz returned cap 30 AP
and cooldown 6 turns; Fast Metabolism constructed a .4 healing
effect. This is not a full queued-attack or campaign test.
