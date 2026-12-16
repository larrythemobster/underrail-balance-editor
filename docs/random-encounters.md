# Random encounters

Supported build: underrail.exe SHA-256
c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c, MVID
36eb253f-6e79-4887-af36-33cd9f957ba4.

## Native behavior

The game rolls random encounters while it sets up a zone you enter, in
d6f.a(cyt, c1a, bfc). Each campaign keeps one record per zone: the
encounters active there, the encounters that have already happened there
and the time of the next allowed roll. After each roll the game sets a
2-hour in-game cooldown for that zone and skips later entries until it
expires. Zones flagged for static encounters only roll on the first visit.

Map triggers list encounter categories. For each trigger the game shuffles
the eligible encounters and checks them in order. An encounter is eligible
when it passes its level, area, DLC and minimum difficulty checks, has not
already happened in this zone, and has not used up its Singular or Unique
flag. Fixed-location encounters are eligible only on the first visit. The
game compares Random.NextDouble() with TriggeringChance (ccn.ke). The first
hit spawns the encounter, records it and ends that area's trigger loop. A
miss removes the other encounters that share one of its non-default
categories. The RNG seed combines a campaign value, the zone ID hash and
total in-game minutes.

160 of the 222 registered encounters roll at 2% (e3a.a); one rolls at 0%
and stays disabled under any multiplier. Unique
encounters are recorded in the save and happen once per playthrough.

## Patch (RandomEncounterPlugin 0.1.0)

The opt-in gameplay key `randomEncounterMinimumChancePercent` accepts
0..100 and defaults to 0, which leaves the method unpatched. A transpiler
inserts one call after the single TriggeringChance read in the roll
method, returning max(native, percent / 100). Higher native chances,
including state-dependent ones such as the Core City burglar chance that
quadruples after a house door is unlocked, are kept. A native chance of
0 stays 0. The game uses 0 as a state gate: Hunter Wolo (MC_HW) returns
0 until the Hopper round-up quest reaches state 1. Eligibility, ordering, RNG, cooldowns,
Singular/Unique tracking and save data are unchanged. Turning the setting
off restores the native roll after a restart.

| Method | Token | IL SHA-256 |
|---|---|---|
| d6f.a(cyt, c1a, bfc) | 06002384 | 3080bc1330ed0c8427c9da72dbc772e186282131db3547e80623344b58d5d025 |
| ccn.ke (TriggeringChance getter) | 060061A6 | 4f7ef87a3dd3ee52c8b3814746b6c4889b822ec16aee39f17554a42577dcff21 |

Before patching, the plugin checks the executable hash and MVID, both IL
fingerprints, the roll method's declaring type, parameter types and
return type, that ke is the TriggeringChance getter, and that the method
reads it exactly once.

## Tests

`tests/run-random-encounters.ps1` runs vanilla, 25% and 100% stages in
the disposable test copy. Each stage checks the installed IL, every
registered encounter's native and effective chance, and native rolls in
the seed save's zone plus six zones with encounter triggers, loaded as
detached copies. Every spawned encounter must pass the same native
filters, and at 100% every zone with an eligible encounter must spawn
one.
