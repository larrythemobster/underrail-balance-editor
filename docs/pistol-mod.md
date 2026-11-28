# Experimental 5mm pistol runtime balancing

Status: experimental, disabled unless explicitly configured. Tested in a synthetic
x86 Harmony fixture and installed successfully in the mapped local game process.
Actual crafting preview, attack damage, AP deduction and save/reload are not yet verified.

## Profile

In an isolated working copy, create BepInEx/config/underrailbalance.pistol.cfg:

```ini
schemaVersion=1
damagePercent=150
baseAttackAp=12
```

Damage is a percentage of vanilla mechanical bounds (25–300, 100 is vanilla).
Base attack AP is an optional absolute value (1–50); final AP still depends on
game modifiers. Both fields are independently optional. Delete the file or
leave only schemaVersion=1 to disable. The existing predefined weapon profile
(schema 2) is independent and unchanged.

Scope is the exact game WeaponSubtype.Pistol_5, not exclusively Hawker.
Other calibers and non-mechanical damage are not targeted. Both player and NPC
reads at the mapped sites use the same settings. Feat-specific and AI
calculation paths outside these sites remain unmodified.

## Why read-site patches

The recipe and generator use the weapon's live range list to construct items.
Independent item definitions serialize their own damage list and AP directly.
Patching recipe output would persist changes into saves; globally replacing the
range getter would also interfere with construction. Instead, the plugin replaces
only selected getter call sites in tooltip, combat and AP calculation methods.
Mechanical damage reads return a new list; other entries remain unchanged.
AP reads return an override without assigning the original field. No serialization
methods or recipe methods are patched. The design is intended to be reversible,
but a real save/reload and vanilla reload must still demonstrate this.

## Validation plan

Use the same character and identical components for quality-20 and quality-60
5mm Hawkers. Previous vanilla damage was 10–17 and 13–21, both 16 base AP.
At 150%, expected tooltip ranges are 15–26 and 20–32 (round halves away
from zero); base AP should be 12. Actual damage and AP may differ because
the game applies other modifiers.

1. Confirm vanilla and modded tooltip for existing and newly crafted items.
2. Compare crafting preview and inventory for both qualities.
3. Record normal non-critical shots and actual AP before/after attack.
4. Verify another caliber is unaffected.
5. Save, reload with the profile, then launch without the profile and confirm
   vanilla stats for both old and newly crafted weapons.
6. Check AI, special attacks and other read sites before generalizing.

Do not open or overwrite a real save. Use a verified isolated save environment.
