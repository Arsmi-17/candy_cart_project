# SCREENS.md: screen inventory and layout anchors

Every screen exists in **portrait** (reference 390x844) and **landscape** (reference 1280x720).
Layout is chosen at runtime by `Screen.width > Screen.height`. Build one scene or prefab per screen with two layout variants (or two RectTransform anchor sets). Do not duplicate logic.

Reference renders live in `_reference_do_not_import/mockup/screens/<Name>.png` (portrait) and `Land<Name>.png` (landscape). **Look at them to understand intent. Never import them.** All sizes below are reference px and scale through the CanvasScaler (portrait: match width, landscape: match height).

Components named here (e.g. `ButtonPrimaryLarge`) are defined in `components.json`. Colors and fonts come from `design-tokens.json`.

Common rules:
- Safe area respected on mobile (notch, home indicator). Desktop landscape keeps 24px margins.
- Every screen has an enter animation (`popIn` for modals, slide/fade for pages; see `design-tokens.json motion`).
- Background of every non-gameplay screen: cream halftone ground (`tokens.ground`) generated procedurally (tiled sprite or shader). Gameplay background is the pseudo-3D world.
- Keyboard and gamepad: all buttons reachable by arrow keys or D-pad, highlight uses the `selected` ring. Esc or B = back or pause.

---

## 1. Main menu (`Main` / `LandMain`)
| Area | Portrait | Landscape |
|---|---|---|
| Top row | CoinChip left, streak Pill right, ButtonIconRound (sound) | same row, wider margins |
| Logo | "CANDY KARTS" sticker logotype, centered, tilt -3deg, y about 120 | left column, large |
| Hero | kart + front-happy character on road scene, centered | right 55%, kart on road scene |
| Primary action | `ButtonPrimaryLarge` PLAY, idle pulse, bottom third | left column under logo |
| Secondary | row of 3 `ButtonIconTile` (SHOP, MODES, DAILY) with NotificationBadge on DAILY if claimable | row under PLAY |
| Footer | BEST score Pill, KeyCap hints (desktop only) | KeyCap hints SPACE = play |

## 2. Gameplay HUD (`Gameplay` / `LandGameplay`)
World is the pseudo-3D scene from `game-balance.json` (`projection`).
- Top-left: `ScoreBubble`. Top-center: HUD `SignPlate` / PromptBanner (the color-word). Top-right: `ButtonIconRound` pause. Coins: `CoinChip`.
- Below the HUD row: `StreakPill` (hidden at streak 0), active `PowerUpHudIcon`s stacked vertically along the left edge.
- Portrait: optional `ButtonArrow` pair bottom corners (setting, default OFF; tap-half and swipe are the default input).
- Landscape: KeyCap hints (A D / arrows) at bottom, fade after first run. `TutorialTip` first run only.
- Landscape speed `ProgressBar(speed)` bottom-center (optional, visual only).

## 3. Game Over (`GameOver` / `LandGameOver`)
Dim + `ResultCard` (ribbon OOPS! or NEW BEST!). Score count-up, BEST and coins-earned chips, buttons HOME, RETRY (Large, pulsing), SHOP. Optional ButtonReward "x2 coins" (watch rewarded ad, only if platform adapter says available). Character front-dizzy pose with orbiting stars above the card.

## 4. Revive (`Revive` / `LandRevive`)
`ModalDialog` ribbon CONTINUE?, `CountdownRing` (5 s, number in centre), primary `ButtonSecondary` "REVIVE 50 coins" (disabled if coins < 50), `ButtonReward` "WATCH VIDEO" (if ads available), `ButtonLink` NO THANKS. One revive per run. Timer expiry = go to Game Over. Game world frozen behind the dim.

## 5. Zone transition (`ZoneBanner` / `LandZone`)
Gameplay continues underneath (do not pause). `ZoneBanner` slides in, holds, slides out (`motion.zoneBannerSec`). Fires every 10 gates; changes sky, ground, tree palette (`design-tokens.zones`). Subtitle shows new mechanic hint if any.

## 6. Daily Missions (`DailyMissions` / `LandMissions`)
`PanelTitled` "DAILY MISSIONS". Top: `StreakCalendar` (7 days). Below: 3 `MissionCard`s (progress, CLAIM, DONE). Footer: timer to reset, back `ButtonIconRound`. Landscape: calendar left, missions right.

## 7. Leaderboard (`Leaderboard` / `LandLeaderboard`)
`TabBar` (TODAY / WEEK / ALL TIME), `Podium` top 3, scrolling `LeaderRow`s, pinned self row. Local-only data in v1 (generated sample plus the player's own bests). Adapter hook `IPlatformService.SubmitScore` is a stub.

## 8. Shop (`Shop` / `LandShop`)
`TabBar` (KARTS / CHARACTERS / TRAILS). Grid of `ShopCard` (default, selected/equipped, locked by level). Top: `CoinChip`, back button. Portrait 2 columns, landscape 4 columns plus big preview of the selected item with the character on the left. Items from `game-balance.json -> sampleShop`.

## 9. Modes (`Modes` / `LandModes`)
`ModeCard`s (CLASSIC, ZEN, TIME ATTACK, DAILY CHALLENGE per `game-balance.json -> modes`; show 3 to 4 cards, locked ones by level), states selected/default/locked/new. Portrait: stacked horizontal cards. Landscape: vertical cards in a row.

## 10. Pause (modal, derived)
`ModalDialog` ribbon PAUSED (aqua). Buttons RESUME (`ButtonPrimary`), SHOP-less: HOME, SOUND toggle row (`Toggle`), volume `Slider`. Opens on Esc / P / tab blur. See `KitPanels` / `KitControls` renders for the exact look.

## 11. Settings (derived from KitControls)
Toggles: sound, music, haptics (mobile), on-screen arrows (portrait), reduced motion. Slider: volume. Reuse `Toggle` and `Slider`.

---

## Flow
```
Boot -> Main -> (Modes | Shop | Daily | Leaderboard) <-> Main
Main --PLAY--> Gameplay --crash--> Revive --yes--> Gameplay
                                   Revive --no/timeout--> GameOver --RETRY--> Gameplay
                                                                     --HOME--> Main
Gameplay --pause--> Pause --RESUME--> Gameplay
```

## Screen-level acceptance checklist (use per screen)
1. Opens at 390x844 and 1280x720 with no overlaps or clipped text.
2. Switches layout live on window resize (desktop WebGL).
3. All components used come from the shared prefab library, none re-drawn locally.
4. All colors, sizes and timings come from the spec data.
5. Screenshot saved to `Docs/verification/<Screen>-<orientation>.png` and visually compared to the reference render.
