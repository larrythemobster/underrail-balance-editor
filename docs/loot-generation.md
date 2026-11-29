# Loot generation research (exact mapped 1.3.1.2)

No loot runtime rule is installed yet. Avoid global opportunity or item
generator patches: the same engine paths supply merchants, scripted
rewards, fishing and NPC equipment, not just lootable containers.

## Opportunity generation

- c9y.c() returns List<bmd> (item plus AutoEquipMode). It handles
  independent opportunities and weighted subgroups.
- xs.a(bool,int?,int?,bool?,bool?) rolls Chance, repeats generation,
  clones the generator, applies inherited level/difficulty options,
  calls aw4.np, merges compatible stacks and sets Lootable/Stealable.
  A global chance or repeat adjustment would affect non-loot consumers.
- Exact direct consumers of c9y.c found in the IL scan:
  d6w.c (merchant dynamic shipments), df8.a2 (nested item-range
  generator), mk.ym (scripted item awards), b8b.b (fishing),
  ery.mx (generated item container aspect).
- df8.a2 retries certain unique item results and tracks world unique
  item IDs. Do not reroll globally or duplicate unique/quest items.

## Preferred scoped hook

ery.mx is the generated-container aspect (GICEA). It checks its
serialized generated flag, requires an initialized world and container,
seeds the native RNG from the stored seed and world seed, and selects
either a character bag (amc), a c7j item container or czz item container.
After its single c9y.c read it applies durability, may auto-equip
characters, inserts items, and marks generation complete.

Therefore scope initial loot rules to that single return-list call in
ery.mx, and positively identify a non-character container. Do not
alter a character's generated gear/bag, merchant stock, scripted
reward generation, RNG state, generated flag, existing inventory or
enemy spawn definitions. Start with an allowlist of ordinary stackable
currency/ammunition/consumable definition types, require lootable and
nonunique/nonquest status, preserve stack semantics and original
generation templates. Separate settings for each category are preferable
to a global rarity or count multiplier. Verify native insertion and
save/load behavior before broadening.

| Method | Token | IL SHA-256 |
|---|---|---|
| ery.mx | 06006DA3 | 72065723413cca6f81207f8f6c899eb3ca6bb674f258c1d01bbc54398b5eecd3 |
| c9y.c | 06002F52 | f93f8af6cf7702fa95f60bbfe9cda8dff73194c0559c448cf15dec8dd52a0592 |
| xs.a (five args) | 06002F42 | a7f7aac419b46e408ea9dbf0a91b60cb75dc98d6d1fc3b6e48bd2cf6ed2664dc |

The next runner should build detached actual item opportunities and
verify the scoped list adjustment with representative common items,
nonlootable items, unique/quest items, auto-equipped items and repeated
generation. Full ery.mx integration requires a disposable initialized
world; a detached calculation alone cannot validate it. No changes to
DOMINATING enemy counts or equipment have been made in this research.
