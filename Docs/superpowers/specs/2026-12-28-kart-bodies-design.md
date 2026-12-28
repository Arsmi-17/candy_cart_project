# Kart bodies and perks: design

Date: 2026-12-28. Branch: `m2-progression-shop`. Status: awaiting approval.

## Intent

Every shop kart is currently the same 3D model in a different colour, so choosing a kart means nothing beyond its paint. The goal is distinct kart **bodies** (silhouettes you can tell apart at a glance on the road) where each body gives a **perk**, so picking a kart is a choice of play style.

## Goals, non-goals, anti-goals

- **Goals**
  - 5 visibly different bodies.
  - Each non-starter body has one perk, shown in the shop.
  - The existing 8 kart items keep their ids, prices and colours, so saves and the economy still work.
- **Non-goals**
  - Different handling, speed or steering per kart (option C, rejected).
  - New drivers or a new driver model.
  - New shop items or prices.
- **Anti-goals.** It fails, even if it technically works, if any of these happen:
  - **A perk changes points.** Not the Sweet Timing window, not a multiplier, not the gate value. The leaderboards must stay comparable (user decision: option A).
  - **The WebGL build blows its under-8 MB budget** because of kart art.
  - **The new bodies look off-style** next to the current kart: different outline weight, lighting or palette.

## Constraints

- **Art pipeline:** `Tools/kart3d/build_kart.py`, run with headless Blender 5.0, then `finish_sprite.py`.
  - It renders three passes (raw, detail, mask); the recolour system depends on the mask pass.
  - Tintable parts use `tint="kart"`. The helmet uses `tint="helmet"`.
- **Sprite sets today, for the one body:**
  - 12 drive frames at 432×496.
  - 2 hero loops (happy, dizzy) of 24 frames at 576×528.
  - About 11 MB of PNGs plus 2.5 MB of masks on disk.
  - A full set per body ×5 does not fit the WebGL budget.
- **Perk rule:** a perk may only change coins, power-up durations or survival (shields). This is the same rule the Boost upgrades already follow.

## The bodies

| Body id | Items (unchanged ids) | Silhouette | Perk |
|---|---|---|---|
| `tub` | kart_classic | Today's kart: low bath-toy tub, chunky rear wheels | None: the all-rounder |
| `scooter` | kart_sky, kart_minty | Slim and tall. One front wheel in a fairing, handlebars, a windscreen, small twin rear wheels | **Gumdrop Grabber:** Coin Magnet lasts 30% longer |
| `buggy` | kart_berry | Open frame, huge balloon tyres, roll-bar hoop, raised stance | **Treasure Hunter:** +10% coins from gates and gumdrops (rounded up) |
| `pod` | kart_mochi, kart_plum | Round egg-shaped car, glass bubble dome over the rider, tiny wheels | **Bubble Guard:** each run starts with a Sprinkle Shield. A bought Head Start shield is not spent that run. |
| `luxe` | kart_licorice, kart_sugarstar | Long, low racer with tail fins, rear spoiler and side pods | **Sweet Tooth:** every timed power-up lasts 20% longer, stacking with Boost upgrades |

- **Seat:** every body places the rider's seat at the same point. The driver rig, animation and helmet are shared.
- **Recolouring:** each body marks its main panels `tint="kart"`, so all colour variants keep working through the existing recolour shader.

## Approaches considered (art budget)

1. **A full sprite set per body.** 12 drive frames plus two 24-frame hero loops each. The best quality, but roughly 5× the current kart art, which is well over the WebGL budget. Rejected.
2. **Layered heroes plus a full drive loop per body.** Chosen.
   - The menu and game-over heroes become three layers: the body's back, the shared animated driver, and the body's front.
   - The driver loops are rendered once. Each body adds two static stills per mood: back and front.
   - Each body still gets its own 12-frame drive loop, because that is what is on screen during play.
   - Cost: about +2.5 MB of drive frames per body, plus small stills.
3. **Per-body heroes with fewer frames** (12 instead of 24). Simpler, but the animation is choppier than the classic's and still costs about 7 MB per body. Rejected.

**Why 2:** it keeps the animation quality the same for every kart and costs the least.

## How it is built

- **`build_kart.py`:**
  - A `--body <id>` argument. `build()` becomes shared rider parts plus one builder function per body.
  - Hero renders get layer passes. The driver loop is rendered once, using holdouts for the body's back and front. Each body renders its front and back layers as stills per mood: happy and dizzy.
  - The drive loop is rendered per body. It keeps the driver baked in (12 frames, already affordable).
  - Outputs: `kart_<body>_{pass}_NN`, `hero_driver_<mood>_{pass}_NN`, `hero_<body>_{back|front}_<mood>_{pass}`.
- **Review checkpoint:** before the full render, the 5 bodies are built side by side in the user's live Blender (through the Blender MCP), and a preview image is sent for approval.
- **Data:**
  - `ShopCatalog.ItemDef` gains `body` (string id).
  - A new `KartBodySet` asset (in `Data/Config`) holds per body: drive frames, hero layer sprites, perk kind, perk value, perk name and line.
- **Perks:**
  - A `KartPerk` enum: None, MagnetLonger, CoinBonus, StartShield, PowerUpLonger.
  - `GameManager` reads the equipped body's perk at `StartRun`. It applies it in `CollectPowerUp` (durations), in the coin awards in `AwardGate` and `CollectGumdrop`, and in `UseHeadStartShield`.
  - Pure maths goes in `ShopRules` / a `PerkRules` helper, with EditMode tests.
  - Points maths is untouched. A test asserts that every perk leaves the points for a fixed run unchanged.
- **Display:**
  - `KartLook` swaps the drive animator's frames by body.
  - `KartLookImage` heroes become a three-layer `KartHeroView` (back, driver, front), all tinted.
  - Shop cards show the body's art. The kart card's sub line shows the perk name. The preview text shows the perk line.
- **Docs:** `ECONOMY.md` gets the perk values. `DECISIONS.md` gets the cosmetics-with-perks rule change: perks never touch points.

## Left to the builder

- Exact proportions and details of each body, within the silhouettes above and the existing toon/outline style.
- Hero layer split details, such as where the front layer cuts across the rider's legs.
- Exact perk copy text.

## Addendum (2026-12-28, approved): shared paints and driver colours in the Karts tab

The user approved the five shapes from the lineup (`Logs/kart_bodies_lineup.png`) and asked for each kart's colours to be chosen in the shop. User decisions:
- **Shared colours.** A paint bought once works on every body, and so does a driver colour.
- **Picking a kart** shows two swatch rows under the preview, KART and DRIVER. Tapping a swatch repaints the preview immediately.
- **The Drivers tab goes away.** Tabs become KARTS · TRAILS · BOOSTS.

**Catalog.** Categories become Kart (the 5 bodies), Paint, Driver and Trail.

| Body item | Price / level | Perk |
|---|---|---|
| `body_tub` | starter | none |
| `body_scooter` | 500 / L1 | Magnet ×1.30 |
| `body_buggy` | 800 / L2 | coins ×1.10 (ceil) |
| `body_pod` | 1000 / L5 | start shield |
| `body_luxe` | 2500 / L12 | timed power-ups ×1.20 |

- **Paints keep the old kart ids,** since they already carry the colours, so saves need little migration. Each gets a new name and price:

| Paint id | Name | Price / level |
|---|---|---|
| `kart_classic` | Candy Pink | starter |
| `kart_sky` | Sky Blue | 300 / L1 |
| `kart_minty` | Mint | 300 / L1 |
| `kart_berry` | Sunny | 400 / L2 |
| `kart_mochi` | Mochi Lilac | 500 / L5 |
| `kart_plum` | Plum | 700 / L8 |
| `kart_licorice` | Licorice | 1200 / L12 |
| `kart_sugarstar` | Sugar Star | Day-7 chest |

- **Drivers and trails** are unchanged.

**Profile v4 migration.**
- `EquippedPaintId` is new. The old `EquippedKartId` (a paint id) moves into it, and `EquippedKartId` becomes that paint's body.
- Every owned old kart id also grants its body:
  - sky, minty → scooter
  - berry → buggy
  - mochi, plum → pod
  - licorice, sugarstar → luxe
- Starters: `body_tub`, `kart_classic`, `driver_mascot`, `trail_none`.

**Data.**
- Perk kind and value live on the body's `ItemDef`.
- `KartBodySet` holds only the art for each body.

**Hero layering, made concrete.**
- A static white sticker border can't follow the waving arm. So each hero has four layers, bottom to top:
  1. The driver's border, drawn at runtime by a UI outline shader from the driver sprite.
  2. The body's back still, with its own baked border.
  3. The shared driver loop, with no border.
  4. The body's front still.
- **Front layer.** The front still is the body's render multiplied by "how much of the rider the body hides". That is the rider's coverage minus the rider's coverage with the body as a holdout, taken as the maximum over sampled frames.
- **Motion.** The renders use a fixed camera. The happy hop and the dizzy roll were camera moves, so they become a 2D transform on the hero root. Wheels in the hero are static.
- **Shared scale.** All bodies share one drive camera frame and one hero camera frame, so the rider is the same size in every kart. Each drive sprite's pivot comes from its own tyre line.

**Change after build (2026-12-28):** the Buggy's ×1.10 is applied to the run's coin total (rounded down), not rounded up per award. Per-award rounding turned every 1-coin gumdrop into 2, which is +40–85% a run, not +10%.
