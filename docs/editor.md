# Windows balance editor

The standalone editor is a development preview for a previously prepared
working copy of the exact supported Underrail executable. It does not
install the mod loader or modify the original game executable. Run the
editor, choose the prepared game folder, and use the six pages on the
left to adjust the balance.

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
items or past economic transactions. Import/export presets to share
the six modern profiles. Old weapon settings are retained on disk
but superseded when a corresponding new profile is saved.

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
current test copy already has its reference. Automating catalog
creation for a fresh installation remains a release task.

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
