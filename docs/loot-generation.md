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

## Implemented: scoped container quantities (LootPlugin 0.1.0)

The independent opt-in BepInEx/config/underrailbalance.loot.cfg supports:

```ini
schemaVersion=1
currencyPercent=200
ammoPercent=150
consumablePercent=200
```

Each percentage accepts 25..300 and defaults to 100. These are test
values, not recommended final balance. Only the exact ery.mx call to
c9y.c is replaced by a typed wrapper; its IL fingerprint, one call
and the character/container local types are checked before patching.
The native generation runs once, with its original chance, RNG, rarity,
equipment and uniqueness logic. The wrapper only adjusts the list if
character local 8 is null and a native c7j or czz container is present.
The underlying opportunities and templates are not changed.

Initial exact technical-ID allowlist (type + ID, verified on actual
assets): a54 currency.sc and currency.sgs; dgr standard 5/7.62/9/.44/
8.6/12.7mm ammo and ordinary bolts; dgn health hypo, bandage, antidote;
a3e canned meat. Other currencies, special ammunition, other food/
medicine, grenades, gear and plot/unique items are outside this initial
allowlist. Requires ordinary rarity value 1, lootable, non-auto-equipped,
stackable and false I:QQ flag. Positive quantities rounded midpoint-to-
even, minimum 1, capped to the native maximum stack size. A cloned
item replaces the generated result only when a quantity changes.

### Verified detached engine tests

Native c9y.c and a64 item replicator generated actual asset-backed
items; the installed production wrapper was called with a detached
container, with a character also present, and without a container.
Every result was inserted into the real dcw inventory type. Native
and repeated generation preserved templates and flags.

| Case | Vanilla | Modified container |
|---|---:|---:|
| Charons | 37 | 74 |
| SGS credits | 13 | 26 |
| Standard 5mm ammo | 20 | 30 |
| Special 5mm ammo | 20 | 20 |
| Health hypos | 5 | 10 |
| Bandages (cap) | 800 | 999 |
| Canned meat | 3 | 6 |
| Nonlootable charons | 37 | 37 |
| Auto-equip entry | 37 | 37 |
| Balor's Eye | 1 | 1 |

All ten cases passed. Character and no-container contexts and direct
native generation retained vanilla values. All five economy settings
plus loot settings passed their combined regression suites, as did
the 594-sample firearm matrix. The actual world-level ery.mx path,
alternate czz container instance and save/reload have not been
exercised. Generated loot quantities persist naturally in saves;
disabling the mod does not undo already generated loot. No enemy
spawn, gear, difficulty or scripted reward paths are changed.

## Individual stack limits (0.2.0)

Search the **Loot** page for an item. Its original stack size varies
by container. Set a minimum to raise smaller stacks, a maximum to
reduce larger stacks, or both to set an allowed range. Set both to
the same value for a fixed stack size. The game's own stack cap still
applies. A direct rule takes priority over the optional global
modifier for that item. Clear both direct limits to use the global
modifier again.

The same 13 items are supported. Limits apply only after the game
rolls an eligible new container stack. They do not change the chance
that the stack appears, add new entries, reroll random numbers, or
update existing containers. The character, auto-equip, rarity and
quest filters are unchanged.

The file stays at schema 1. These are the direct settings used for
the engine comparison, alongside the existing global test settings:

```ini
loot.currency.sc.min=50
loot.currency.sc.max=50
loot.Ammo.Caliber_5_Std.max=18
loot.med.bandage.min=1000
loot.food.cannedMeat.min=2
loot.food.cannedMeat.max=4
```

`verify-engine-loot.ps1 -Individual` compares the ten native-generation
cases. The direct profile gave 50 Charons, 18 standard rounds, 999
bandages and 3 canned meat, with the remaining configured categories
still using global rules. Both profiles passed; reset matched the
original report. This is detached engine validation, not a campaign
test of new and existing containers.
