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

### Modes (M3)

| Mode | Unlock | Coins | XP | Best kept |
|---|---|---|---|---|
| Classic | start | ×1 | points / 10 | `BestPoints` |
| Zen | start | ×0.5 of the run's total (rounded down) | the 5 XP minimum (no points) | none |
| Time Attack | LV 5 | ×1 | points / 10 | `BestTimeAttack` |
| Daily Challenge | LV 3 | ×1, plus the tier chest on the day's first (ranked) try | points / 10 | today's ranked score |

**Daily Challenge tier chest** (first try of the UTC day only; the try is spent as it starts):

| Tier | Points | Chest |
|---|---|---|
| Bronze | 500 | 100 coins |
| Silver | 1,500 | 200 coins |
| Gold | 3,000 | 350 coins |

The Daily runs on equal terms: no body perks, no boost upgrades, no head-start shield, no revive. Tune the thresholds in `Data/Modes/Mode_daily.asset` after the playtest: an engaged player's runs are ~800 points, so Silver should take a good run and Gold a great one.

## 2. Spending coins

| Tab | Items | Price range | Total |
|---|---|---|---|
| Karts: bodies | 4 bodies with perks (+ the starter Tub) | 500 – 2,500 | 4,800 |
| Karts: paints | 6 paints (+1 calendar-exclusive), shared by every body | 300 – 1,200 | 3,400 |
| Karts: driver colours | 5 helmet tints, shown as the DRIVER swatch row | 400 – 2,000 | 5,300 |
| Trails | 6 | 600 – 3,000 | 9,700 |
| Boosts | 4 power-ups × 5 levels (250 / 500 / 1,000 / 2,000 / 4,000) | 250 – 4,000 | 31,000 |
| Consumable | Head-start Shield (max 5 held) | 150 | — |
| Run | Revive | 50 | — |

Cosmetics cost 23,200 coins in all, about 29 days for an engaged player on runs alone. Boosts are the long tail: 31,000 coins, about 39 days.
Week 1 has seven items at 600 or less, which meets the plan's "one common item a day in week 1" target.

Upgrades add a share of the power-up's base duration: +10 / 20 / 30 / 45 / 60%, rounded to half seconds.
Taffy goes from 8 s to 13 s, Magnet from 10 s to 16 s, Double from 15 s to 24 s, and Specs from 8 s to 13 s.
Upgrades never change scoring, so the leaderboards stay fair.

### Kart body perks

Each body carries one small perk. Perks touch coins, durations or the start shield, **never points**, so leaderboards stay fair. All values live on the item in `ShopCatalog` (`perk`, `perkValue`); the rules are in `PerkRules`.

| Body | Price / level | Perk | Value | Effect |
|---|---|---|---|---|
| Candy Classic (Tub) | starter | All-rounder | — | none |
| Sky Scooter | 500 / L1 | Gumdrop Grabber | ×1.30 | Coin Magnet lasts 30% longer (applied after boost upgrades: Magnet L5 16 s → 20.8 s) |
| Berry Buggy | 800 / L2 | Treasure Hunter | ×1.10 of the run | coins ×1.1 on the run's total, rounded down (a 40-gate run: 248 → 272) |
| Mochi Pod | 1,000 / L5 | Bubble Guard | — | starts every run shielded; a bought Head-start Shield is not spent |
| Licorice Luxe | 2,500 / L12 | Sweet Tooth | ×1.20 | every timed power-up lasts 20% longer |

**Buggy rounding note.** The tenth is worked out on the run's running total, not per award. Most awards are 1 coin (early gates, every gumdrop), and rounding each one up would have doubled them: about +40–85% a run instead of +10%. Now the extra coin lands on every 10th base coin.

## 3. XP and levels

- **Level curve:** `xpToNext(L) = 100 + 60 × L`, up to level 30.
- **XP per run:** `points / 10`, with a minimum of 5 XP so a bad run still moves the bar.

Only the lifetime XP is saved; the level is always worked out from it.

| Level | Lifetime XP | Engaged runs (~80 XP each) | What it unlocks |
|---|---|---|---|
| 2 | 160 | 2 | Berry Buggy, Sunny paint, Splash, Bubbles |
| 3 | 380 | 5 | Sunny driver |
| 4 | 660 | 8 | Stars trail |
| 5 | 1,000 | 13 | Mochi Pod, Mochi Lilac paint (the plan also puts Time Attack here, M3) |
| 8 | 2,380 | 30 | Plum paint |
| 10 | 3,500 | 44 | Cocoa, Rainbow trail |
| 12 | 5,060 | 63 | Licorice Luxe, Licorice paint |
| 15 | 7,700 | 96 | Licorice Smoke |
| 30 | 29,000 | ~360 | (cap) |

## 4. What to measure in the playtest

Analytics `run_end` events already carry `points`, `gates`, `coins`, `xp` and `level`. Compare against this sheet:

- **Median coins per run by run number** (runs 1–5 vs 6+). The target is within ±20% of the table in §1.
- **Runs to level 5.** The target is 10–16.
- **First purchase:** which item it is and after how many runs. Expect a 300-coin paint around runs 4–5, or the 500-coin Sky Scooter around runs 6–8.
- **Mode mix:** share of runs per mode, and the Daily's tier distribution (ranked tries only).
- **Body choice:** share of runs on each body, and coins per run on the Buggy vs the others (see the rounding note).
