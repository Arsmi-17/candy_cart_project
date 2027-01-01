# Candy Karts

Pocket Console phone controls for the existing single-kart game are in [PocketConsole/README.md](PocketConsole/README.md). Start from Boot for platform play. The project pins Arsmi's Unity SDK 4.7.0 for Pocket Console input and pause handling.

A pseudo-3D endless runner built on the Stroop effect: a sign names a colour **word**, printed in
a possibly different **ink** colour, and you steer to the gate that matches the word. Read too
fast and the ink wins.

Unity **6000.0.73f1**, URP 17 with the **2D Renderer**, Input System 1.19.

---

## Opening it

1. Open the project in Unity 6000.0.73f1. The first import takes a minute — every sprite,
   ScriptableObject, prefab and scene already carries a `.meta` file, so GUIDs are stable and
   nothing re-links.
2. Open **`Assets/_Game/Scenes/Boot.unity`** and press Play. Boot applies platform settings,
   loads the save file, and hands over to `Game`.
   To iterate faster, open **`Game.unity`** directly and press Play — it is self-sufficient.
3. Menu shortcuts live under **Candy Kart** in the menu bar (`Ctrl+Shift+B` boot scene,
   `Ctrl+Shift+G` game scene, plus save-file reveal/delete).

Both scenes are registered in Build Settings, Boot first.

**Candy Kart → Audit Scenes** opens both scenes and walks every serialised object reference on
every CandyKart component, separating *broken* (points at something that no longer exists) from
*empty* (deliberately unassigned). Worth running after any large hand-edit of the hierarchy: Unity
resolves a reference whose type does not match the field to `null` on import and says nothing
about it, so a mis-wired button is otherwise only discovered by pressing it. Current state:
**0 broken** in both scenes, and the only non-default empties are the two `animatedRoot` fields
that are meant to fall back to the screen's own rect.

## One thing to finish by hand

**The audio.** `Assets/_Game/Data/Config/AudioLibrary.asset` has a slot for every cue the game
raises — gate cleared, crash, coin, streak milestone, zone change, UI press, menu loop, run loop —
with volume and pitch-range already tuned. The `AudioClip` fields are empty on purpose. Drop clips
in and they play; leave them empty and the game runs silently without errors.

The font is already in place: *Lilita One* (SIL Open Font Licence) sits in
`Assets/_Game/Art/Fonts/` with its SDF asset built, and all 43 text objects point at it.
**Candy Kart → Apply Brand Font** rebuilds the SDF and re-targets every `TMP_Text` in both
scenes and all prefabs, so it is safe to re-run after adding UI.

---

## Camera framing

The two mockups are drawn in different perspectives — the portrait artboard puts the horizon
at 36% of the frame, the landscape one at 46% — so no single camera reproduces both exactly.
The scene resolves this by anchoring on the kart rather than on the horizon:

`CameraFramer` solves the vertical field of view each time the window changes, so the kart
always lands at `GameConfig.kartScreenAnchor` (0.85) of the half-frame below centre. Portrait
and landscape then differ only in how much world shows to the sides, which is what you want
from a responsive camera. `requiredHalfWidth` survives as a floor: it widens the FOV further
if a very narrow window would otherwise crop the outside lanes.

The field of view alone is not enough, though — see the next section.

Everything else in the gameplay view is measured off the portrait artboard:

| Mockup measurement | Value in the project |
| --- | --- |
| Road 244px either side of centre at the kart's row | `roadHalfWidth: 3` |
| Four lanes filling the road exactly | `laneSpacing: 1.5` |
| Kerb 10px on a 352px road (2.8%) | `kerbWidth = 0.18f` in `TrackSegment` |
| Lane dash `stroke-width: 5` | dash size `0.09` |
| Horizon arcs ~57px tall, ~190px wide | hill scales 17 / 19 / 15.4 |
| Kart contact at y=763 of 844 | camera at `(0, 5.6, -8.8)`, pitch 9° |
| Gate at 86% of the lane, stroked `w*.1` → 95% visual | gate child scale `0.722` |

All of those are the **portrait** numbers. `WorldWidth` scales them for wider windows.

Two retire lines matter and are easy to get wrong:

- **Gate rows** collapse over `dismissSeconds` (0.22s) once the kart is through, then pool.
  The camera sits 8.8 units behind the kart, so a passed row that simply kept travelling
  would grow until it filled the screen.
- **Road tiles** must outlive the bottom of the frame. A tile's pivot is its *near* edge and
  it spans `segmentLength` forward, so `recycleBehind` has to be at least one tile length past
  where the ground leaves frame (z ≈ -1.5). At 4 the nearest tile retired early and the road
  visibly ended just in front of the kart; it is 12.

---

## The road gets wider as the window does

A perspective camera sees a horizontal span proportional to the aspect ratio. At the same
field of view a 1280 x 720 window shows about 3.8 times as much world across as a 390 x 844
phone, so the four-lane road that fills the phone covered barely a third of the desktop frame
and the gates shrank with it.

The artboards agree that this is wrong, and they disagree about how wrong:

| | Road width at the kart's row |
| --- | --- |
| Portrait artboard, 390 wide | 489px — 125% of the frame, running off both edges |
| Landscape artboard, 1280 wide | 585px — 46% of the frame |
| What the build did before | 33% of the frame |

So landscape is meant to show a *narrower* road than portrait, just nothing like three times
narrower. 46 / 33 is where `GameConfig.landscapeWidthScale: 1.36` comes from.

`WorldWidth.Solve` turns that into a single multiplier, lerped on aspect between
`portraitAspect` (0.462) and `referenceAspect` (16:9) and clamped at both ends.
`WorldWidthScaler` applies it as a transform scale on the four world roots — **Track**,
**Gates**, **Scenery**, **Kart** — so nothing has to be re-laid-out when a desktop window is
dragged to a new shape.

Only X and Y are touched. Z carries tile length, row spacing and speed, and none of those
should change because the window got wider: the game is framed differently on a desktop, not
paced differently. Scaling X and Y leaves every proportion intact, so the gates grow with the
lanes and the gap between them stays put — measured at 0.943 of a lane in portrait and 0.940
in landscape.

The kart is the one exception. It sits beside the scaled roots rather than inside one, because
`KartController` writes its lane position every frame and a transform's own scale does not move
its own position. It multiplies by `WorldWidth.Scale` itself, and divides the slide back out
again before computing the body lean, so the kart leans the same amount on both.

`CameraFramer` is where the width is solved, because the window shape is the only input either
it or `WorldWidth` has and the two must never disagree about it.

---

## The sign sits on the gates

The playable prototype draws the word on a dark board resting on top of the arches, not in
the HUD, and the ratios come straight from its `drawRow`:

```js
lw = Rb/2*s;  gw = lw*.86;  gh = gw*1.75
sign(cx, y - gh - ph*.5, lw*2.7, gw*.6, ...)
```

So the sign is 2.7 lane widths across, 0.6 of a gate width tall, and its bottom edge lands
exactly on the gate tops. `GateRow`'s sign is positioned and sized to that, and
`HudScreen.promptPanel` is deliberately left empty — the code null-guards it — so the word
appears in one place rather than two.

One trap: the prototype's `gate()` *strokes* its path with `lineWidth = w*.1` centred on the
outline, so the gate's visual width is `gw * 1.1`, about 95% of the lane, not 86%. Sizing the
sprite to the bare 86% makes the gates look small and far apart. The sprite's visible arch is
also narrower than its 224px texture, so the scale is solved from a measured frame rather than
from the texture size: at scale 0.634 the arch rendered 1.975 units per unit of scale, which
puts 95% of a 1.5-unit lane at scale 0.722.

`inkOnSign` on the six colour assets holds the vivid palette value, because the board behind
it is dark. The darker variants it used to hold were right for the old lemon board.

---

## Two beats that used to be missing

**The crash is a stun, not a cut.** Hitting the wrong gate puts the run into
`GameState.Crashing` and the game over card waits for it. That beat is now long enough to read
(`crashDuration: 1.6`) and it plays in two parts, because one continuous tumble looks like a
glitch rather than a hit:

- the **impact**, the first `crashImpactFraction` (35%) of it — a hop and a full spin, with the
  road's speed bleeding to zero across it;
- the **daze** — the kart comes down slumped on its side, rocks to a stop, and `StunStars`
  circles a ring of star sprites over it.

Those stars are authored children of the kart, like every other effect here, not particles and
not spawned at runtime. They ride an ellipse rather than a circle, and a star at the back of the
orbit is dimmed and shrunk; that is what sells flat sprites as going round the kart's head.

**Resume counts you back in.** `ResumeRun` no longer drops the player straight into a gate they
cannot react to. It lets the clock go but holds the road still in a new `GameState.Resuming`
while 3 — 2 — 1 — GO! plays, then starts the run. The timing lives in `GameManager`, which
raises `GameEvents.ResumeCountdown` once per change; `CountdownView` only draws it.

The badge is anchored at 36% of the frame height rather than dead centre, so it sits between the
kart and the gate sign in both orientations and the word stays readable while the count runs.

`GameStateExtensions.IsDuringRun()` is what the HUD and the run music key off, so adding a state
to a live run cannot silently drop either.

---

## Why the UI sprites have a transparent margin

Every sticker in the HUD is rotated a few degrees, and at first the rotated edges came out
as a visible staircase. The cause is not missing antialiasing in the pipeline: the rounded-rect
sprites were opaque right out to the texture boundary, so a sprite's straight side was the
hard edge of its quad rather than a gradient in the texture.

MSAA cannot fix that here, and the measurement confirms it — enabling 4x changed the rendered
edge by exactly zero pixels. Screen Space - Overlay UI draws past the pipeline, and in any case
every sprite in this game is an alpha-blended quad whose visible outline is texture alpha, which
MSAA does not touch. It stays off, because it would be cost with no effect.

The fix is in the art: `ui_round_*`, `ui_circle` and `ui_circle_ring` are generated with the
shape inset 2px inside the texture and the edge supersampled 8x, so a rotated edge resolves
through bilinear filtering. Hard steps on the pause button fell 28% and blended edge pixels
rose 46%. Corner radii are `border - 2` so the curve still sits inside the 9-slice border.

Regenerate them with the snippet in `Tools/` if the sticker shapes ever change; keep the
inset, or the staircase comes back.

---

## Checking it without opening the editor

Two batchmode entry points make the project verifiable from a terminal:

- `CandyKart.EditorTools.RebuildAll.RunBatch` runs every scene builder in order (UI kit + screens,
  scenery, power-ups + road items). In the editor: **Candy Kart → Rebuild All**.
- `CandyKart.EditorTools.SceneAudit.RunBatch` opens both scenes and walks every serialized object
  reference on CandyKart components, separating *broken* (a reference that no longer resolves)
  from *empty*. Broken must always be zero; the ~163 empties are Unity UI's own navigation and
  sprite-state defaults plus two deliberate ones.
- `CandyKart.EditorTools.DevBuild.BuildWindows -candyOutput <exe>` builds a player from the
  enabled scenes in Build Settings.

The player itself has a screenshot harness: launch it with `-candyshots <folder>` and
`Dev/CaptureDirector` drives menu → run → pause → countdown → stun → game over → shop,
writing a PNG of each. It is dormant without that flag, so it costs a retail build nothing.

Left to itself the harness does not steer, so a run ends at the first row whose sign does not
happen to match the lane the kart started in. Whether that has happened yet is down to the
dice, so each shot re-arms the run before it poses for one; without that the pause, the
countdown and the stun quietly become three more pictures of game over. For the run that ends
in the game-over card it also flies the kart properly for nine seconds - reading each sign and
steering to the matching gate - because a card showing nothing but zeroes proves nothing about
the card.

Pass `-candySimulatePlatform` as well and the game pretends the Arsmi Games platform answered,
which is the only way to see platform-only UI such as the rewarded-ad offer outside a real
upload. `Screenshots/` holds the current set for both orientations, and `Screenshots/platform/`
the few shots that need that flag.

---

## Talking to the Arsmi Games platform

The game is published through Arsmi Games, whose Unity SDK (`com.arsmi.gamehub`, a git package
in `Packages/manifest.json`) carries the bridge to the page the game runs in. Three parts of it
are wired up so far; saves, leaderboards and game-break ads are not.

Everything goes through one component, `Systems/ArsmiPlatform`, which sits in the **boot** scene
beside the SDK's own `GameHubBridge` on a `GameHub` object. That placement is not cosmetic. The
bridge reports what the game wired up one frame into the session, and reads that report off its
own events: a handler attached by a screen in the game scene can be counted as missing, and the
publish gate then refuses a game that does in fact handle the thing. Subscribing from an object
that is alive before the game scene exists is what makes the report honest. It comes out as

```
wiring {"mute":true,"fullscreen":true,"ads":true, …}
```

Nothing else in the game references `GameHubBridge`. The rest reads statics on `ArsmiPlatform`,
and every one of them has a sensible answer when no platform is there, so no caller has to know.

**The volume button.** The platform can mute a game from its own chrome, and will not publish
one that ignores it. That mute is kept as a *separate layer* from the player's own Sound toggle:
`AudioManager.ApplyMute` silences the game when either says so, and neither overwrites the
other. Folding them into one switch is the obvious move and it is wrong — the platform's
override would be written into the save, and the player's button could then never bring the
music back. For the same reason `ArsmiPlatform` ignores the echo of its own `SetMuted` call,
which the SDK delivers with `fromPlatform: false`. An ad on screen silences the game through
the same layer, which the SDK asks for and the platform does not do for you.

**Being resized.** `OnFullscreenChanged` asks `ResponsiveSwitcher` to re-compose immediately.
The switcher already watches the screen every frame, so this changes only *which* frame the new
layout appears on — but the subscription is what the publish gate reads.

**A rewarded ad on the game-over card.** `DOUBLE COINS` pays a second helping of the run's own
coins, granted by the game when `OnAdFinished` reports the ad was watched to the end. It never
pays Flux, which a game is not allowed to mint. The offer appears only when there is genuinely
an ad behind it *and* coins worth doubling, so off the platform, or after a run that ended at
the first gate, the row is simply not there — see `Screenshots/platform/`.

Two things that shape the code more than they look:

- `GameOverScreen` subscribes to `RunEnded` and `GateMissed` for the object's whole life rather
  than in `OnEnable`, because a closed `UIScreen` is a *deactivated* one. Both events land while
  the card is still down, so an `OnEnable` subscription is not there to hear them — and
  `FinishRun` switches the state, which opens the card, **before** it raises `RunEnded`. The
  card used to paint the previous run's score, best, coins and mistake. It now repaints when
  the figures arrive, in the same frame, so nothing is seen to change.
- A rewarded ad finishing is a global event, so the card pays out only for a request it made
  itself. Any other ad the game grows later cannot quietly hand over coins.

To see any of this without uploading a build: tick **Simulate Platform** on the `GameHub` object
in the boot scene (the editor honours it) or launch a player with `-candySimulatePlatform`. A
browser can do neither, so a published build cannot fake a platform however the scene was saved,
and a simulated ad can never stand in for one the platform would have paid for. A real platform
answering ends the pretence immediately.

One more thing the SDK needs that is easy to miss: `CandyKart.Runtime.asmdef` has to list
`Arsmi.GameHub.Runtime`. The package marks itself auto-referenced, but that only wires up
Unity's predefined assembly — code in an assembly definition sees nothing until it asks.

---

## Colour space

The project runs in **Gamma**, not Linear (`ProjectSettings.m_ActiveColorSpace: 0`). Every
colour in the game is a flat, unlit sprite tint authored as an sRGB hex value from the design
kit; in Linear those same floats are read as linear values and everything renders washed out
(the Candyland ground `#5FE0A8` displayed as `#A4F1D4`). Gamma makes the authored hex match
the mockup one-for-one. Nothing in the game lights or blends in a way that would benefit from
Linear, and it is a one-line revert if that ever changes.

---

## No runtime generation

The brief was to build this the way a game is actually built, so nothing is constructed from code
at startup:

- Every sprite is a real PNG in `Assets/_Game/Art/Sprites/`, with import settings in its `.meta`.
- Every tunable number lives in a ScriptableObject under `Assets/_Game/Data/`, not in a field on
  some component.
- The road tile, the gate row and the lollipop are real `.prefab` files with their hierarchies
  authored.
- The camera, the backdrop, the kart, all nine UI screens and every button are authored
  GameObjects in `Game.unity`.

Object **pooling** is not generation. `PrefabPool` instantiates a fixed set of the authored
prefabs once and recycles them in a ring; the road, the gate rows and the roadside lollipops all
work this way. The alternative — destroying and instantiating per gate — is what causes GC spikes
on mobile.

---

## Architecture

```
Boot.unity ──► Game.unity
                 ├── Main Camera      CameraFramer (widens FOV on narrow screens)
                 ├── World
                 │     Backdrop  Ground  Track  Scenery  Gates  Effects  Kart  Zone Dresser
                 ├── Systems
                 │     Game Manager  Audio  Input
                 ├── UI Canvas       ResponsiveSwitcher + UIRoot
                 │     Safe Area ──► 8 screens + Zone Banner
                 └── Event System
```

**`GameManager`** owns the run: score, streak, coins, zone, state. It is the only thing that
decides whether a gate was cleared, and the only thing that writes `TrackScroller.Speed`.

**`GameEvents`** is a static hub. Gameplay raises; the HUD and the audio manager listen. Nothing
in `Assets/_Game/Scripts/Gameplay/` holds a reference to anything in `UI/`, which is why the HUD
can be redesigned without touching the game.

**The data layer** (`Assets/_Game/Data/`) is where the game is tuned:

| Asset | What it decides |
| --- | --- |
| `Config/GameConfig` | lanes, speed curve, spawn distances, when the signs start lying, coins per gate, camera framing |
| `Colors/CandyColorPalette` | the six candy colours, each with its word, its paint, its sign ink and its emblem |
| `Zones/ZoneSet` | the four zones and every colour in each — sky, hills, ground, road, kerb, lollipops |
| `Config/AudioLibrary` | every cue, its volume and its pitch range |
| `Config/UITheme` | the Sticker Pop tokens — colours, shadow offsets, press feel |

Raising difficulty, adding a seventh colour or a fifth zone is an inspector job. No recompile.

### The run

Speed is `min(maxSpeed, startSpeed + gates × speedPerGate)`. Coins are
`coinsPerGate + floor(gates / coinBonusEveryGates)`. From score **3** a sign has a 50% chance of
lying about its ink; from score **5** it always does. A new zone arrives every **10** gates.
These are the prototype's numbers, carried over exactly.

### Responsive, one hierarchy

There is no separate portrait scene. `ResponsiveSwitcher` sits on the Canvas and flips the
`CanvasScaler` between a 390×844 portrait reference (match width) and a 1280×720 landscape
reference (match height) when the aspect crosses 1.0. Every element that needs to move carries a
`ResponsiveRect` with two authored placements — anchors, offsets, scale, rotation and whether it
is shown at all. `SafeAreaFitter` keeps the whole thing clear of notches.

`CameraFramer` does the same job in 3D: it widens the vertical FOV on tall screens so all four
lanes stay readable at the distance where you have to make the decision.

---

## Accessibility

- **Colour is never the only signal.** Each gate carries a distinct emblem — cherry, mint leaf,
  lemon, blueberry, orange slice, grape — as well as its paint.
- **Sign ink is contrast-checked.** Every ink colour was darkened until it passes WCAG AA (4.5:1)
  against the lemon sign board. Measured: Pink 4.57, Mint 4.51, Yellow 4.50, Blue 4.50,
  Orange 4.58, Purple 4.50.
- **Game Over names both colours in words**, not just swatches, so the mistake is legible to a
  player who cannot tell the two apart.
- Steering works from keyboard (A/D or arrows), swipe, or the two on-screen buttons.

---

## Scope

Built and playable: Main Menu, the full gameplay loop, Pause, Game Over, zone transitions,
saving, audio routing, pooling.

Wired to the platform: the volume button, resize, and a rewarded ad on the game-over card.
Still to do there: mirroring the save through the platform (which needs the boot order changing
— the game currently reads its own save on frame one, which on a browser the player has never
used would flush a blank profile over a real account), the leaderboard behind the parked Ranks
button, and a game-break ad after a run.

Built but parked: **Shop**, **Modes**, **Daily**, **Ranks**. Each is a real `UIScreen` with a
real back button and a card explaining what belongs there, and each still has its menu button
wired to it — but the four buttons are switched off in the scene until there is something
behind them. Switching those four GameObjects back on under `Screen Main Menu` is the whole of
bringing them back; `MainMenuScreen` carries a note to that effect and nothing else needs
changing.

**One deviation from the mockup:** the menu's bottom row has four buttons, not three. The mockup
shows Shop / Modes / Daily and leaves Leaderboard unreachable. Rather than ship a screen with no
way into it, Ranks was added as a fourth.

---

## Layout

```
Assets/_Game/
  Scripts/      56 files, ~5,500 lines
    Core/       GameManager, GameEvents, GameState, GameBootstrap, SceneNames
    Data/       the ScriptableObject definitions
    Gameplay/   track, gates, kart, scenery, camera, effects
    Systems/    save, pooling, audio, the Arsmi Games platform bridge
    Input/      InputRouter (keyboard, touch, mouse — no .inputactions dependency)
    UI/         screens, responsive layer, StickerButton
    Editor/     menu items, TMP font builder, scene audit
  Scenes/       Boot.unity, Game.unity
  Prefabs/      TrackSegment, GateRow, Lollipop
  Art/Sprites/  50 PNGs — World, Gates, Kart, UI, Icons, FX
  Art/Fonts/    empty — drop Lilita One here
  Audio/        empty — drop clips here
  Data/         15 ScriptableObjects
```

Verified against Unity 6000.0.73f1 in batchmode: full import with no asset errors, both
assemblies compile with **0 errors and 0 warnings**, and both scenes pass the reference audit.

`Assets/Scenes/SampleScene.unity` is Unity's template scene. Nothing references it; delete it
whenever you like.
