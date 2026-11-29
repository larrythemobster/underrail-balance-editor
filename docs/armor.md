# Individual armor properties

The Items page includes 63 predefined armor definitions and 265
direct controls. Supported entries can edit existing damage
resistances (0–100 percent), thresholds (0–500), and armor penalty
(0–100 percent). Only native damage-type entries are exposed.
Belts and individually crafted armor are not covered.

The exact-build patch replaces only armor reads in native defense
aggregation and corresponding item tooltip methods. Underlying
item definitions, crafting, original resistance entries, other
damage types and condition scaling remain intact. The local item
catalog is regenerated at version 4 using the unmodified getters.

The current implementation changes aggregate armor penalty, not
every separate raw-penalty check: two armor-dependent feat
conditions still read the original penalty. Those remain pending.
The detached tests verify defense aggregation, not completed attacks.

    ./tests/engine-test.ps1 armor -ReportPath armor.json
    ./tests/verify-engine-armor.ps1 -Vanilla baseline.json -Modified custom.json -Restored restored.json

Seven custom values passed across Biohazard Suit, Blast Suit and
Biohazard Boots, with Iron Head unchanged. Raw definitions were
identical and reset reproduced the baseline report byte for byte.
Weight and trade-value overrides worked in the same item profile.
Portable editor self-test and all 265 field serialization tests passed.
