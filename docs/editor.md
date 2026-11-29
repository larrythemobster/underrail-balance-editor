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
