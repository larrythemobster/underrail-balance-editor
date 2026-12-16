# Changelog

## 0.43 preview

- Add a random encounter minimum chance on the Gameplay page. Most encounters roll at 2%; at 100% every eligible encounter roll succeeds. Encounters keep their own chance when it is higher. Native cooldowns, level and DLC checks and once-per-playthrough limits still apply.

## 0.42 preview

- Fix a Rapid Fire accuracy crash with custom maximum ranges. Point Shot used the same unsafe call path.
- Add Zone Management with per-map control settings, location and ID search, a modified-only filter and resets. Existing profiles keep vanilla zoning.

## 0.41 preview

- Enable base trade-value editing for calculated-price library items, including Rapid and Pneumatic Reloaders and quality-based crafting components.
- Retain native component quality contributions, condition adjustments and merchant buy/sell factors; protected fixed-value items remain unchanged.

## 0.40 preview

- Expose all supported melee weapon types without requiring an existing override.
- Add 36 material-specific crafted knife entries: combat knives, daggers and serrated knives in plain, shock and energy variants.
- Retain native quality scaling and attachment-specific effects; individual entries customize base damage and attack AP.
- Append missing knife references to an existing original catalog on modded startup, preserving all existing records and settings and keeping a backup.
- Show selected-weapon effective critical chance and the High-Technicalities damage bonus when applicable, without changing attribute balance.
- Add catalog, selector, editor, and native attribute calculation regression coverage.
