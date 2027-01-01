# Candy Karts: Production Plan

Written 2026-12-28. Moves the game from prototype to production.
Sections 1–3 cover the game (creative direction and design), 4–7 the meta (Shop, Modes, Daily),
8–9 the platform and the technical work, and 10–12 the plan.

---

## 1. Where the prototype stands

**What is already strong (keep it):**
- The hook. "Read the word, not the colour" is a real Stroop test that anyone gets in about 3 seconds.
- The twist ladder: lying ink, then icon prompts, then shuffles, then AVOID rows, one new twist per zone.
- The feel: the speed curve, the zone surge, FOV kick, speed lines, the two-beat crash stun, the 3-2-1 resume.
- The foundation: data-driven ScriptableObjects, pooling, the `GameEvents` hub, one responsive hierarchy,
  the Arsmi SDK (mute, fullscreen, rewarded ad, save mirror), and a screenshot harness.

**What keeps it a prototype.** These come from playing it as a designer:

| # | Problem | Why it hurts |
|---|---|---|
| 1 | **Nothing to do between gates.** Each row is one decision, then 1–2 s of waiting. | The hands are idle most of the run, so the game feels thin after about 5 runs. |
| 2 | **No skill ceiling beyond "don't fail".** Reading the sign instantly scores the same as dodging in at the last frame. | Stroop is a test of *speed vs accuracy*, but the game only measures accuracy. Good players have nothing to show off. |
| 3 | **The lie arrives at score 3 with no safety net.** | A new web player's first runs end at a score of 3–6, before they have understood the trick. One mistake ends the run, so the first session is short and feels unfair. |
| 4 | **Coins have no sink.** The screenshots show 213 coins and nothing to buy. | Earned rewards that cannot be spent quickly become noise. |
| 5 | **No reason to come back tomorrow.** | The Shop, Modes, Daily and Ranks screens are stubs. |
| 6 | **Score = number of gates.** | Scores tie, the number is small and dull, and leaderboards flatten out. |
| 7 | **The theme loops after zone 4** (`theme = zone % 4`), and no new twist comes after AVOID. | A strong player sees everything in about 60 s. |

---

## 2. Creative pillars

Every feature below is checked against these four pillars.

1. **Read, don't look.** Every mechanic tests perception or reading under speed. If a feature works with your eyes shut, cut it.
2. **Snackable.** A run lasts 30–120 s. From the menu to the road takes one tap. Retry takes one tap.
3. **Sweet, never mean.** Failing is funny (stun stars, a dizzy face), and a comeback is cheap: revive, shield, Zen mode.
4. **Sticker Pop.** Die-cut white outlines, hard shadows, tilted stickers, Lilita One. New UI and art match this look exactly.

**Target player:** someone on a web portal on a laptop or phone, playing 5–15 minutes, who has never heard of the Stroop effect.
**Secondary player:** a score-chaser on the leaderboard and Daily Challenge.

---

## 3. Making the run interesting (core loop changes)

Ordered by impact. Items 3.1–3.5 are the "fun pass" and come before any meta work.

### 3.1 Sweet Timing: reward reading fast *(biggest single change)*
Each row has a decision window that runs from the moment it becomes the current row until it is judged.
When the kart **settles** in the correct lane and stays there, the gate is graded:

| Grade | Settled with this much of the window left | Points |
|---|---|---|
| **PERFECT** | ≥ 55% | 30 × combo |
| **GREAT** | ≥ 25% | 20 × combo |
| **SWEET** (late) | < 25% | 10 × combo |

- **Combo:** each Perfect or Great adds +1 to the multiplier (cap x8). A Sweet holds the multiplier. A wobble (leaving the correct lane after settling) drops the grade by one step.
- This creates the real Stroop tension: commit early for points, and risk the ink tricking you.
- **Split `Score` into `Gates` and `Points`.** Gates still drive zones and difficulty. Points become the score, the best and the leaderboard metric.
- Every grade gets feedback: popup text (the `ScorePopLabel` already exists), a pitch-stepped chime, and a small sprinkle burst on Perfect.

### 3.2 Candy on the road: decisions between rows
- **Gumdrop trails** (coins) snake across lanes between rows. Collect-by-lane, pooled like everything else.
- **Pickups** (power-ups, §3.3) appear in one lane, from gate 8 on, about 1 in 8 rows.
- The risk: chasing a far-lane pickup puts you in the wrong place to read the next sign.
- Gate coin payout drops to about a third of its current value, so the trails carry most of the income.

### 3.3 Power-ups (four from the spec, plus one signature)
| Power-up | Effect | Upgradeable (Shop) |
|---|---|---|
| Sprinkle Shield | Absorbs one wrong gate. The combo is kept. | — (consumable "Head-start Shield" in the shop) |
| Taffy Time | World speed x0.6 for 8 s | Duration 8 → 14 s |
| Coin Magnet | Pulls gumdrops from every lane for 10 s | Duration 10 → 18 s |
| Double Coins | x2 coins for 15 s | Duration 15 → 25 s |
| **Truth Specs** *(new)* | The ink stops lying for 8 s (signs are printed in their true colour) | Duration 8 → 12 s |

At most one of each is active at a time. Active ones show as `PowerUpHudIcon`s down the left edge, per the spec.

### 3.4 Sugar Rush (fever)
- Perfects fill a candy meter. When it is full, the next row starts **Sugar Rush**: 5 s at boosted speed, invulnerable, every gate smashes into confetti for x2 points, and the music goes up an octave.
- This gives the pacing a tension-and-release rhythm. Each rush is a reward for reading well.

### 3.5 First-run onboarding and failure
- **First 3 runs:** the lie starts at gate 6, not 3. The first lie is staged: the road slows, and a callout reads "THE INK LIES! Read the WORD." Lane hints appear until the player's first correct choice.
- **Revive:** after the crash stun, offer CONTINUE? (5 s ring). Pay 50 coins (the price rises each time, from a table) or watch a rewarded ad. Once per run.
- **Near miss:** switching into the correct lane in the last 10% of the window plays "PHEW!" and a slow-mo blip. Near misses produce good memories.
- The game-over line already names the mistake. Add the fail cause (Lie / Icon / Shuffle / Avoid) to analytics, because it is the main tuning signal.

### 3.6 Content: break the 4-zone loop
Add 4 more zones (8 in total) before the cycle repeats, each bringing one new twist:

| Zone | Theme | New twist |
|---|---|---|
| 5 | Licorice Night | **Late signs**: the sign shows only at closer range (fog) |
| 6 | Gummy Jungle | **Ink rule** (task switching): signs with an eye badge mean "pick the INK colour". This is the strongest cognitive twist available. |
| 7 | Cotton-Cloud Heights | **Double rows**: two rows back to back, 0.5 s apart |
| 8 | Caramel Factory | **Mix**: all twists at the highest rates |

After zone 8 the themes cycle with the speed held at `maxSpeed` and twist rates at their late values.
Every new zone is an inspector job (a `ZoneDef` and the `TwistRamp` fields), plus Blender renders from `Tools/world3d`.

---

## 4. Meta structure

```
            ┌───────────── Daily (calendar · 3 missions · Daily Challenge) ────────────┐
            │                                                                          ▼
  RUN ──► coins + XP ──► Player Level ──► unlocks (modes, karts) ──► SHOP ──► new look/boosts ──► RUN
            ▲                                                                          │
            └──────────── Modes (Classic · Zen · Time Attack · Daily) ─────────────────┘
```

- **Player Level (1–30).** XP per run = Points / 10, plus mission XP. The level is the spine for all unlocks
  (the spec already uses `unlockLevel` on shop items and modes). Curve: `xpToNext = 100 + 60 × level`.
- **Currency.** **Coins** only, earned in play. No Flux, no premium currency, no IAP (decided 2026-12-28).
- **Cosmetics carry no stats.** This keeps the leaderboards fair. Power progression lives only in the Boost upgrades, which change durations, not scoring rules.

### Economy targets (tune after playtest)
| Source | Coins |
|---|---|
| Average run (new player / engaged player) | ~25 / ~80 |
| 3 daily missions + all-done chest | 50 + 80 + 120 + 150 = 400 |
| Login calendar | 50–300 per day |
| Rewarded ads (capped) | double coins on run end, 50 free coins in the shop every 4 h |

An engaged player earns about **800–1,000 coins a day**. That should mean one common item a day in week 1,
and one premium coin item every 4–6 days in weeks 2–4.

---

## 5. Shop

**Tabs:** KARTS · DRIVERS · TRAILS · BOOSTS. The coin chip sits top-right, and the selected item previews **live on the idle menu road** behind a translucent panel. The menu road already runs; use it.

| Tab | Launch content | Prices (coins) |
|---|---|---|
| Karts | 6 recolours of the classic body (from `sampleShop`) + 4 new body shapes + 2 legendary | 500–1,500 / 2,500–6,000 / LV 20 + 12,000, or calendar-exclusive |
| Drivers | Mascot plus 5 hats/skins (helmet tint, candy hats) | 400–2,000 |
| Trails | Sprinkles, bubbles, stars, hearts, rainbow, licorice smoke | 600–3,000 |
| Boosts | 4 power-up upgrades × 5 levels (250 → 4,000) · consumables: Head-start Shield (150), Zone Skip to zone 2 (300) | as listed |

- **Daily Deal:** one featured item at 30% off, rotating at the UTC reset. This links the Shop to the Daily loop.
- **Card states** (from the spec): default, equipped (ink ring), locked-by-level (padlock + "LV 8"), owned, can't afford (price shown in red).
- **Art:** build karts like the gates: a white tintable body layer plus an untinted detail layer, rendered from `Tools/kart3d`. A recolour then costs a single colour value, not a new render.

---

## 6. Modes

| Mode | Rules | Unlock | Rewards | Leaderboard metric |
|---|---|---|---|---|
| **Classic** | Endless. One mistake ends the run (shield and revive aside). | Start | Full | `score` |
| **Zen** | A wrong gate is a soft bump: no game over, no points, the twists still ramp. For practice and relaxing. | Start | 50% coins, missions count | none |
| **Time Attack** | 60 s. A wrong gate costs −3 s. Perfects add +1 s. | LV 5 | Full | `time_attack` |
| **Daily Challenge** | Seeded from the UTC date, with a fixed modifier of the day ("Icon Party", "Fog Day", "Shuffle Storm"). The first attempt is ranked; later attempts are practice. | LV 3 | Bronze/Silver/Gold tier chest | `daily` (see §8) |
| *Post-launch:* **Brain Blitz** | Only the Ink-rule and Avoid twists, from gate 1 | LV 12 | Full | `blitz` |
| **Party (Pocket Console)** | 1–4 phones control separate karts on one desktop screen. The screen divides into player views. Everyone faces the same gate row; a wrong gate eliminates that kart, and the last kart standing wins. One phone plays the solo game. | — | — | none |

The **Pocket Console Party** flow (phone pad and big screen, per-player profiles) is built on branch `pocket-party`. It is pending the owner's real-phone, WebGL and `pocket:check` runs (`PocketConsole/README.md`) before release. Online rooms are a separate future mode.

**Mode card states:** selected, default, locked (shows the level), NEW badge.

---

## 7. Daily

One **DAILY** screen in three blocks. The menu button shows a `NotificationBadge` whenever something can be claimed.

1. **Login calendar (7 days):** 50 · 75 · 100 · Taffy upgrade token · 150 · 200 · **Day-7 chest** (300 coins + a guaranteed calendar-exclusive trail or kart piece; collect 4 pieces for the exclusive kart).
   One **streak freeze** a week is applied automatically. Missing two days resets the calendar to day 1 (one missed day is forgiven).
2. **Three missions** (easy, medium, hard), drawn from a template pool. Rewards are 50 / 80 / 120 coins plus XP. When all three are done, a chest (150) unlocks. One reroll a day, behind a rewarded ad.
   Template pool: pass N gates of colour X · reach combo xN · get N Perfects · beat N lying signs · clear N AVOID rows · reach zone N · collect N gumdrops · use N power-ups · score N in Time Attack · play N runs in any mode.
3. **Daily Challenge card:** today's modifier, the player's attempt status, tier thresholds, and the reset countdown (`HH:MM:SS`).

**Rules:** everything resets at 00:00 UTC. The clock comes from the device's UTC time. If the clock jumps backwards, nothing is granted twice: the profile stores the last claimed day, and only later days can be claimed. Coins are a soft currency, so this guard is enough.

---

## 8. Platform and monetisation (Arsmi Games SDK)

| Feature | Plan |
|---|---|
| Rewarded ads | Revive, Double Coins (already built), shop free coins (every 4 h), mission reroll, Day-7 chest ×2. Cap at about 6 a day. Pay out only on `OnAdFinished(true)` for a request the game made itself (the pattern `GameOverScreen` already uses). |
| Commercial break | Call `CommercialBreak("session-complete")` when the player leaves the game-over card. The platform decides whether an ad is due, and the game resumes on `OnCommercialBreakFinished` either way. |
| Leaderboards | `score` (Classic points), `time_attack`, `daily`. The platform renders the boards and there is **no read API**, so the in-game **Ranks** screen becomes **Records** (personal bests per mode, lifetime stats, best combo), with a "see the leaderboard" hint pointing to the platform. |
| Daily leaderboard | Open question for the platform team: can a metric be reset daily, or should we use a dated key such as `daily_20261228`? |
| Save | The existing PlatformMirror flow. Profile v2 (§9) must migrate v1 saves. |
| Analytics | `Emit` events: `run_start(mode)`, `run_end(mode, points, gates, zone, fail_twist, duration)`, `shop_buy`, `mission_done`, `ad_offer/ad_watch(placement)`, `revive`. |

---

## 9. Technical plan (what changes in the code)

| Area | Work | Size |
|---|---|---|
| **Run scoring** | Split `GameManager.Score` into `Gates` + `Points`. Add a combo, a grade evaluator in `GateRowSpawner`/`GateRow` (settle time inside the window), and new `GameEvents.GateGraded`. | M |
| **Determinism** | `GateRowSpawner`, `GameManager` and `KartController` each seed their own `System.Random` from `TickCount`. Add one `RunRandom` (seedable) for everything that affects gameplay, and keep scenery on a separate cosmetic RNG. The Daily Challenge needs this. Add an EditMode test: same seed → identical row sequence. | S |
| **Mode rules** | `ModeDef` SO + `IRunRules` (`OnWrongGate`, `Tick`, `IsOver`, `Seed`, `RewardMultiplier`). `GameManager.Crash`/`FinishRun` delegate to it. Implementations: Classic, Zen, TimeAttack, Daily. | M |
| **Revive** | New `GameState.ReviveOffer` between `Crashing` and `GameOver`. Update `IsDuringRun()`. | S |
| **Pickups and power-ups** | `PickupDef` / `PowerUpDef` SOs, pooled pickups spawned with rows, a `PowerUpController` for active timers, HUD icons, and shield handling in the judge. | L |
| **Sugar Rush** | Meter in `GameManager`, a rush state flag (the judge always passes), FX and audio. | M |
| **Profile v2** | `PlayerProfile.CurrentVersion = 2`: XP/level, inventory by category, equipped per category, upgrade levels, consumables, mission state, calendar state, daily attempt, per-mode bests, onboarding flags. A migration from v1 is required because live players already have saves. | M |
| **Shop** | `ShopCatalog` SO / `ShopItemDef` (id, category, priceCoins, unlockLevel, unlockSource (shop / calendar / level), art refs). `Inventory` service, `KartAppearance` (body tint, driver, trail), and a Shop screen built from the UIKit prefabs. | L |
| **Missions and daily** | `MissionTemplate` SO pool, a `MissionTracker` listening on `GameEvents`, a `DailyService` with an `IClock` abstraction (testable), the calendar, and the Daily screen. | L |
| **Modes screen** | Mode cards, the level lock, mode passed into `StartRun(ModeDef)`. | S |
| **Settings** | Music/SFX split, on-screen arrows, reduced motion, colour names on gates (colour-blind option from the spec). | S |
| **Tests** | EditMode tests: economy formulas, grade thresholds, mission progress, daily rollover (including clock rewind), profile migration v1→v2, seeded determinism. | M |
| **Budget** | WebGL under 8 MB (Brotli). Report the size at each milestone with the SDK's Build Size window. | S |

The architecture already supports this well: gameplay raises events and the UI listens, so missions, achievements and analytics can plug into `GameEvents` without touching gameplay code.

---

## 10. Roadmap

Milestones run in this order. Each ends with a playtest gate, not a date.

| Milestone | Scope | Exit criteria |
|---|---|---|
| **M1: Fun pass** | §3.1 Sweet Timing + Points/combo · §3.2 gumdrop trails · §3.3 power-ups · §3.5 onboarding, revive, near miss · `RunRandom` · analytics events | 5+ fresh players: median first-session runs ≥ 6, at least 60% reach zone 2 by run 5, and they ask for "one more". |
| **M2: Progression and Shop** | Profile v2 + migration · Level/XP · Shop (4 tabs, launch content) · tintable kart pipeline · economy tuning | A full shop loop on a v1 save migrated without loss; the economy sheet matches the observed earn rate within ±20%. |
| **M3: Modes and Daily** | `IRunRules` + 4 modes · Daily screen (calendar, missions, Daily Challenge) · notification badges | Day rollover verified with a fake clock; same seed gives the same Daily on two machines. |
| **M4: Platform and polish** | Capability layer + three build targets (§14) · responsive matrix · Ranks/Records (§13) + SDK leaderboard read API · commercial break · Android back/haptics · Settings · Sugar Rush · audio pass · accessibility · performance and size | Platform publish gate passes. 60 fps on a mid-range phone. Under 8 MB. |
| **M5: Content and launch** | Zones 5–8 with their twists · Brain Blitz · trailer and screenshots · soft launch | Hit the KPIs in §11 at soft launch. |
| **Post-launch** | Party mode polish and publish · seasonal events (a winter zone skin, event missions) · new karts monthly | |

---

## 11. KPIs to watch

| Metric | Target at soft launch |
|---|---|
| D1 / D7 retention | ≥ 30% / ≥ 10% |
| Runs per session | ≥ 6 |
| Median run length | 45–90 s |
| Players reaching zone 2 in session 1 | ≥ 60% |
| Rewarded ad opt-in (at the revive offer) | ≥ 25% |
| Daily screen visit rate (DAU) | ≥ 50% |

---

## 12. Decisions

### Decided (2026-12-28)
1. **Score = Points (Sweet Timing).** The gate count is shown as "distance" and still drives zones and difficulty.
2. **Ranks stays and becomes online ranks.** On Arsmi Games it fetches the platform's players and shows where the player ranks. Multiplayer arrives later and uses the same screen. Off the platform (itch, Android) it shows personal Records only. See §13.
3. **No Flux.** Coins are the only currency. Legendary items unlock through the level, calendar pieces or high coin prices.
5. **Android launches without ads** (decided 2026-12-28). Ad offers (revive by ad, double coins, reroll, free coins) are hidden there; an ad network may come in a later update.
4. **Three targets from one codebase:** Arsmi WebGL, standalone WebGL (itch.io etc.) and Android in portrait. Screens must be responsive on any device. See §14.

### Still open
- **Leaderboard read API (platform/SDK work).** SDK 4.5.7 cannot read leaderboard entries ("No API in either SDK"). The in-game Ranks screen needs an SDK addition, for example
  `LeaderboardFetch(metricKey, scope: today|week|all, around: self, limit)` → `OnLeaderboardEntries(json)` with rank, display name, avatar and score, plus the player's own rank.
  Since Arsmi Games is our platform, this is SDK work rather than a blocker. Until it exists, Ranks shows Records.
- **Daily leaderboard key:** decide alongside the read API: a daily-reset metric, or dated keys like `daily_20261228`.


---

## 13. Ranks (online) and multiplayer

| Context | Ranks screen shows |
|---|---|
| Arsmi Games, read API available | TODAY / WEEK / ALL TIME tabs · podium (top 3) · scrolling rows · the player's own row pinned at the bottom, with "you are #N". One board per mode (`score`, `time_attack`, `daily`). |
| Arsmi Games, logged out | The same board, with the pinned row replaced by "Log in to get ranked" (`RequestLogin("leaderboard")`). |
| itch / Android / bridge not connected | **Records**: bests per mode, best combo, lifetime gates, runs played, zones reached. No fake online rows. |

- **Code shape:** an `IRankProvider` with `ArsmiRankProvider` and `LocalRecordsProvider`, picked at runtime from `ArsmiPlatform.IsOnPlatform`. The screen only consumes rows, so multiplayer results plug into the same view later.
- **Multiplayer (post-launch):**
  - Online **Challenge** races on Arsmi, using the SDK's `ChallengeReady/State/Result` and `OnChallengeLeaderboard`. Players share the same seeded road (this is why `RunRandom` matters) and see each other's ghost karts. Highest points, or last one standing, wins.
  - Local **Party** mode on desktop through Pocket Console.

---

## 14. Platform targets and capability switching

One build per target, one codebase. **Nothing checks the build target to decide what to show.** UI asks a single `Platform` capability layer, so the itch build is literally "the Arsmi build with no bridge answering".

| Capability | Arsmi WebGL | Standalone WebGL (itch) | Android (portrait) |
|---|---|---|---|
| Detection | Bridge connected (`ArsmiPlatform.IsOnPlatform`) | Bridge silent. `PlatformKnown` times out to false. | Build target (no bridge exists) |
| Platform mute button | Platform chrome; in-game Sound stays as its own layer | In-game Sound only | In-game Sound only |
| Fullscreen button | `RequestFullscreen()`, hidden while fullscreen | Browser `Screen.fullScreen` toggle | Hidden (always fullscreen) |
| Save | PlatformMirror (cloud) | PlayerPrefs / IndexedDB | PlayerPrefs |
| Rewarded ads (revive, x2 coins, reroll, free coins) | Yes | Hidden | Hidden at launch (see open decision) |
| Commercial break | Yes | No | No |
| Ranks | Online board | Records | Records |
| Login prompt | Yes (when logged out) | Hidden | Hidden |
| Pocket Console / Party | Desktop only | No | No |
| Input | Keys, mouse, touch | Keys, mouse, touch | Touch, swipe, optional arrows, **Android back button = pause / back** |
| Haptics | — | — | Short vibration on crash, Perfect, purchase (setting) |

**Rules:**
- Every ad, login or online button binds to a capability flag (`Platform.CanShowRewarded`, `Platform.HasOnlineRanks`, etc.) and **is removed from layout**, not greyed out, when the flag is off. Use `ResponsiveRect`'s "shown" flag or a `CapabilityGate` component.
- The itch build must never wait on the bridge: a short handshake timeout (about 1.5 s), then continue offline. Saves already handle "the platform never answered".

**Android specifics:**
- Portrait locked.
- Safe area and notches are covered by `SafeAreaFitter`; test on tall (20:9) and short (16:9) phones and on tablets in portrait.
- Back button: in a run it pauses, on a sub-screen it goes back, on the main menu it shows a quit confirm.
- Pause on `OnApplicationPause`.
- Target 60 fps on mid-range devices, with a 30 fps fallback setting.
- App size target under 50 MB.
- Before the store: privacy policy, Play Console listing, IAP not needed (coins only).

**Responsive on any device** (it already switches between a portrait and a landscape layout; extend it so it holds everywhere):
- Test matrix: 360×640, 390×844, 412×915 (20:9), 768×1024 / 820×1180 (tablet portrait), 1024×768, 1280×720, 1920×1080, 2560×1080 (ultrawide), and itch's embedded iframe sizes (e.g. 960×600).
- Add a **tablet** band (aspect 0.6–1.0): portrait layout with capped content width, so cards don't stretch.
- Meta screens (Shop grid 2 → 3 → 4 columns, Ranks list, Daily blocks) use layout groups that re-flow by available width, not two fixed layouts.
- Extend `CaptureDirector` to shoot every screen at every size in the matrix. That becomes the responsive regression check.
