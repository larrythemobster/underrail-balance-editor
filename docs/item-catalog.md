# Native item catalog research

`./tests/engine-test.ps1 item-catalog -ReportPath <path>` scans the supported build's installed definitions through the native loader. The catalog includes weapons, armor, ammo, consumables, components, devices, grenades, traps, and other ordinary items. It excludes the currency, plot, oddity and blueprint directories, currency definitions, and items with the native quest flag. The output is local evidence, not a file to ship with the editor.

The isolated install returned 954 definitions across 12 groups, skipped 3, and reported no errors. Each accepted row exposed a native library provider path matching the asset path, with no collisions. Forty-nine lacked a technical ID. Use the serialized library provider path to identify predefined items rather than their display name or technical ID. Crafted and independently stored items do not use this key and must not inherit these rules by accident.

The catalog records the native weight, max stack, value per piece, durability and energy capacity. It separately records an explicit base value if the definition has one. In this install, 764 definitions had an explicit base value. Other items use a value formula or a type-specific calculation; the displayed value is not always a stored constant. None of these properties has an item editor control yet.

## Candidate weight and price reads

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

Do not patch all weight reads globally. Crafting and other native generation paths use the same getters and can store the resulting weight. For example, `c7x.eq` uses stack weights to populate a new definition, and `coh.l` has many recipe consumers. Compare actual inventory and equipped weight, its tooltip, saved/reloaded encumbrance, and unchanged output from a recipe before exposing an override. Vehicle cargo has its own weight accumulator and needs a separate comparison.

For value, preserve condition, accepted currency, fixed values, trade factors and rounding. The tooltip and basket have separate reads. A tooltip-only change would leave the actual price untouched, and a global definition override can affect recipe costs. Compare quotes and transferred amounts in both directions before enabling the control.
