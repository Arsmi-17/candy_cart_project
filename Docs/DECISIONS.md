# Decisions

Deviations from the handoff spec and why.

## Gate row spacing and road speed (2026-12-23)
- Spec (`game-balance.json -> rows/speed`) dealt the next row ~1.5 s behind the current one. With our 3D
  camera that put the next row's door tops just above the current arches, where they read as a glitch.
- `rowSpacing` 26 -> 40 m (spawn stays 62 m): rows line up down the road but never overlap on screen.
- To keep the pace, `startSpeed` 16 -> 20 and `maxSpeed` 30 -> 34 (same `speedPerGate`).
  Gap between rows: ~2.0 s at the start, ~1.2 s at top speed (spec: 1.5 s / 0.86 s).
- The HUD prompt plate lifts to stay clear of the row behind it (PromptFollower.clearRowBehindPx).

## Scenery and sky rendered from 3D (2026-12-23)
- Mountains, roadside trees, sun and clouds are Blender renders (Tools/world3d, Blender/*.blend),
  same toon + ink look as the kart. Parts that take the zone colour are rendered white and tinted
  in game; frosting, trunks and details are separate layers that are never tinted.

## 3D gates, road and roadside environment (2026-12-23)
- Gates: 3D candy arch (Tools/world3d/build_props.py), same three layers as before (body tinted per
  door, dark doorway, untinted pearls + gloss + rim). Sprites rewritten in place, so GateRow is unchanged.
- Road: chocolate-bar tile (one block per lane; lane dashes sit in the grooves) and a candy-cane kerb,
  still tinted per zone.
- Ground: tiled grass strips ride on each TrackSegment (so the ground scrolls) and fade with zone
  changes; a second ScenerySpawner scatters 96 ground props (tufts, bushes, flowers, mushrooms,
  gumdrops) tinted from the zone's ground colour.
- Run "Rebuild Scenery" after "Rebuild UI Kit + Screens": the UI kit builder re-creates the flat kerb stripes.

## Icon prompts (2026-12-23)
- New difficulty step (not in the spec): from score 12, 35% of rows ask with the target door's emblem
  instead of the colour word ("FIND THE ICON"); 50% from score 25. GameConfig: iconFromScore,
  iconChance, iconLateFromScore, iconChanceLate.
- Icon rows never use the Stroop lie (an icon has no ink to lie with); word rows keep it.

## Pacing and twists: a reason to replay (2026-12-23)

Playtest feedback: speed felt constant and the pattern was learned within a zone, so the run went flat.

- **Speed curve.** Target speed = start + zone x `zoneSpeedStep` (2.6) + gates-in-zone x `speedPerGate` (0.22), capped at `maxSpeed` 44 (was 34). The road eases toward the target at `acceleration` 3 u/s², so the climb is continuous instead of a jolt per gate. Each new zone adds a `zoneBoostSpeed` (+7) surge that decays over 1.8 s, which the player feels as the SPEED UP moment. At 44 a row is the current one for about 0.9 s, which is meant as the end of the curve.
- **Feel.** The camera FOV widens up to 5° with pace, plus 4° during a surge. Speed lines (HUD, `SpeedLinesView`) scale with pace and peak in the surge. The kart's drive animation speeds up with the road. The run music rises in pitch by 2.5% per zone (max 1.15). The zone chip reads "ZONE n - SPEED UP!", backed by a synthesized "boost" whoosh.
- **One new twist per zone** (`TwistRamp` in GameConfig):
  - Zone 2: icon prompts.
  - Zone 3: shuffles. The named door swaps lanes with another between z 37 and z 25, driven by distance so the swap always ends before the reaction window. Caption "FOLLOW THE …", violet pill.
  - Zone 4: AVOID rows. Any door but the named one is safe. Caption "AVOID THE …", red pill and a red slash over the word or icon.

  Twists combine later in a run. Icon rows still never use the lying ink.
- **NEW BEST!** A banner and jingle play the moment a run passes the previous record (`GameEvents.NewBestReached`).
- The game over line reads "Sign said AVOID X" when an avoid row was failed.

## Arsmi SDK: mute, fullscreen, local save (2026-12-25)

SDK: `com.arsmi.gamehub` 4.5.7 (already in the manifest, which tracks the default branch; pin `#v4.5.7` before shipping).

- **Mute** was already wired in `ArsmiPlatform`. `OnMuteChanged` is subscribed from the boot scene, so the platform's probe is acknowledged. A platform mute or an ad on screen sets `AudioListener.volume = 0` (`AudioManager.ApplyMute`). The in-game Sound button reports back with `SetMuted`. No change was needed.
- **Fullscreen.** `OnFullscreenChanged` was already acknowledged (it re-fits the layout). New: a fullscreen button on the main menu (both orientations) and the landscape HUD (`FullscreenButton`, `ArsmiPlatform.ToggleFullscreen`):
  - On the platform it calls `RequestFullscreen()`, never `Screen.fullScreen`, because only the platform can size its iframe.
  - The SDK can only *enter* fullscreen, so the button hides while the platform reports fullscreen. Esc or the platform's own control exits.
  - Off the platform the button toggles the window.
  - Icon: `icon_fullscreen`, drawn by `Tools/make_kit_sprites.py`.
- **Save: platform mirror** (`SaveTarget.PlatformMirror`, publish wizard answer "saves locally and mirrors to Arsmi Games").
  - Every write goes to PlayerPrefs (IndexedDB on WebGL) through `ArsmiSave`, which mirrors it to the player's account. Reads are always local.
  - The profile is one JSON value (`candykart.profile`), with the last good copy kept as `.bak`. Old save files are migrated once.
  - The SDK drops mirror writes made before the cloud save arrives, so `SaveSystem` starts ArsmiSave in LocalOnly and switches to PlatformMirror on `DataReady` / `OnDataChanged`. At that point the account's values win (another device, a merged guest). If the account has no Candy Karts profile yet, the local one is uploaded.
  - `SaveSystem.Reloaded` makes the menu and audio re-read. Saves are flushed at run end, on focus loss (tab switch on WebGL), on pause and on quit.

## M1 fun pass, part 1: Sweet Timing, revive, new-player ramp, seeded runs (2026-12-28)

Plan: `Docs/PRODUCTION_PLAN.md` §3. Owner decisions: the score becomes points, there is no Flux, and Android ships without ads.

**Sweet Timing.**
- Each row has a decision window. It opens when the row becomes the one to read; for a shuffle row it opens when the doors stop moving. It closes at the judge line.
- `GateRow.TrackSettle` records where the kart settled in a passing lane, and forgets it if the kart leaves that lane, so wobbling costs the grade.
- Distance is used, not time, so the grade does not depend on speed.
- Grades: PERFECT (≥ 55% of the window left) 30 points, GREAT (≥ 25%) 20, SWEET 10. Under 8% left, a SWEET is shouted as PHEW! (the near miss).
- Combo: PERFECT and GREAT add 1, SWEET holds it, a crash or a revive clears it. The multiplier is 1 + combo / 3, capped at x8. All values are in `GameConfig`.

**Gates vs Points.**
- `GameManager.Score` is split. `Gates` (distance) still drives zones, speed and twists. `Points` is the score.
- `PlayerProfile` v2 adds `BestPoints` (what NEW BEST! is measured against), `BestMultiplier` and `HasSeenLieTip`.
- `BestScore` keeps the most gates. v1 saves migrate in `Sanitise`, and veterans (RunsPlayed > 0) are not taught the lie again.
- `RunEnded` now carries a `RunResult`. The HUD streak chip now shows `COMBO xN`.

**Revive.**
- New state `GameState.ReviveOffer` sits between `Crashing` and `GameOver`. It counts as `IsDuringRun`, so the HUD stays up.
- The offer runs for 5 s: 50 coins, or a rewarded ad where `ArsmiPlatform.CanShowRewardedAd` is true. Once per run.
- No offer if the run had fewer than 3 gates, or if the player can afford nothing and no ad exists. So itch and Android players without 50 coins never see an offer they cannot take.
- Accepting clears the road and counts in through `Resuming`. Keys: Space takes the coin revive, Esc or N declines. On Android the back button arrives as Esc.

**New players.**
- On the first 3 runs the ink lies from gate 6 (always from 9), not 3 and 5.
- The first lying sign a player ever meets slows the road to 0.6× and shows "THE INK LIES! READ THE WORD" until it is cleared.

**Seeded runs.**
- One `System.Random` per run (`GameManager.Rng`, `RunSeed`, `StartRun(int? seed)`) now feeds the colours, the target door, the lie and twist rolls, and the start lane.
- Scenery keeps its own stream.
- Known gap for the Daily Challenge (M3): twist rolls depend on `Gates` at the moment a row is dealt. A row dealt in the same frame as a judgement could see a different gate count on another machine. Before M3, key the rolls on the row index instead.

**Analytics.**
- `Systems/Analytics.Track` logs events in the editor and development builds: run_start, run_end, gate_missed (with the twist), revive_offer, revive.
- Forwarding to the platform (`GameHubBridge.Emit`, prefixed `candykart.`) is off, because Emit is not a documented analytics feed.

**Tests.**
- `Scripts/Tests/EditMode` has grade thresholds, the multiplier steps, the new-player lie ramp, seeded roll determinism and the profile v1→v2 migration.

**Scene.** Built by `UIKitBuilder`: a Grade Pop and a Lie Hint on the HUD, and `Screen Revive`. Run **Rebuild UI Kit + Screens**, then **Rebuild Scenery**.

## M1 fun pass, part 2: power-ups and gumdrop trails (2026-12-28)

Plan: `Docs/PRODUCTION_PLAN.md` §3.2–3.3. All tuning lives in `Data/Config/PowerUpSet.asset`.

**Power-ups.**

| Power-up | Effect |
|---|---|
| Sprinkle Shield | Absorbs one wrong gate. The gate counts and the streak and combo survive, but it scores 0 and pays nothing. Shout: SAVED!, with a bubble round the kart while held. |
| Taffy Time | Road speed x0.6 for 8 s, eased in and out. |
| Coin Magnet | 10 s. Gumdrops within 16 m slide to the kart's lane and are always collected. |
| Double Coins | 15 s. Gate coins and gumdrops are worth x2. |
| Truth Specs | 8 s, not dealt before gate 10. New signs stop lying, and signs already on the road are put right through `GateRow.RevealTruth` plus a re-raised prompt for the HUD echo. |

- At most one of each runs at a time; picking up a running one refills it. Clocks run only in `Playing`. A crash clears everything.
- The lie roll is still made under Specs and its answer discarded, so a pickup never shifts the seeded road.

**Dealing.**
- `RoadItemSpawner` rides on the new `GateRowSpawner.RowDealt(row, previousZ)` event. Items therefore only exist in a real gap between two rows, and every roll comes from the run RNG in deal order.
- Gumdrop trails: 60% of gaps from gate 1. 5 gumdrops 2.6 m apart, starting 7 m past the nearer row and stopping 4 m short of the farther one. 35% of trails step one lane over halfway. Each gumdrop is 1 coin. The sound climbs a semitone per gumdrop.
- Pickups: 16% of gaps from gate 8, at least 3 gaps apart, placed 62% of the way into the gap. The next sign is already up while the pickup approaches; that is the risk.

**Sorting.** `GateRow.prefab` and `RoadItem.prefab` now carry a SortingGroup at order 0, like the roadside props, so rows, items and props sort by distance. The kart (20) and bursts (40) stay on top.

**Art.**
- `Tools/make_powerup_sprites.py` draws five badges (which double as the HUD timer icons), the gumdrop as a tint layer plus a sugar layer, the shield bubble and a contact shadow.
- Imported at 256 ppu. Badge 0.9 units and gumdrop 0.55 units, set in `PowerUpSet`.

**HUD.** `PowerUpHudView` (built by UIKitBuilder) shows a column of up to 5 slots under the coin chip. Each shades its used time like a clock and blinks in its last 2 s. Pickup shouts reuse the grade-pop spot.

**Build order:** Rebuild UI Kit + Screens → Rebuild Scenery → **Rebuild Power-Ups + Road Items**. The new builder creates the asset only if it is missing, so later tuning is never overwritten.

---

## 2026-12-28: M2 part 1, progression and shop rules

Plan: `Docs/PRODUCTION_PLAN.md` §4–5. Economy model: `Docs/ECONOMY.md`.

**Profile v3.**
- Adds `TotalXp`, `OwnedItemIds` (one list for every tab), an equipped id per tab (kart, driver, trail), `BoostLevels` (indexed by `PowerUpKind`) and `HeadStartShields`.
- v2's `OwnedKartIds` is folded into `OwnedItemIds` on load and then emptied. The field stays only so old saves still read.
- Starter items (`kart_classic`, `driver_mascot`, `trail_none`) are always owned. An equipped id the profile does not own falls back to the starter.
- Only XP is saved; the level is worked out from `GameConfig.Levels`, so retuning the curve can never leave a save holding a level its XP does not reach.

**Level curve** (`LevelCurve` in `GameConfig`): `xpToNext = 100 + 60 × level`, max 30. A run earns `points / 10` XP, minimum 5. `RunResult` now carries `Xp`, `LevelBefore` and `LevelAfter`, and `run_end` analytics include xp and level.

**Shop.**
- `ShopCatalog` asset (`Data/Config/ShopCatalog.asset`, created by `ShopBuilder` only if missing, then tuned in the inspector). It holds the cosmetics and the power-up upgrades.
- `ShopRules` holds the rules as pure functions: card state, buy, equip, upgrade, bonus seconds, head-start shields.
- Buying a cosmetic equips it straight away. A level-locked item shows "LEVEL N" and can be bought at that level. Calendar items show locked until M3 gives them out.
- Tabs are KARTS / DRIVERS / TRAILS, plus BOOSTS for the upgrades and consumables. The spec's "HATS" tab is DRIVERS: helmet tints for now, candy hats once the art exists.

**Launch content is recolours only.** The plan's 4 new kart bodies, 2 legendaries and candy hats need new renders, so they move to M5 content. They are data rows in the catalog when they come.

**Power-up upgrades.** Taffy, Magnet, Double and Specs only; the shield is one charge, so its "upgrade" is the Head-start Shield consumable instead. There are 5 levels at 250 / 500 / 1,000 / 2,000 / 4,000, each adding +10 / 20 / 30 / 45 / 60% of the base duration (rounded to 0.5 s). `GameManager.CollectPowerUp` adds `ShopRules.BonusSeconds`.

**Head-start Shield.** 150 coins, at most 5 held. One goes up automatically at the start of every run while any are held. It is spent and saved the moment it goes up, so quitting does not hand it back. Arming it per run would need a toggle on the menu, which is a UI cost for little gain; revisit if playtests show players want to save them.

**Zone Skip** (plan §5) is deferred to M3. It changes where a run starts, so it belongs with `IRunRules` and the modes.

---

## 2026-12-28: M2 part 2, the recolourable kart

**Pipeline.** `Tools/kart3d/build_kart.py` now renders every frame (12 rear drive frames, plus 24 happy and 24 dizzy hero frames) in three passes:

| Pass | What it holds |
|---|---|
| `raw` | The kart as designed, kept only to check the other two against. |
| `detail` | Everything except the tintable surfaces, which are cut out with a Holdout shader. |
| `mask` | Only the tintable surfaces, written as codes. R = kart body tone (255 lit, 128 shadow), G = helmet tone, B = highlight, A = coverage. |

- Tintable means the chassis and nose base colour (`tint="kart"`) and the helmet dome (`tint="helmet"`).
- Their white racing stripes, the ear pads, cheeks, tongue and lollipop are never tinted. They stay the mascot's pink accents whatever the kart colour, like the mockup's cards.
- A holdout splits each pixel's coverage exactly between the detail and mask passes. So the shader rebuilds the original by adding the two, premultiplied: detail plus the mask turned back into colour with the toon material's own maths (lit = colour, shadow = mix(colour × 0.7, lilac, 0.18), plus the highlight).
- `finish_sprite.py` applies one crop, border and scale to all three passes. The white sticker border goes into the detail layer, only where nothing is tintable.
- **Every frame is checked:** `finish_sprite.py` recomposes it with the original colours and compares it to the raw render, and fails the build if they drift apart (mean error above 1.5/255, or 99th percentile above 24/255).

**In Unity.**
- **Sprite names:** the frame sprites keep their names and GUIDs, but they now hold the detail layer. Each mask (`Art/Sprites/Kart/Masks/<frame>_mask.png`) is attached to its frame as the secondary texture `_MaskTex`, so the frame animators did not change.
- **Shaders:**
  - `Candy Kart/Kart Tint (Sprite)`: the in-game kart, unlit like the other sprites. `KartLook` sets the colours through a property block.
  - `Candy Kart/Kart Tint (UI)`: the menu and game-over heroes, and the shop cards. UI graphics cannot see secondary textures, so `KartLookImage` copies each frame's mask onto its own material instance.
- **One source of truth:** `KartAppearance` resolves the equipped kart, driver and trail from the profile and catalog, with an optional shop preview on top. Every kart renderer listens to its `Changed` event.
- **Trails:**
  - **Effect:** the exhaust's particle sprite and colours (`ShopCatalog.ItemDef.particle`, primary/secondary, and the `rainbow` flag, which picks a random hue per particle).
  - **New particles:** sprinkle, bubble, star and heart, drawn by `Tools/make_trail_sprites.py`. Licorice Smoke reuses the puff in dark colours.

**Build order:** `RebuildAll` now runs `KartFxBuilder` first: frames, masks, tint material, `KartLook`. `UIKitBuilder` adds `KartLookImage` to every hero it builds.

**Size note for M4.** The masks double the texture memory of the kart frames: about +2.5 MB for the 12 drive frames and +14 MB for the 48 hero frames, both CompressedHQ before Brotli. If the WebGL budget (under 8 MB) is tight at M4, the first lever is the hero loops: 24 frames at 576×528 could become 12 frames, or a smaller canvas.

## 2026-12-28: M2 part 3, the Shop screen and XP UI

**Layout.**
- **Shop:** four tabs (Karts, Drivers, Trails, Boosts), a preview panel for the chosen card, and a scrolling grid of cards. In portrait the preview sits across the top above the grid. In landscape it is a tall panel on the left with the grid on the right.
- **Grid width:** `ShopScreen.FitGrid` picks the column count from the viewport width (cards at least 150 px wide, at least 2 columns), so the same screen works on phones, tablets and desktop.
- **Preview panel instead of the menu road:** the preview shows a kart on its own, not the live menu road behind the shop. It is cheaper, reads better on small screens, and needs no camera choreography. The kart in it uses the same tint shader as the game, so what you see is what you race.
- **Trail preview:** the particles are drawn behind the kart, at its sides, as if it had just driven off. On the cards the particles are shown alone.
- **Level and XP:**
  - The main menu has a level chip and an XP bar: under the logo in portrait, under BEST in landscape.
  - Game over shows "+N XP", or "LEVEL N!" on a level-up, as a sticker on the card's bottom-right edge. That spot clears the title and the NEW BEST ribbon in both layouts.

**Cards are built at runtime.** One `Panel_ShopCard` prefab is instantiated per catalog entry, so adding an item to `ShopCatalog.asset` needs no UI work. `ShopCardView` paints one of these states:
- equipped (tick)
- owned
- price
- too expensive (price greyed)
- locked by level (padlock, "LEVEL N")
- locked by source ("DAY-7 CHEST")
- boost level ("LV n / 5")

**Short action labels:** EQUIP, BUY n, NEED n, UPGRADE n, MAXED and FULL, so they fit the narrowest card and the portrait preview button at the same font size.

**Starter trail art:** Puffs now uses the starter puff sprite, so its card is not blank.

## 2026-12-28: Kart bodies with perks, shared paints, layered heroes

**Five kart bodies, each with one small perk.** Until now every kart was the same model in a different colour. Now the KARTS tab sells bodies built in Blender (`Tools/kart3d/build_kart.py`), and colour is a separate choice. Design: `Docs/superpowers/specs/2026-12-28-kart-bodies-design.md`; numbers in `ECONOMY.md`.

**Rule change: cosmetics may carry perks, but perks never touch points.**
- Perks act on coins, power-up durations or the start shield. Nothing else (`PerkRules` has only `Coins`, `Duration`, `StartsShielded`, pinned by `PerkTests`).
- Score, grades, combo and multiplier are the same on every body, so leaderboards stay fair when online ranks arrive.
- **Buggy coins are worked out on the run total** (×1.1 rounded down), not per award. Rounding each 1-coin award up would have paid +40–85% a run.
- **The Pod's free shield** does not spend a bought Head-start Shield.

**Paints and driver colours are shared by every body.**
- The old kart items keep their ids (`kart_*`) and become paints. Saves move to profile v4: the old equipped kart becomes the paint, and each owned old kart grants the body it maps to (`LegacyKarts.BodyOf`).
- The Drivers tab is gone. The KARTS preview has two swatch rows, KART (paints) and DRIVER. Tabs are now KARTS · TRAILS · BOOSTS.
- Previews stack: pick a body, then a paint, then a driver colour, and the preview shows all three until you leave the tab.

**Hero art is layered instead of one loop per look.**
- Four UI layers: driver outline (a runtime shader), the body's back layer, one shared driver loop, and the body's front layer (the parts of the kart in front of the rider).
- The hop and the dizzy roll are done in the UI, so five bodies need 24 driver frames plus 10 stills instead of 5 × 48 frames.
- `KartHeroView` draws it everywhere: menu, game over, shop preview and shop cards.

**Size, for M4.**
- Kart art is now about 58 MB of the build's 103 MB of uncompressed textures:

  | Part | Size |
  |---|---|
  | Drive loops (5 × 12 frames) | 12.4 MB |
  | Hero layers | 16.9 MB |
  | Masks | 29.1 MB |

- The levers for the WebGL budget, in order:
  1. Drive frames at half resolution: they show at about 200 px on screen but are 432×496.
  2. 8 drive frames per body instead of 12.
  3. A smaller hero canvas.

## 2026-12-28: M3 part 1, modes

Design: `Docs/superpowers/specs/2026-12-28-m3-modes-daily-design.md`. Plan: `Docs/superpowers/plans/2026-12-28-m3-part1-modes.md`.

**Mode assets plus a rules class per mode.**
- Each mode is a `ModeDef` asset (`Data/Modes`, built by `ModeBuilder`) listed in a `ModeSet`, Classic first.
- Each run gets a fresh `IRunRules` (`ClassicRules`, `ZenRules`, `TimeAttackRules`, `DailyRules`). `GameManager` asks it about:
  - a wrong gate: end the run, or bump
  - scoring
  - the clock
  - revive, head start and perks
  - the twists
- We rejected two alternatives: flags with branches in the game loop, and a mode switch in `GameManager`. Both would tangle the run logic as modes grow (Brain Blitz, Party).
- The bookkeeping a run does at its start and end lives in `ModeRecords`, so it is unit-tested:
  - bests per mode
  - the one ranked Daily try a day
  - the tier chest

**The four modes.**
- **Zen:** no points and no game over. A wrong gate is a 0.6 s bump. FINISH in the pause card banks the run.
- **Time Attack:** 60 s. A wrong gate bumps and costs 3 s; a Perfect adds 1 s.
- **Daily Challenge:** today's road and a twist of the day: Icon Party, Shuffle Storm, Liar's Day or Avoid Rush.

**The Daily is on equal terms.** It has no revive, no head start, no body perks, no boost upgrades and no gentler new-player lie ramp. It is the one mode built to be compared between players.

**The ranked Daily try is spent when it starts.** Quitting and restarting cannot fish for a better ranked run on a road you now know. The cost: a crash or an app kill mid-run loses that day's ranked try.

**Coin rates apply to the run's total.** A per-award rate (Zen's ×0.5, like the Buggy's ×1.1 before it) rounds 1-coin awards to nothing.

**One seed deals one road.**
- Twist rolls and road items now read the row's place in the deal (`DealCounter`) instead of the gates judged so far. Rows are dealt several gates ahead, so the old read depended on frame timing.
- In steady play the deal score equals `Gates`, so Classic's twists arrive where they did.
- Captures log a `[deal]` hash. Two Daily runs on the same date, at 390×844 and 1280×720, logged the same hash.

**Most gates (`BestScore`) is a Classic record only.** A Zen run never ends, so it would inflate the distance record.

## 2026-12-28: M3 part 2, daily

**The Daily rules are pure functions of the profile and a UTC day number.**
- They live in `LoginCalendar`, `MissionBook`, `MissionProgress` and `DailyBadge`.
- Tests pass plain day numbers, so the spec's `IClock` became the existing `GameClock.UtcNow` seam.

**The clock guard.**
- The calendar stores the last claimed day number. Only a later day can be claimed, so moving the clock back only makes it wait.
- Missions keep their slots when the clock goes back, so claimed missions can't reopen.

**The Day-7 chest picks from the unowned calendar exclusives and saves the pick with the claim**, followed by an immediate flush, so reloading can't reroll it. Owning all 8 pays +500 coins instead.

**Missions count from `GameEvents` alone.**
- A new `GatePassed` event carries each cleared row's colour, whether it lied or was an AVOID row, and the grade.
- Shielded rows don't count.
- High marks (combo, zone, Time Attack score, Zen run length) take the best value.
- A run starts when play begins from the menu or game over, so revives and Zen bumps don't reset the in-one-run missions.

**The reroll is spent only when it is applied.** On Arsmi that's after a rewarded ad this screen asked for finishes as watched. A failed or skipped ad costs nothing.

**The DAILY badge is lit by `DailyBadge`.** It shows for a claimable calendar day, a finished unclaimed mission, the mission chest, or an unplayed challenge (once Daily is unlocked). `GameEvents.DailyChanged` refreshes it.

**Seven new chest exclusives, all recolours.** Paints Cotton Cloud and Midnight Mint, drivers Gold Foil, Bubblegum Pop and Starlight, trails Golden Sprinkles and Heart Comet. The names and colours were my call; the spec left them open.

## 2027-01-01: Pocket Console Party

Design: `Docs/superpowers/specs/2027-01-01-pocket-party-design.md`.

**Each phone is its own profile.** Coins, owned karts and XP belong to the phone's own save (SDK 4.8.0 per-seat save, same `candykart.profile` key). Nothing is written before that save arrives, and an unreadable save with an unreadable backup is never overwritten.

**Reward rule (proposal, pending owner confirmation).** Coins = gates × 2 + place bonus; XP = max(5, gates × 3) + the same bonus. The bonus is 30 / 15 / 5 for 1st / 2nd / 3rd.

**A dropped phone gets no reward for the race it was still in.** The SDK renumbers or deletes its seat save before the leave event reaches the game. Players who are already out, or who press LEAVE, are rewarded while the save is still there.

**LEAVE on the pad makes the seat away, it does not free it.** Pocket Console has no way for a controller to give up its seat: the pad's LEAVE and the platform's Back both close the controls and send `back_to_browse`, and the seat stays until the platform's own Leave. So the game marks the seat away (shown as AWAY, not waited for, out of races from the start, unrewarded for a race it never drove) and brings it back on `controller_ready`. An away seat keeps its number in a race because the race and the lobby share seat numbers.

**The host is the first seat that is here, not always seat 1.** START, pause, resume, PLAY AGAIN and MENU (solo and party) belong to the first joined seat that is not away. With a fixed seat 1, a P1 phone that closed its controls left everyone else with no START and a run-over screen with no buttons. The pad reads `hostSlot` for "WAITING FOR …".

**Names come from the join data:** `displayName`, then `username`, else P1–P4. The platform still has to send these fields.

**Candy Classic, Sky Scooter and Berry Buggy are free in Party.** Mochi Pod and Licorice Luxe need the player's own ownership.

**The Party shop sells karts only.** Trails and boosts stay in the main game's shop.
