# Character progression

Choose **Character Progression** in the editor. Customize only the rewards you want to change, then save and restart Underrail. Each **Reset** button restores that setting for future awards. Resetting never removes points already spent on a character. Importing an older preset without progression settings restores the original progression settings.

| Reward | Original game |
| --- | --- |
| Starting attributes | 5 points |
| Starting skills | 120 points |
| Starting feats | 2 selections |
| Level-up attributes | 1 at levels 4, 8, 12, 16, 20 and 24 |
| Level-up skills | 40 at each level after creation |
| Level-up feats | 1 at each even level |
| Specializations with Expedition | Usually 1 per level from level 16. The original game can also catch up when no points have been allocated. |
| Starting attribute allocation | Minimum 3, maximum 10 |
| Base skill allocation | 15 per skill at level 1, rising by 5 every level |

The custom attribute and feat intervals count from level 0. Creation has its own rewards, so an interval of 3 gives the first level-up reward at level 3. Attribute awards stop before level 25. Specialization intervals count from level 16, so an interval of 2 gives awards at 16, 18, 20 and so on. A custom specialization schedule does not pay out missed awards from earlier levels. Reset restores the game's own catch-up behavior on future level-ups.

The game still requires you to spend all available points and meet feat prerequisites. If an increased feat or specialization award cannot be spent on your build, cancel the level-up, lower that award in the editor, and restart before trying again. Skilled's extra skill points and the native bonus specialization point from a feat are unchanged. The allocation controls can raise or lower limits. As of 0.21, arbitrary progression maximums have been removed; values are limited by signed 32-bit storage, with headroom for native skill and specialization bonuses. Skill-cap arithmetic saturates at that storage maximum. A zero skill growth is valid; intervals must be at least one. Extreme values may be incompatible with normal play. Existing allocated stats are not lowered on reset; you may have to wait for the original limit to catch up before putting more points into a skill. Gear bonuses, skill synergy and feat prerequisites keep their original rules. The derived minimum-level estimates in some feat descriptions still assume original progression. The game checks your actual stats for eligibility.

## Exact-build implementation

The runtime verifies the executable SHA-256, x86 host and assembly MVID through `SteamBuild`. It verifies the following instance methods and their IL SHA-256 before installing any progression hook. Failed installs unpatch the entire progression group.

| Method | Token | Signature | IL SHA-256 |
| --- | --- | --- | --- |
| `e3q.k` | `06002A71` | `dnj()` | `c2fb55774d2bb99ad2aeda64a0bcf4cd4ac81a448c4784c4c4e2d181b207785e` |
| `e3q.b` | `06002A77` | `void()` | `a8b41de2b1cf38b9857b1f6228512fdebb085865e36529169bd91c0c6e1fa950` |
| `e3q.a` | `06002A78` | `void()` | `f60a5c983d48a5d4b070d326c920c0c7530208db43554c031cb27b21221481f1` |
| `efk.q` | `06002B0D` | `int()` | `0d71a6b7c21bd5c357c69c66f61578e96c9838e535263662cf914a4cdacd1b56` |
| `iw.b` | `060026E2` | `bool()` | `e9ff2ee5d5f384a6058a98e53d0b5eda4f602bf543737e44cd044cd9b3de7016` |
| `c3p.a` | `0600C208` | `bool()` | `33eb9e52ff971bf76f352d8ca6595d06b65cd4c73bd6f6f01862dffc3530827d` |
| `b0a.a` | `0600C2B4` | `bool()` | `83858b3e0d5d37d8074922a70cf4508be592401cd88cf3c2872cc16eb4e58833` |

`d6f.arf` calls `e3q.k` for a new player. `dka.am2` calls it for a player eligible to level up. `e3q.k` takes the original snapshot, increments the level, and calls the creation award at level 1 or the level-up award otherwise. Transpilers replace only the configured constants and calculations at those award sites. The two allocation checks use the same point pools as the row buttons and `iw.b` confirmation. Skill synergy uses a separate native consumer of `csn.a`; only the allocation call is replaced. No save hook, static game rule write, or adjustment on load. Cancel keeps the native restoration path, `e3q.a(dnj)`. Character import uses the imported character; it does not recalculate starting points for that character.

## Repeat the engine comparison

Use the existing test runner in the isolated copy. With the game closed, use a `schemaVersion=1`-only progression profile for the baseline and restored runs. For the modified run set `BepInEx/config/underrailbalance.progression.cfg` to:

```ini
schemaVersion=1
startingAttributes=8
startingSkills=144
startingFeats=3
levelAttributes=2
attributeInterval=3
levelSkills=55
levelFeats=2
featInterval=4
levelSpecializations=2
specializationInterval=2
startingAttributeCap=11
startingSkillCap=18
skillCapGrowth=7
```

Restart and run `./tests/engine-test.ps1 progression -ReportPath <path>` for each profile. Compare with `./tests/verify-engine-progression.ps1 -Vanilla <path> -Modified <path> -Restored <path>`. The command uses detached characters. It does not load a world, edit a save, or replace the full gameplay test.

The comparison passed on all 30 Expedition levels. It exercised native
attribute and skill increment/undo, level-up cancellation and retry,
confirmation after settling the pools, and in-memory serialization and
deserialization at levels 1 and 16. No real save files changed. It did
not exercise the full in-world UI or an actual campaign save.
