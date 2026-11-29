# Merchant economy mapping (research checkpoint)

Target executable SHA-256: c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c
MVID: 36eb253f-6e79-4887-af36-33cd9f957ba4

No economy patch is installed yet. The following paths were inspected
read-only in the exact game assembly. All implementation must retain
the existing build gate and verify tokens, signatures and IL hashes.

## Trade context and pricing

- dka.amw establishes the player/merchant barter context, obtains the
  merchant dvp aspect (eg interface), refreshes stock, and opens bis/b6o.
- b6o.h() builds the trade interface. It obtains the merchant's price
  factor from eg.aqd(efk), stores it in q, and passes q to the two
  merchant-side item panels. The player-side panel receives b6o.d().
- b6o.d() reads the difficulty's SoldItemValueModifier (when a world
  exists); it returns 1 otherwise.
- dvp.aqd(efk) obtains the store reaction factor from p9.a(eg,efk),
  falling back to the game's default. bhm.a(float?,efk) applies the
  Mercantile skill adjustment and original bounds (1.15..3.5).
- b6o.g() computes both offers through z9(currencyIds, factor). Trade
  acceptance requires both offers populated, player value at least
  merchant value, and valid purchase restrictions/quantities.
- The auto-balance action also uses the two factors. The actual trade
  click handler transfers selected stacks and updates merchant demand;
  it does not independently debit a conventional currency balance.
- dcw.z9 and bqr.z9 delegate to e7a.a(IEnumerable<coh>,HashSet<string>,float).
  The latter sums accepted currency at face value, likewise excludes
  items carrying the game's fixed-value flag, multiplies the remaining
  item values, then rounds the basket total upward. Do not replace
  ItemValue globally or modify accepted currency exchange values.

## Candidate hook fingerprints

| Method | Token | Signature | SHA-256 of IL |
|---|---|---|---|
| b6o.h() | 06002444 | 200001 | 4936ce84c64e69ba70e9352e3052a06be9d8d998fa746a10f8ceb8398465e2eb |
| b6o.d() | 0600244C | 20000c | 8b39774270577daac157957bae4080f0aed788dd3108926e5c0860df1f91dc91 |
| eg.aqd(efk) | 060029C6 | 20010c129a3c | interface; no IL body |
| dvp.aqd(efk) | 06006D52 | 20010c129a3c | 71e13c36c1d22b521410df1cd63c7ec57013c48f7527e45d117db08574edbbc9 |
| e7a.a(basket, currencies, factor) | 06008890 | 00030815124901128130151280d5010e0c | 1bafd1b1ee20eb0558821346fc6a22c1bd0c00fed9019e77eb5a719bea148d57 |
| dcw.z9 | 06008A3C | 200208151280d5010e0c | feb7b784e55828a0dcc19ce9cf86015257b960f608004cbfa5f76772105e1931 |

Preferred next implementation: scoped scaling of the merchant factor at
the verified trade-screen initialization read and the player factor at
b6o.d, with independent opt-in buy/sell percentages. This preserves
native difficulty/Mercantile rules, currency exceptions and basket
rounding. Verify the item tooltip valuation path and alternate merchant
implementations before enabling it. Do not patch the global item value
property. Test mixed currency and item baskets, both trade directions,
actual transferred stacks, restriction enforcement and save rollback.

## Stock, demand and restock

p9 stores shipment definitions, accepted currency IDs, filter mode,
purchase restrictions, demand tables and nullable restock interval.
p9.c (060029CA, signature 2000151180ed0108, IL SHA-256
64401ea56b49b4e354c5d758c19bf39115d0049ac2e8de86442f67539b621c55)
returns the nullable interval in minutes. dvp stock refresh checks the
store interval and existing world timestamp, then schedules the next
restock deadline. Null interval must retain its special meaning; existing
deadlines are serialized (MEA1:R). Changing an interval may affect only
future refreshes unless a deliberate, tested policy is chosen. Do not
silently reset timers, force stock regeneration, or modify stored money.

dvp.aqe tests item eligibility against accepted currency and filter rules;
dvp.aqb provides the demand quantities checked/decremented by the trade
screen. These paths require independent tests before any rule changes.

No merchant price, currency, stock or loot settings are implemented or
validated by this research checkpoint.
