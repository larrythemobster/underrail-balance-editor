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

## Implemented: pricing and restock profile (EconomyPlugin 0.2.0)

The independent opt-in file BepInEx/config/underrailbalance.economy.cfg
supports schemaVersion=1 and these optional integer percentages:

```ini
schemaVersion=1
buyPricePercent=60
sellPricePercent=140
restockIntervalPercent=50
```

All three accept 25..300, default 100, and do not stack with themselves.
Missing/empty-schema profiles leave economy vanilla; invalid settings
are rejected as a group. Changes take effect on process restart.
These example values are test values, not final balance recommendations.

- Buy factor: postfix on dvp.aqd (the only mapped implementation of
  eg.aqd; assembly call-site scan found one trade-screen consumer).
  The original reaction and Mercantile calculation happens first.
- Sell factor: postfix on b6o.d, retaining native difficulty scaling
  where a world exists. Both panel and basket reads use the same factor.
- No raw ItemValue change; native accepted-currency and fixed-value
  exclusions are retained because basket calculation is unchanged.
- Restock: postfix on p9.c, verified three reads in dvp.aqc
  (06006D50, IL SHA-256
  c7f92d49c7f11aaa01695b3347a050eadb6b4581c59241158746e8a328711939).
  Positive minute intervals are scaled and rounded upward (minimum 1),
  null/zero/negative values retain their existing meaning. Existing
  saved deadlines are not recalculated; the setting applies to newly
  scheduled intervals. The underlying store field remains unchanged.
- Installation rolls back this plugin's postfixes if a mapping fails.

## Verified detached engine calculations

| Case | Vanilla | Modified |
| --- | ---: | ---: |
| Q40 Hawker buy offer | 5250 | 3150 |
| Q40 Hawker sell offer | 2100 | 2940 |
| 37 accepted charons (both directions) | 1110 | 1110 |
| Mixed buy basket | 6360 | 4260 |
| Mixed sell basket | 3210 | 4050 |
| Buy factor with 50 Mercantile | 2.0 | 1.2 |
| Big Bret, Blaine, Derica interval | 90 min | 45 min |

These are internal value units, not counts of charons. The ordinary
weapon raw value (2100) and currency raw value (1110) were unchanged.
The sell baseline at the main menu is 1.0 (no loaded world); a particular
difficulty's live value has not been exercised. Six detached restock
values null/0/1/90/91/180 mapped to null/0/1/45/46/90. Three actual
store assets also returned 45 while retaining raw 90. Both comparison
scripts passed. All four original save slots hash-verified unchanged.

Not yet validated: actual trade window/tooltip and stack transfer,
fixed-value noncurrency item regression, difficulty-specific selling,
actual timed restock, stock/currency generation, purchase restrictions,
merchant save/reload. No new currency quantity, restrictions or loot
settings are exposed. Engine getter/valuation tests are not proof of
full trade or restock execution.

## Merchant currency and demand (0.3.0)

Two independent settings, each 25..300 (100 default), are now supported:
- merchantCurrencyPercent scales quantities of newly generated shipment
  items whose definition is currency and whose technical ID the merchant
  accepts. Native purchasing power / feat multipliers still run later.
  It does not scale current merchant inventories or player currency.
- merchantDemandPercent scales positive, newly rebuilt per-category
  demand after the game applies its normal difficulty and feat rules.
  Unlimited (-1), zero and missing categories are preserved. Existing
  remaining demand is not changed simply by opening the trade UI.

Both use midpoint-to-even integer rounding, minimum one for positive
quantities. Shipment copies are cloned before adjustment, so static
templates cannot be repeatedly multiplied. The native transfer and
eligibility logic is unchanged. The game stores generated quantities and
remaining demand; removal of the mod does not retroactively undo prior
restocks or transactions.

Exact mapped postfixes: p9.a(eg), token 060029DA, IL
db8aaa0ef366460223a9bb54c9917601f27bdccce90765d26a70f17e177d8e25
(only mapped caller dvp.aqc); dvp.b(p9), token 06006D57, IL
b3f6634771aea998e2ebde6cd89049dd80d7eaab884b15865116d27ce4052ac3.
The ordinary getter aqb and existing-demand feat upgrade are not patched.

Live detached engine test used native shipment generation with a
controlled store containing 37 accepted charons, 13 unaccepted SGS
credits and one Q40 Hawker, and a demand table with finite, unlimited,
zero and randomly selected category entries. With currency 200% and
demand 150%, both repeated shipments returned 74/13/1 rather than
37/13/1; raw templates remained 37/13. Both rebuilds returned
6/-1/0/6 rather than 4/-1/0/4; a manually depleted detached entry
remained one on read. Existing pricing and restock comparisons also
passed with all five economy fields enabled. This tests the native
generation methods, not complete world refreshes or actual trade UI.

## Individual store rules

The editor lists 105 native store definitions and 520 individual
fields (four relative trade factors per store and 100 absolute
ordinary restock intervals). Store-specific values replace global
factors. Merchant labels derive from the installed asset names;
shared definitions share their settings. Existing stock and
restock deadlines are not rewritten. Five native merchant
contexts passed baseline/custom/reset comparison, using controlled
native generation and trade fixtures. Actual world trades, real
restocks and item-specific inventories remain outstanding.

    ./tests/engine-test.ps1 merchant-direct -ReportPath merchants.json
    ./tests/verify-engine-merchant-direct.ps1 -Vanilla baseline.json -Modified custom.json -Restored restored.json
