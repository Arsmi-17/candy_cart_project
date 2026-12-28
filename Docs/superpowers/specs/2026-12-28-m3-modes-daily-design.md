# M3: Modes and Daily, design

Status: draft for approval. Production plan: `Docs/PRODUCTION_PLAN.md` §6 (Modes), §7 (Daily), §10 (M3 exit).

## Why

The prototype gives no reason to come back tomorrow: the Modes and Daily screens are stubs. M3 adds variety to a session (four ways to play) and a daily rhythm (calendar, missions, a shared daily road). Success = a player who opens the game on day 2 finds something new to claim and something new to play.

**Goals**
- Four modes: Classic, Zen, Time Attack, Daily Challenge.
- One Daily screen: 7-day login calendar with a **mystery exclusive** in the Day-7 chest, three missions, the Daily Challenge card.
- Badges on the menu buttons when something can be claimed or a mode is new.

**Non-goals (later)**
- Online leaderboards and the Ranks/Records screen (ranks come from arsmigames later). M3 only stores per-mode bests and each mode's leaderboard key.
- Brain Blitz, Party mode, a Daily Deal in the shop, new kart bodies.
- "Fog Day" style modifiers that need new visuals.

**Anti-goals**
- A daily reward that can be claimed twice by moving the device clock.
- A ranked Daily Challenge that money or perks can buy an edge in.
- Zen turning into a second score chase.

## Decisions taken with the user

- **Mode architecture: mode assets + a rules class per mode** (approach A). Rejected: flags on the asset with branches in `GameManager` (B: every new rule adds a branch to the game loop), a mode switch in `GameManager` (C: tangled, untestable).
- **Zen has no points**, as planned: wrong gate = bump, run never ends, half coins.
- **Day-7 chest = a random calendar-exclusive item the player does not own yet** (option C), not Sugar Star pieces. A surprise each week; the reward is not known in advance.
- Rerolling a mission: rewarded ad on Arsmi; **one free reroll a day** where there are no ads (Android, itch). (Proposed, not objected to.)
- Build in two parts: **Part 1 Modes**, **Part 2 Daily**.

## Part 1: Modes

### Data

`ModeDef` (ScriptableObject, `Data/Modes/`): `id` (`classic`, `zen`, `time_attack`, `daily`), display name, one-line rules text, icon, card colour, `unlockLevel`, `coinRate` (1.0 or 0.5), `leaderboardKey` (stored, unused until ranks), `rules` (which rules class). A `ModeSet` asset lists them in card order; `GameManager` holds the `ModeSet`.

### Rules class

```csharp
public interface IRunRules
{
    int Seed(DateTime utcNow);                  // random, or from the UTC date
    WrongGate OnWrongGate();                    // EndRun | Bump(seconds penalty)
    void OnGraded(GateGrade grade);             // Time Attack: Perfect adds time
    void Tick(float dt);                        // Time Attack clock
    bool IsOver { get; }                        // Time Attack: clock hit 0
    float TimeLeft { get; }                     // NaN when the mode has no clock
    bool ScoresPoints { get; }                  // false in Zen
    bool AllowsRevive { get; }
    bool AllowsHeadStart { get; }               // bought shield and the Pod perk
    TwistOverrides Twists { get; }              // Daily modifier; null = GameConfig ramps
}
```

Plain C# classes, created fresh per run by `ModeDef.CreateRules()`. `GameManager` asks them at the points it decides today: `JudgeRow`'s crash branch, `AwardGate` (points), `Update` (tick, IsOver → finish), `StartRun` (seed, head start), `ShouldOfferRevive`. The spawners keep reading twists through `GameConfig`, which takes an optional `TwistOverrides` for the run.

| Mode | Unlock | Wrong gate | Ends when | Points | Coins | Revive / head start / perks | Best stored |
|---|---|---|---|---|---|---|---|
| Classic | start | ends run (shield, revive as today) | crash | yes | ×1 | yes / yes / yes | `BestPoints` (existing) |
| Zen | start | **bump**: short stun, speed dips, streak/combo reset, no game over | player taps **FINISH** in pause | **no** (HUD shows gates) | ×0.5 | no revive needed / no / yes | none |
| Time Attack | LV 5 | bump, **−3 s** | 60 s clock reaches 0 | yes | ×1 | no revive / yes / yes | `BestTimeAttack` |
| Daily Challenge | LV 3 | ends run | crash | yes | ×1 | **no / no / no** | today's best |

**Bump** reuses the crash animation, shortened (0.6 s), then the kart carries on at the speed it had minus one zone step. The Sprinkle Shield still absorbs a wrong gate first.

**Zen XP**: the existing minimum (5 XP) per run, so Zen cannot be farmed for levels. Missions still count in Zen.

**Daily Challenge**
- Seed = `yyyymmdd` of the UTC date. All gameplay randomness already flows from `GameManager.Rng`, except the kart's start lane, which is changed to use it too. Scenery stays cosmetic and random.
- A **modifier of the day**, picked from the date: `Icon Party` (icon prompts from gate 1), `Shuffle Storm` (shuffles from gate 5, more often), `Liar's Day` (more lying ink, earlier), `Avoid Rush` (avoid rows from gate 10). Each is a `TwistOverrides` on the ramps.
- Everyone races on equal terms: no revive, no head-start shield, no body perks, no boost upgrades (power-ups at base duration). *(My call: it is the one mode built to be compared.)*
- **First attempt of the day is ranked**: its points set the tier and are kept as today's ranked score. Later attempts are practice: normal coins, no tier chest.
- Tier chest on the first attempt: Bronze ≥ 500 points → 100 coins, Silver ≥ 1,500 → 200, Gold ≥ 3,000 → 350. Thresholds live on the `ModeDef`. *(My call; tune in the playtest.)*

### Screens

- **Modes screen** (replaces the stub): one card per mode (icon, name, rules line, state: selected, locked "LEVEL N", NEW badge, Daily shows "PLAYED" or the modifier). Tapping an unlocked card selects it and starts the run.
- **Main menu**: PLAY plays the selected mode; the mode name sits on the button's second line ("CLASSIC", "ZEN"...). Selection is saved. MODES shows a NEW badge when a mode has unlocked since it was last opened.
- **HUD**: Time Attack shows a countdown pill with +1 / −3 pops; Zen shows gates instead of score; Daily shows the modifier name in the countdown.
- **Pause**: in Zen the menu button reads FINISH and ends the run with rewards.
- **Game over**: title per mode ("TIME!", "ZEN RUN", "OOPS!"); Daily adds the tier won or "PRACTICE".
- Layouts follow the existing responsive rules (portrait and landscape builders in `UIKitBuilder`).

### Analytics

`run_start` and `run_end` gain `"mode"`; Daily also `"ranked"`.

## Part 2: Daily

### Clock

`IClock { DateTime UtcNow }`; `SystemClock` in the game, `FakeClock` in tests. A day = the UTC date. Everything resets at 00:00 UTC. The Daily screen shows the countdown to the next reset.

### Login calendar

| Day | 1 | 2 | 3 | 4 | 5 | 6 | 7 |
|---|---|---|---|---|---|---|---|
| Reward | 50 | 75 | 100 | Taffy boost +1 level (250 coins if maxed) | 150 | 200 | **Mystery chest**: 300 coins + an exclusive |

- One claim per UTC day, by tapping CLAIM on the Daily screen.
- Streak: claiming the day after the last claim advances. A gap of one missed day is forgiven **once per 7-day cycle** (the streak freeze). Any longer gap, or a second miss in the cycle, restarts at day 1. After day 7, the next claim is day 1 of a new cycle.
- **Clock guard**: the profile stores the last claimed day number. A day that is not later than it can never be claimed. Moving the clock back only makes the calendar wait.

**Mystery chest**
- Shows "?" until opened, then reveals one item picked at random from the **calendar exclusives the player does not own**. The pick is saved in the same write as the claim, so reloading cannot reroll it.
- All owned → 500 extra coins and "COLLECTION COMPLETE!".
- Starting pool, 8 items, all colour or recoloured-particle work (no Blender): paints **Sugar Star** (exists), **Cotton Cloud**, **Midnight Mint**; driver colours **Gold Foil**, **Bubblegum Pop**, **Starlight**; trails **Golden Sprinkles**, **Heart Comet**. Final colours are the builder's call.
- Exclusives appear in the shop with a "DAY-7 CHEST" lock (as Sugar Star does today) and cannot be bought.

### Missions

- Three a day: easy, medium, hard. Rewards 50 / 80 / 120 coins and 20 / 40 / 60 XP. All three done → a 150-coin chest.
- Picked from a template pool by the UTC date, so they are stable all day.
- `MissionTemplate` (ScriptableObject): kind, difficulty, target, text with `{n}` / `{colour}`, and scope: **per run** ("reach combo x4 in one run") or **today** ("clear 40 gates").
- Pool: pass N gates of colour X · reach combo xN · get N Perfects · beat N lying signs · clear N AVOID rows · reach zone N · collect N gumdrops · use N power-ups · score N in Time Attack · play N runs in any mode · finish a Zen run of N gates.
- `MissionTracker` listens on `GameEvents` only; no gameplay code changes for missions. Rows need the colour and twist of each cleared gate, so `GateCleared` (or a new event) carries them.
- Completed missions are claimed by tapping them on the Daily screen (coins fly to the counter).
- **Reroll**: one a day, on one unclaimed mission. Arsmi: behind a rewarded ad (pays only on `OnAdFinished(true)` for a request the game made). Elsewhere: free.

### Daily screen

Replaces the "Screen Missions" stub. Three blocks: calendar strip (7 stickers, today highlighted, CLAIM), the three missions (progress bars, CLAIM, reroll), and the Daily Challenge card (modifier, status "NOT PLAYED / RANKED 2,310 SILVER", tier thresholds, PLAY, reset countdown). Portrait stacks the three; landscape puts the calendar across the top and missions and challenge side by side. Scrolls if it does not fit.

**Badge** on the menu's DAILY button when: the calendar can be claimed, a finished mission is unclaimed, or today's challenge is not played (and Daily is unlocked).

## Save data

Profile v5 (migration from v4 fills defaults):
- `SelectedModeId`, `SeenModeIds`, `BestTimeAttack`
- calendar: `CalendarDay` (1–7 next to claim), `LastClaimDayNumber`, `FreezeUsedThisCycle`
- missions: `MissionDayNumber`, three `{templateId, progress, claimed}`, `MissionChestClaimed`, `RerollUsedDay`
- daily: `ChallengeDayNumber`, `ChallengeRankedPoints`, `ChallengeTier`
Day numbers = days since 2026-01-01 UTC.

## Tests (EditMode)

- Each rules class: Classic ends on a wrong gate; Zen bumps and never ends, scores nothing; Time Attack −3 s / +1 s and ends at 0; Daily seed from date, no revive/head start/perk.
- Same Daily seed → identical row sequence (twists, colours, start lane).
- Calendar with `FakeClock`: next-day advance, one-gap freeze once per cycle, reset after longer gaps, day 7 → day 1, clock rewind grants nothing.
- Mystery chest: never a duplicate; all owned → coins; pick persisted.
- Missions: same date → same three; per-run vs today scope; reroll once; chest after all three.
- Profile v4 → v5 migration.

## M3 exit check (plan §10)

Day rollover verified with a fake clock; the same date gives the same Daily road on two machines (the determinism test plus two dev-build captures with the same date).

## Left to the builder

Exact colours and names of the new exclusives, card art and icons, the bump's feel, mission targets per difficulty (tune against `ECONOMY.md`), and layout details within the existing UIKit style.
