# Psionics (0.1.0)

The Psionics page has 39 native abilities across four schools.
It offers 37 base action-point costs, 37 base psi costs, and 32
individual cooldowns (106 settings). Force Emission and Precognition
are sustained abilities with different resource mechanics; only
Precognition's independent cooldown is currently editable.

The exact-build runtime validates native types and declared method
signatures. AP and psi cost changes use a delta from each verified
original base value, retaining context-specific native adjustments.
Cooldown changes clone only matching cooldown objects and preserve
unrelated/shared cooldowns. If a native reduction already removes
a cooldown entry, the plugin does not create a new entry. Changes
apply to matching player and enemy abilities.

The local ability-name/school catalog is generated automatically
at startup. No commercial catalog assets are distributed.
The profile uses psi.<type>.ap, psi.<type>.cost and
psi.<type>.cooldown; absent keys preserve original behavior.

    ./tests/engine-test.ps1 psi-catalog -ReportPath psi.json
    ./tests/verify-engine-psi.ps1 -Vanilla baseline.json -Modified custom.json -Restored restored.json

All 106 configured base values passed (12 AP, 22 psi, 3-turn
individual cooldowns), plus 28 null-context effective AP calls
and all 37 effective psi calls. The other nine effective AP calls
require a character context; their base methods were verified.
Reset produced a byte-identical baseline report. Editor roundtrip
and representative actual UI controls passed.

Full in-world casting, resource deduction, effects, damage,
learning requirements and sustained-resource consumption remain
untested/unimplemented as appropriate.
