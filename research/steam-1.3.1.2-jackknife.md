# Steam 1.3.1.2 predefined weapons

The locally inspected executable matched the [published Steam build `21973456` hash](https://github.com/MotionCorrect/underrail-respec-editor/blob/main/docs/RUNTIME_MOD_PATCHING.md). Its installation directory was not an official Steam baseline. Inspection was read-only; do not use that directory as a source of runtime dependencies.

- File SHA-256 `c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c`
- MVID `36eb253f-6e79-4887-af36-33cd9f957ba4`
- PE32, IL-only, x86 required, target `.NETFramework,Version=v4.0`

| Role | Mapped signature | Token | Raw signature | IL SHA-256 |
| --- | --- | --- | --- | --- |
| Read a library item definition by path | `bk3 ez2.b(string,bool)` | `06008902` | `000212c00065280e02` | `069ea58ac0cd9fc1a66c5eb9730c804be6ba53bff3ee9d7a5897633d454ec4b9` |
| Get the live weapon range list | `List<a1q> bke.l()` | `06008973` | `2000151280f90111c0007038` | `7edd61d0f1567a5cb63e3a2592d3bac2a05460a8aa0911618d4749826237b7a5` |
| Read base attack AP | `int bke.v()` | `0600898F` | `200008` | `cf251722e954eca66b64037acf693b59decf66a5e1754173c8eb613be9336f57` |
| Set base attack AP | `void bke.a(int)` | `06008990` | `20010108` | `6c4c6fe8154604a1bfbcc7b9fa205a1f28f34bb88b8e9017b43ae3d1449e8a92` |
| Get the range's damage type | `DamageType a1q.c()` | `06009D93` | `20001118` | `de79ebc966f6e6ebb8a90ed76e92aa06172bea9303ed39e8c110f69821ce0f07` |
| Construct a range | `a1q(DamageType,int,int)` | `06009D9C` | `20030111180808` | `c1771a4502f804e1c77b1c41b2762206bc49c2a374782717bd62f1ce7383261d` |

The loader appends `.item` to a relative item key and returns a new definition to a caller that can cache it. Predefined Jackknife and Boning Knife files exist under `data/rules/items/weapons`. The patch applies absolute bounds to the single mechanical range and sets the integer base AP on fresh definition loads, before caching. `WI:AP` reads and writes the same field as the mapped AP methods. The game uses that field as an input to action-cost logic; the final AP charged need not equal the configured base. Library providers serialize their definition path, not the changed definition. These hooks filter by exact item keys; they do not reach independently generated items.

## Crafted pistol evidence

On this build the player pistol recipe and the generated pistol route share a stat builder. The builder uses barrel type, frame quality, spread and component modifiers. The player recipe can also apply Gun Nut. Preview and final crafting both invoke recipe construction, so changing the displayed tooltip alone would miss the actual item.

Crafted pistols store their computed base ranges in their own definition. Unlike the predefined item path, the recipe alone cannot change a pistol that already exists in a save. Test two frame qualities with fixed components and compare preview, inventory, and actual attacks. Then reload an old pistol and compare it with a newly crafted one. The exact vendor and loot paths that use this generator still need tracing.

PC gameplay control: using the same `5mm Hawker` blueprint, 5 mm barrel, and test character, quality-20 and quality-60 Hawker frames yielded base mechanical damage of 10–17 and 13–21 respectively. The inventory tooltip matched the crafting preview for each item. Base attack AP was 16 for both. The predefined-weapon plugin was loaded but does not target the Hawker. These are vanilla recipe results; a crafting override, attack comparison and save/reload were not tested.

## Experimental read-site mapping (2026-11-28)

The exact same executable SHA-256 and MVID above were rechecked. The recipe
method ezh.by (token 06009B9D) produces an independent weapon definition;
coj.rf (06002EA8) delegates generated pistols through this recipe. The recipe
uses the live damage list for construction. The definition serializer writes
the underlying damage list and base AP directly. The experimental approach
avoids the recipe, serialization, and global getter patches.

| Role | Method | Token | IL SHA-256 |
| --- | --- | --- | --- |
| Weapon subtype | bke.ae | 06008963 | b74d0ff6fd0b7a82ec82ad395481450d49462d6f94205bd7a7efb7fc1218729c |
| Range lower bound | a1q.a | 06009D95 | 50b4bc3fcf9adfb83e035436a7fd94d71179645d14cf54dbc0adc57eed8e08fe |
| Range upper bound | a1q.b | 06009D97 | 4db8f7e463d4808d3a02ef16fbea069ed9ea15746bae20b3ac47bdb6a47a3aa4 |
| Weapon tooltip (5 damage, 1 AP read) | cq4.g | 0600BEF2 | be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01 |
| Combat damage (1 damage read) | euf.a | 06009D27 | 512e991ba69c5480b4db40da4df4c250de58abb740730e9bea782c271fd19f68 |
| Alternate combat damage (1 damage read) | euf.a | 06009D2B | 443c6e14d06abc683f8ea39fd508fc34133acb8704963688d482685c5f834029 |
| Action AP calculation (1 AP read) | dcu.av | 06009CB1 | eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d |

Each call-site count is checked during Harmony transpilation. Any mismatched
mapping disables the experimental plugin. The chosen subtype is Pistol_5,
rather than an unverified Hawker model identifier. Other possible read sites
include AI evaluations er2.c, ek6.c, feat dnd.cy and DPS helper euf.e; these
are not patched yet. No claim of comprehensive weapon support is made.
