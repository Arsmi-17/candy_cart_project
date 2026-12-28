# Kart Bodies and Perks Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Five distinct kart bodies (tub, scooter, buggy, pod, luxe). Each non-starter body has a perk that never touches points.

**Architecture:**
- **Blender:** `build_kart.py` gains per-body builders around one shared rider at a fixed seat point.
- **Renders:**
  - Each body renders its own 12-frame drive loop.
  - The menu and game-over heroes become layers: the body's back still, the shared driver loop, and the body's front still.
- **Unity:**
  - A `KartBodySet` asset maps body → sprites + perk.
  - `PerkRules` holds the pure perk maths.
  - `GameManager` applies perks to coins, durations and the start shield only.

**Tech Stack:** Blender 5.0 (headless + live MCP preview), Python/PIL/numpy, Unity 6000.0.73f1, C#, NUnit EditMode tests.

**Spec:** `Docs/superpowers/specs/2026-12-28-kart-bodies-design.md` (including the Addendum, which supersedes the body→item mapping and the hero split)

## Global Constraints

- **Perks may only change coins, power-up durations or shields. Never points, the Sweet Timing window or gate value.**
- Item ids, prices, unlock levels and colours are unchanged. `kart_classic`→tub; `kart_sky`, `kart_minty`→scooter; `kart_berry`→buggy; `kart_mochi`, `kart_plum`→pod; `kart_licorice`, `kart_sugarstar`→luxe.
- **Perk values:**
  - Scooter: Magnet ×1.30.
  - Buggy: coins ×1.10, rounded up.
  - Pod: free start shield; a bought Head Start shield is not spent that run.
  - Luxe: all timed power-ups ×1.20, applied after Boost upgrade bonus.
- Same toon/outline style: reuse `toon()`, `finish()` and `OUTLINE`. Tintable panels use `tint="kart"`; the helmet stays `tint="helmet"`.
- Every rendered frame passes `finish_sprite.py` check: mean error ≤ 1.5, p99 ≤ 24.
- WebGL budget: new art is per-body drive loops plus hero stills only. No per-body hero loops.

## Review Focus

1. **Unknown body id.** An item has an empty or unknown `body`. Expected: it falls back to `tub` with no perk, and nothing breaks (test in Task 4).
2. **Pod plus a bought Head Start shield.** Expected: exactly one shield is up and the bought count is unchanged (test in Task 5).
3. **Rounding of the buggy coin bonus on 1-coin awards.** Expected: 1 → 2 (`ceil(1.1)`). Check this is intended: it doubles tiny awards. Test it in Task 4 and log it in ECONOMY.md.
4. **Points invariance.** Expected: the same seeded run under every perk gives identical points (test in Task 5).
5. **Previewing a different-body kart in the shop**, then leaving without buying. Expected: the hero and road kart revert to the equipped body (Task 6 capture check).

---

### Task 1: Body geometry and the Blender review

**Files:**
- Modify: `Tools/kart3d/build_kart.py`. Split `build()` into `build_rider()` and `build_body(body)`, with `BODIES = ("tub","scooter","buggy","pod","luxe")` and a `--body` argument.
- Create: `Tools/kart3d/preview_bodies.py`. It builds all five side by side in one scene and renders one lineup PNG.

**Interfaces:**
- Produces:
  - `build_rider() -> list[Object]`. The rider sits at `SEAT = (0, -0.15, 1.10)` (torso centre) for every body.
  - `build_body(body: str) -> list[Object]`.

**Steps:**
- [ ] Step 1: Move the rider parts (torso, arms, lolly, helmet, face) into `build_rider()`. Move the rest into `build_tub()`. Confirm `--body tub --passes raw` renders frame 00 pixel-identical (mean error < 0.5) to the current `kart_classic_raw_00`.
- [ ] Step 2: Add `build_scooter`, `build_buggy`, `build_pod` and `build_luxe` to the spec silhouettes.
- [ ] Step 3: Build the lineup in the user's live Blender (MCP `execute_blender_code`) and look at it. Render the lineup PNG, send it to the user, and **wait for their approval** of the shapes.
- [ ] Step 4: Commit the "Kart bodies: geometry".

### Task 2: Drive loops per body

**Files:**
- Modify: `build_kart.py`. Outputs become `kart_<body>_{pass}_NN`; the tub keeps the `kart_classic_*` names.
- Modify: `finish_sprite.py` to accept a `--body` argument.

**Steps:**
- [ ] Step 1: Render raw, detail and mask drive passes for the 4 new bodies.
- [ ] Step 2: Run `finish_sprite.py` per body. Expected: all 48 frames pass check.
- [ ] Step 3: Commit.

### Task 3: Layered heroes

**Files:** `build_kart.py`, `finish_sprite.py`.

**Interfaces:**
- Produces:
  - `hero_driver_<mood>_NN` (24 frames, detail + mask): the rider only, with the tub's front parts as holdout.
  - `hero_<body>_back_<mood>` and `hero_<body>_front_<mood>` (stills, detail + mask).
  - Front = body parts closer to the camera than the seat plane; back = the rest.
- [ ] Step 1: Render. Check: a recomposite of back + driver + front for the tub matches the current `hero_happy_raw_00` (mean error ≤ 1.5).
- [ ] Step 2: Commit.

### Task 4: Data and perk rules

**Files:**
- Create:
  - `Scripts/Data/KartBodySet.cs`: `KartPerk { None, MagnetLonger, CoinBonus, StartShield, PowerUpLonger }`; `BodyDef { id, perk, perkValue, perkName, perkLine, driveFrames[], heroBack/heroFront per mood }`; `BodyDef Find(string id)`, which falls back to `tub`.
  - `Scripts/Systems/PerkRules.cs`.
- Modify: `ShopCatalog.ItemDef` gains `public string body;`.
- Test: `Tests/EditMode/PerkTests.cs`.

**Interfaces:**
- Produces:
  - `static int PerkRules.Coins(int baseCoins, BodyDef body)`
  - `static float PerkRules.Duration(PowerUpKind kind, float seconds, BodyDef body)`
  - `static bool PerkRules.StartsShielded(BodyDef body)`
- [ ] Step 1: Write the tests:
  - `Coins(10, buggy) == 11`
  - `Coins(1, buggy) == 2`
  - `Coins(10, tub) == 10`
  - `Duration(Magnet, 10, scooter) == 13`
  - `Duration(Taffy, 10, scooter) == 10`
  - `Duration(Taffy, 10, luxe) == 12`
  - `StartsShielded(pod)`
  - `Find("nope").id == "tub"`
- [ ] Step 2: Run them; expect failures. Implement until they pass, then run the whole suite.
- [ ] Step 3: Commit.

### Task 5: Perks in the run

**Files:** `Scripts/Core/GameManager.cs`, which sets `_body` at `StartRun` from the equipped kart's body. It uses `PerkRules.Coins` in `AwardGate` and `CollectGumdrop`, and `PerkRules.Duration` in `CollectPowerUp`, after the boost bonus. For the pod it raises the shield, and `UseHeadStartShield` does not spend a bought shield.

- [ ] Step 1: Tests, in `PerkTests`, using the existing GameManager test harness or a pure seam:
  - The pod start leaves `HeadStartShields` unchanged.
  - Points for a fixed scripted row sequence are equal across all 5 bodies.
- [ ] Step 2: Implement; all tests pass.
- [ ] Step 3: Commit.

### Task 6: Display and shop

**Files:**
- `KartLook` (swaps the drive animator frames by body).
- Create `UI/Kit/KartHeroView.cs` (three tinted layers; replaces `KartLookImage` on heroes).
- `ShopCardView` (the sub line shows `perkName`).
- `ShopScreen` (the preview text adds `perkLine`).
- `KartFxBuilder` / `UIKitBuilder` / `ShopBuilder`: import, link masks, create `Data/Config/KartBodySet.asset`, set `body` on items.

- [ ] Step 1: Run RebuildAll, SceneAudit (0 broken) and the tests.
- [ ] Step 2: Run the portrait and landscape captures. Check: the menu hero, a gameplay kart, the shop karts tab with five silhouettes, and the preview revert.
- [ ] Step 3: Commit.

### Task 7: Docs and size check

- [ ] Add the perk values and the buggy rounding note to `ECONOMY.md`. Add the rule change to `DECISIONS.md` (cosmetics may carry perks, never points).
- [ ] Measure the new sprite bytes on disk, and note them against the WebGL budget.
- [ ] Commit.

### Revision after the addendum

- **Task 1:** done (`2b6c62e`). The user approved the shapes.
- **Tasks 2–3:** add a shared camera frame per view. The hero is the 4-layer split from the addendum.
- **Task 4:**
  - Categories become Kart, Paint, Driver and Trail. `ItemDef` gains `perk` (KartPerk) and `perkValue`. Bodies are `body_*` items; paints keep the `kart_*` ids.
  - `PlayerProfile` v4 gains `EquippedPaintId`, with the migration from the addendum.
  - Tests: v3 → v4 migration (owned and equipped). Starters are owned. `PerkRules` reads the perk off the equipped body item.
- **Task 6:**
  - Shop tabs become KARTS · TRAILS · BOOSTS. The KARTS preview gets two swatch rows (paints, drivers). New prefab `Button_Swatch`.
  - The action button acts on the last tapped item: body, paint or driver.
  - `KartAppearance`'s `KartLookData` gains `Body`.
