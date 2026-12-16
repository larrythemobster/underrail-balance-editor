# Items and carried weight

On the **Items** page, search for an item by name or category. Select **Customize** to change its weight per item. The game uses the new weight for items in your inventory and equipped gear, and shows it in the item tooltip. **Reset** restores that item's original weight. Save and restart the game after changing settings.

The mod builds a local item list automatically on its first launch. Close the game and select **Reload settings** to see it in the editor. The list includes weapons, armor, ammo, consumables, components, devices, grenades, traps and other ordinary items. It excludes currency, plot items, oddities, blueprints, and items marked as quest items. No commercial item data is bundled.

The isolated install returned 954 definitions across 12 groups, skipped 3, and reported no errors. Each accepted row exposed a native library provider path matching the asset path, with no collisions. Forty-nine lacked a technical ID. Use the serialized library provider path to identify predefined items rather than their display name or technical ID. Crafted and independently stored items do not use this key and must not inherit these rules by accident.

Eligible base trade values are editable (see below). Maximum stack size, durability and energy capacity are reference only. Supported predefined armor resistance, threshold and penalty are editable; see [armor properties](armor.md). Items with calculated values are also editable. For ordinary crafting components, the configured price replaces the zero-quality base and retains the native quality contribution; other calculated items use the configured absolute trade base. The isolated install had 764 definitions with explicit base values; the expanded editor exposes 953 eligible trade values overall (190 additional items). Crafted items and mounted vehicle weight are not changed by these rules.

## Exact-build reads

This map uses executable SHA-256 `c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c` and MVID `36eb253f-6e79-4887-af36-33cd9f957ba4`.

| Native method | Token | IL SHA-256 | Use |
| --- | --- | --- | --- |
| `coh.f` | `060000C9` | `93b3e3508372e94dedac0573685ce7fa04a38c25cde02bdf256b092945fa7a1b` | Stack weight |
| `coh.l` | `060000CA` | `f88c66e96619b72e7f2b76871db405281a3c59d1131d468c7f2cfd4cf90828c0` | Single item weight; many crafting callers |
| `dcw.a` | `06008A41` | `a9b5467848720b71b34c626d896e670748ba97290ee41fa32d5e67d926122dd4` | Total weight in the inventory |
| `efk.k` | `06002B71` | `2692b53ab29702e3a3278ce24c770e71788d88418b91689e9df75689c0da5dca` | Adds equipped weight and updates carried weight |
| `cq4.a` | `0600BEF9` | `d12d14d47ebe8851499aace406bcb4dc8f94d8e723e884ce3ec81924e704e61a` | Item tooltip weight and value |
| `coh.o` | `060000C7` | `46d2d86d6460afc473dfffd732e00d7424a6ffab8c63b1c50bf9fa2756afc788` | Value for the stack, including the native condition adjustment |
| `coh.k` | `060000C8` | `c28dbf7eaca97da76a5df3138048b6feb07d0ff83a77fece653f409868e2279e` | Value per item, including the native condition adjustment |
| `e7a.a` | `06008890` | `1bafd1b1ee20eb0558821346fc6a22c1bd0c00fed9019e77eb5a719bea148d57` | Trade basket, including separate accepted-currency and fixed-value branches |

The patch replaces weight reads only in `efk.k` and `cq4.a`. The former sums inventory and equipped weights, then follows the original difficulty and carry rules. The latter formats the tooltip. Direct `dcw.a`, `coh.f` and `coh.l` reads remain original. In particular, crafting and generation read those values, and vehicle cargo has a separate accumulator. A direct detour of the inventory getter was avoided because the pinned x86 loader used an incompatible return convention for it.

For value, preserve condition, accepted currency, fixed values, trade factors and rounding. The tooltip and basket have separate reads. A tooltip-only change would leave the actual price untouched, and a global definition override can affect recipe costs. Compare quotes and transferred amounts in both directions before enabling the control.

## Repeat the detached native comparison

Run `./tests/engine-test.ps1 item-catalog -ReportPath <path>` to inspect the local catalog without writing it to the game's config folder. The editor does not require this test command.

Compare `./tests/engine-test.ps1 item-weight -ReportPath <path>` across three launches. For the baseline and restored launches, use a schema-only item profile. For the modified run, add these test values to `BepInEx/config/underrailbalance.items.cfg`. The file measures weight in hundredths; the editor enters ordinary decimal values.

```ini
schemaVersion=1
item.ammo\caliber_5_std.weight=35
item.consumables\medicine\healthhypo.weight=275
item.weapons\jackknife.weight=600
```

Run `./tests/verify-engine-item-weight.ps1 -Vanilla <path> -Modified <path> -Restored <path>`. This exercises the native calculations on detached characters. It does not open an inventory window in a campaign, measure movement penalties, or use a saved character.

## Individual trade value (0.1.0)

The Items page now supports direct base trade values for predefined
items with an explicit native base price. The version-3 native catalog
excludes the FixedValue item from price editing and correctly labels
durability only for destructible items. The generated catalog is
automatically refreshed when its version changes. 763 items have
editable base values in the tested install.

Prices use schema 1 item.<library path>.value (whole numbers 0 to
1000000). The exact-build patch replaces ordinary trade-basket reads
and matching tooltip reads. Native condition adjustments, buy/sell
factors, accepted currencies, fixed prices, independently crafted
definitions and underlying values remain unchanged. Custom stack
values are capped at 100000000 to avoid overflowing an individual
native stack calculation. This is a trade-value adjustment, not a
change to the recipe/component cost system or raw item definition.

Baseline, custom and restored detached engine reports passed:
20 standard rounds valued at 500 (buy 625, sell 250); 3 health hypos
valued at 180; a Jackknife valued at 500 when intact and 287 at half
durability. Fixed-price merchandise, ordinary unselected items,
currency and a crafted pistol remained unchanged. The original
report was restored byte for byte. The item-weight patch remained
active in the combined test. Actual world trade confirmation and
transferred currency are still untested.

    ./tests/engine-test.ps1 item-value -ReportPath value.json
    ./tests/verify-engine-item-value.ps1 -Vanilla baseline.json -Modified custom.json -Restored restored.json
