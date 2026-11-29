# Windows balance editor

The standalone editor is a development preview for a separate working
copy of the exact supported Underrail executable. Prepare game copy can
stage the verified mod loader without modifying the original installation.
Choose the prepared game folder and use the pages on the left to adjust
the balance.

Each control has a description, units, allowed range and original or
inherited setting. Enable **Use custom value** to change only that
property; uncheck it to return to the native value or the broader
weapon rule. For weapons, first choose the group, caliber-specific
type or crafted model. Individual models take priority over caliber
rules, and caliber rules take priority over group rules. An inherited
model value may vary by caliber. Absolute weapon defaults depend on
the item; the editor does not invent a universal baseline.

Select **Save changes** to apply the edited profile, or **Play with
changes** to save and launch. Close the game before saving. Use
**Play original game** to bypass the modded launcher. Backups preserve
the previous configuration files; they do not roll back saved game
items, allocated character points, or past economic transactions.
Import and export presets to share your settings. Old weapon settings
are retained on disk but superseded when a corresponding new profile is saved.

Build the portable editor with PowerShell 7:

    ./scripts/build-editor.ps1

The output includes only the editor and Microsoft desktop runtime.
The editor self-test uses temporary configuration files, validates
the same parsers as the engine, tests actual settings controls,
weapon scope switching, default reset, profile round-trip,
preset import/export, backups and stale-write checks. A read-only
verification against the prepared test copy passed. The editor is
not a complete installer, and full-world gameplay and DOMINATING
validation remain outstanding.

The [Character Progression page](progression.md) changes starting points,
future level-up rewards and allocation limits. Each row shows the original
value; reset restores the game's rules for future awards.

The [Items page](item-catalog.md) shows installed items and their original
statistics. If the list is empty, launch once using **Play with changes**.
Close the game and choose **Reload settings**. Search by name or category.
Weight, eligible base trade values and supported predefined armor properties are editable. Other statistics remain read-only.

## Named weapon reference and selection

Firearms now offer Weapon groups, Caliber-specific weapons, Crafted
models, Crafted model + caliber, and Named weapons. Melee offers
Weapon groups, Individual weapon types, and Named weapons. The
individual weapon cards display original native values and a damage
range preview when a damage multiplier is edited. Crafted caliber
examples are Q40, not a universal stat for every crafted item.

The local reference is obtained from the isolated game, not bundled
commercial data. On the initialized isolated gameplay-test copy run:

    ./tests/engine-test.ps1 catalog -ReportPath local-weapon-catalog.json

Copy the resulting JSON into the prepared copy's
BepInEx/config/underrailbalance.weapon-catalog.json. The editor checks
the recorded executable hash, filters to supported families, and
rejects duplicate identities. Without this local reference, crafted
caliber rules still work but named choices are unavailable. The
current test copy already has its reference. The production plugin now generates these catalogs on first modded launch; manual generation is only a development diagnostic.

The catalog is read-only metadata and is excluded from balance
profile import/export and backups. The nine named/variant native
tooltip/AP comparisons passed, as did portable-editor self-test and
read-only UI control roundtrips against the prepared copy.

## Unified weapons page

Choose Weapon groups for a broad balance change or Individual weapons
to search the combined named/crafted library. Basic settings are
displayed first. Show advanced settings reveals the remaining
supported controls. New weapon families currently expose damage and
base attack AP; other action-specific controls are not claimed as
validated. Existing older subtype/model rules remain accessible if
already configured, and are preserved on save. No conversion or
discarding of existing rules is performed. Resetting Weapons resets
both underlying profiles after confirmation.

The local catalog contains 126 predefined assets and 33 crafted
firearm/caliber examples. Extra crafted families and special weapon
actions still need dedicated mapping. Portable self-test and read-only
verification of expanded weapon controls passed.

## Direct recipe and feat libraries

The local balance-catalog command enumerates 239 visible native feats
and 119 blueprint classes. Feats display native descriptions,
requirements, minimum-level metadata, veteran and DLC information.
164 enabled/purchasable feats expose 273 direct numeric requirements
through their own native j0 overrides, plus the existing Expertise cap.
The runtime clones the returned requirement list and its affected
numeric requirement objects. The exact game build is required; nonnumeric
requirements, alternative skill lists, base/effective checks and native
eligibility logic are preserved. Existing older feat settings remain
supported; direct requirements take precedence. Feat bonuses and
cooldowns other than Expertise are not yet generalized.

The Crafting page shows each blueprint's description, original slots,
optional ingredients, batch multiplier, maximum batches and disassembly
flag. Exact ingredient-count overrides are scoped to Ammo/Medicine
recipes and a nonnull crafting actor. Existing native generation and
output sizes remain unchanged. Exact skill overrides replace a named
skill only if the native requirement table contains it. The catalog
currently has verified skill/output examples for Chemical Ammo, Advanced
Health Hypo and four firearm blueprint families. Equipment examples
sample frame quality 20/40/60 with native other components. Other recipes'
component-dependent final requirements are not yet catalogued. Global
crafting modifiers are in a separate advanced library entry.

Direct settings remain in the existing schema-1 files:
    feat.cln.ability.0=7
    feat.cln.skill.2=30
    recipe.drk.ingredient.blood=2
    recipe.c8n.ingredient.vial=5
    recipe.ezh.skill.Mechanics=25

The editor round-trips 274 feat controls and 205 recipe controls.
The actual game tests compare all 273 configured feat prerequisites,
all unrelated/nonnumeric requirements, exact material counts, and
Pistol Mechanics 25 at Q20 and Q60 with 30 Mechanics actors. The generic
material path is tested on two representative recipes, not every
recipe slot. No output quantity edits or arbitrary feat-effect edits
are claimed.

The Weapons page now shows native original weapon tooltip text plus
base item value, weight, maximum durability and energy capacity where
available. Original tooltip catalog refreshed with schema-only weapon
profiles to avoid showing modified stats as vanilla. The 218 source
rows match the previous source count. Display remains reference-only
for unimplemented fields. Crafted examples are Q40; actual components
vary. Absolute weapon damage bounds, per-item economy/loot, broader
recipe controls and full-world integration remain outstanding.

## Editor refinement

Crafting and Feats use compact rows with original values, visible
numeric controls, an explicit override checkbox and reset button.
Original descriptions and statistics are labels, not selectable
text inputs. The lists default to editable entries; use the
optional inclusion checkbox for the full reference catalog.
Recipes display original ingredient quantities, named sample
components, skill requirements and every output. 118 blueprints
have valid samples; Fusion Cannon remains unavailable because its
required parts are not in the local assets. Original values depend
on the actual sample components. Single-range individual weapons
offer minimum and maximum damage directly; broader group and
mixed-damage changes still use multipliers. Global controls remain
available under advanced entries.

## Production catalog generation and release preview (0.16)

The production plugin now generates weapon and balance catalogs during
the native startup update, without the test pipe or EngineTestRunner.
It waits for the tooltip service, and refuses generation when any
nonempty balance profile could affect original reference values.
Existing catalogs are preserved. The generated reference files remain
local to the prepared game copy.

Tested on the existing isolated development copy: 218 weapon source
records with matching native numerical reference values, 239 visible
feats and 119 recipes (118 sampled). The original profile files were
restored and the editor's prepared-copy verification passed. This was
not an end-to-end official Steam installation test.

The editor now has Prepare game copy. It locates registered Steam
libraries or accepts an explicitly selected original Steam folder,
checks app ID and executable fingerprint, refuses known unsupported
distribution markers and links, downloads the pinned loader, checks
its SHA-256 and x86 launcher format, and stages the plugin in a new
separate destination. The original source is read-only. It does not
launch the game automatically. Failed setup reports its unique staging
folder. Existing destinations are refused.

The release builder packages the editor, bundled Microsoft desktop
runtime, production plugin with checksum, and START HERE guide. It
does not package the game, catalogs, test runner or loader. The loader
is downloaded from its pinned official release during setup.

    pwsh -NoProfile -File scripts/build-release.ps1

The setup self-test rejected a synthetic unsupported Steam build,
non-Steam source and invalid loader archive. It verified the actual
pinned archive extraction, x86 launcher flag and non-overwrite behavior.
The portable editor's full self-test passed. Complete preparation from
an actual registered Steam installation and full campaign validation
remain pending. No registered Underrail Steam app manifest was found
on the development PC; the existing local installation has an
unsupported distribution marker. It must not be used to validate the
official Steam installation workflow.

### Setup 0.17

A manually selected legitimate standalone installation no longer
requires Steam metadata. Steam library paths retain manifest
validation. GOG registry discovery is best-effort; all sources
must match the exact supported executable and pass the clean-source
checks. This is not confirmation that another storefront's
executable has the same fingerprint. Synthetic tests cover
source validation, nested file copying, collision and overlap
protection, and verified loader extraction. Full setup on a
genuine supported installation remains pending.
