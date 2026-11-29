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

Full in-world casting, resource deduction, effects, damage delivery,
learning requirements and sustained-resource consumption remain
untested/unimplemented as appropriate.

## Individual base damage ranges (0.2.0)

Five native abilities expose twelve independent integer base damage
bounds, evaluated before effective skill and other native modifiers.
Neural Overload (10–11), Telekinetic Punch (9–10), Cryokinesis
(cold 8–9 and mechanical 6–7), Pyrokinesis (20–21), and
Pyrokinetic Stream (5–6 per pulse). Each range permits 0–500,
with a validated minimum <= maximum. The editor displays the
original skill scaling coefficients next to each bound.

Exact-build method fingerprints and instruction counts are verified.
Only original base constants are replaced; damage types, skill
coefficients, native rounding and other calculations are retained.
Matching player and enemy abilities share the configured values.
The original base values are restored when the configuration is reset.

    ./tests/engine-test.ps1 psi-damage -ReportPath damage.json
    ./tests/verify-engine-psi-damage.ps1 -Vanilla baseline.json -Modified custom.json -Restored restored.json

Four allocated skill levels (0, 20, 80, 140) per ability were tested
using detached native actors and invocation contexts. All 60 native
ability calls across three profiles passed, including 24 damage
ranges per profile. Reset reproduced the baseline report byte for
byte. Editor self-test and 118-field profile roundtrip passed.
Actual casting, damage delivery, and other abilities' effect
properties remain to be tested or implemented.
