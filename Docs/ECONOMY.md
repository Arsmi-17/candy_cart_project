# Candy Karts: Economy sheet (M2)

This is the model the M2 exit check measures against. The rule is that the observed earn rate must land within ±20% of this sheet.
All values live in data: `GameConfig` (coins per gate, level curve), `PowerUpSet` (gumdrops) and `ShopCatalog` (prices, unlock levels, upgrades).
If a number changes there, update this page.

## 1. Earning coins (runs only, until Daily arrives in M3)

A cleared gate pays `1 + floor(gates / 5)` coins. Gumdrop trails come from gate 1 and appear on 60% of gaps; each trail is 5 gumdrops worth 1 coin each.
Double Coins doubles both.

| Run length (gates) | Who | Gate coins | Gumdrops (50% picked) | **Total** |
|---|---|---|---|---|
| 8  | new player      | 12  | 12 | **~24** |
| 15 | improving       | 33  | 22 | **~55** |
| 20 | engaged         | 54  | 30 | **~84** |
| 30 | good            | 111 | 45 | **~156** |
| 40 | strong          | 188 | 60 | **~248** |

The plan's targets are ~25 coins for a new player and ~80 for an engaged one, and the model hits both.
At about 10 runs a day, an engaged player earns about **800 coins a day** from runs alone. Daily missions and the calendar (M3) add up to ~400 more.

## 2. Spending coins

| Tab | Items | Price range | Total |
|---|---|---|---|
| Karts | 6 recolours (+1 calendar-exclusive) | 500 – 2,500 | 6,800 |
| Drivers | 5 helmet tints | 400 – 2,000 | 5,300 |
| Trails | 6 | 600 – 3,000 | 9,700 |
| Boosts | 4 power-ups × 5 levels (250 / 500 / 1,000 / 2,000 / 4,000) | 250 – 4,000 | 31,000 |
| Consumable | Head-start Shield (max 5 held) | 150 | — |
| Run | Revive | 50 | — |

Cosmetics cost 21,800 coins in all, about 27 days for an engaged player on runs alone. Boosts are the long tail: 31,000 coins, about 39 days.
Week 1 has five items at 600 or less, which meets the plan's "one common item a day in week 1" target.

Upgrades add a share of the power-up's base duration: +10 / 20 / 30 / 45 / 60%, rounded to half seconds.
Taffy goes from 8 s to 13 s, Magnet from 10 s to 16 s, Double from 15 s to 24 s, and Specs from 8 s to 13 s.
Upgrades never change scoring, so the leaderboards stay fair.

## 3. XP and levels

- **Level curve:** `xpToNext(L) = 100 + 60 × L`, up to level 30.
- **XP per run:** `points / 10`, with a minimum of 5 XP so a bad run still moves the bar.

Only the lifetime XP is saved; the level is always worked out from it.

| Level | Lifetime XP | Engaged runs (~80 XP each) | What it unlocks |
|---|---|---|---|
| 2 | 160 | 2 | Berry Buggy, Splash, Bubbles |
| 3 | 380 | 5 | Sunny |
| 4 | 660 | 8 | Stars trail |
| 5 | 1,000 | 13 | Mochi Max (the plan also puts Time Attack here, M3) |
| 8 | 2,380 | 30 | Plum Pod |
| 10 | 3,500 | 44 | Cocoa, Rainbow trail |
| 12 | 5,060 | 63 | Licorice Luxe |
| 15 | 7,700 | 96 | Licorice Smoke |
| 30 | 29,000 | ~360 | (cap) |

## 4. What to measure in the playtest

Analytics `run_end` events already carry `points`, `gates`, `coins`, `xp` and `level`. Compare against this sheet:

- **Median coins per run by run number** (runs 1–5 vs 6+). The target is within ±20% of the table in §1.
- **Runs to level 5.** The target is 10–16.
- **First purchase:** which item it is and after how many runs. Expect a 500-coin kart around runs 6–8.
