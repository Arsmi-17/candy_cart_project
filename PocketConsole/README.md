# Candy Karts Pocket Console controller

This folder is the phone controller for solo runs and local Party rounds. It is separate from Unity's `Assets` folder so it is not included in the WebGL game download. Up to four phones can join.

The Unity side is on the Boot scene's GameHub object. `PocketConsoleController` (in `Assets/_Game/Scripts/Systems/`) subscribes to phone events before calling `PocketReady(4)`, runs the solo game from P1's phone and pushes every seat's screen. `PocketPartyFlow` runs the Party round, `PartyRace` the shared gate sequence with one kart and camera per phone, and `PartyScreen` (in `UI/Party/`) draws the big screen. Candy Karts pins the Unity SDK to version 4.8.0 in `Packages/manifest.json`. The design is `Docs/superpowers/specs/2027-01-01-pocket-party-design.md`.

## Party flow

1. **Lobby.** P1 is the host and taps **START**. With one player the phone shows a "Playing solo" popup: **START SOLO** starts the existing solo game (it plays on the computer's save) and **WAIT FOR FRIENDS** closes the popup. With two or more, START opens the garage.
2. **Garage.** Each player browses karts and taps **READY!**. The race starts when everyone is ready. If fewer than two players remain, the party returns to the lobby.
3. **Race.** A 3-2-1 countdown, then the split screen. Every kart sees the same gate row; a wrong gate puts that kart out. The last kart standing wins; if the last ones go out on the same row it is a draw.
4. **Out.** That player's phone shows their own result (place, gates, coins, XP) and **SHOP**.
5. **All over.** Every phone shows the ranks. The host has **PLAY AGAIN** (back to the garage, kart picks kept; to the lobby if only one player is left) and **HOME**. The others can open the shop.

A phone that joins mid-round waits for the next garage. When a phone leaves the room (Pocket Console's own **Leave**), the platform renumbers the seats above it, and name, pick, rewards and helmet colour follow the new number. If everyone leaves, the game returns to the menu.

**Away seats.** The pad's LEAVE, and Pocket Console's Back, only close the controls: the platform keeps the phone's seat (its menu shows "Open Candy Karts controls"), and the game hears `back_to_browse`. The game marks that seat **away**: the big screen and the other phones show it as AWAY, the host's START and the garage's READY do not wait for it, and in a race it is out from the start with no reward. When the phone opens the controls again, the controller sends `controller_ready` and the seat is back (during a race it watches as a seat that is out). Only Pocket Console's Leave frees the seat for someone else.

**Host.** The host (START, pause, PLAY AGAIN, MENU) is the first seat that is not away, so it moves to P2 while P1 is away and back when P1 returns. Every screen carries `host` and `hostSlot`.

## Screens and controls

Screen ids and control ids are listed in `pocket.controller.json`; `PocketScreens.cs` builds the per-seat JSON.

| Screen | Controls |
|---|---|
| `lobby` | `start` (host) |
| `party_garage` | `kart_prev`, `kart_next`, `ready`, `unready` |
| `party_race` | `left`, `right`, `pause` (host) |
| `party_paused` | `resume` (host) |
| `party_out` | `shop` |
| `party_shop` | `back`, `buy_body_scooter`, `buy_body_buggy`, `buy_body_pod`, `buy_body_luxe` |
| `party_over` | `again`, `home` (host), `shop` |
| `party_wait` | none (late joiner) |
| `left` | none (after LEAVE; the pad sends `gamehub:pocket:back`) |
| Solo: `playing`, `paused`, `wait`, `revive`, `over` | `left`, `right`, `pause`, `resume`, `home`, `revive`, `decline`, `again` (host) |

Every screen except `left` has a leave button with a confirm popup. It sends `leave`, except in the lobby, where the pad only tells the platform to go back. Either way the game gets `back_to_browse` and marks the seat away (see above).

The pad is drawn for 390 x 844 and fits itself to the phone: `fit()` in `controller.js` zooms it to the width, and a screen taller than the space (Pocket Console's page keeps its own bars above and below) is zoomed down just enough to fit, hero karts shrinking first. No button needs a scroll.

## Players, saves and rewards

- **Each phone is its own profile.** A seat reads and writes the `candykart.profile` key of its own per-seat save (SDK 4.8.0), in the same format as the single-player save. Party never writes the computer's save.
- **Nothing is written before the seat's save arrives.** Rewards are held and added on top of it when it does.
- **Unreadable save:** the game falls back to `candykart.profile.bak`. If neither can be read, it writes nothing.
- **When rewards are written:** when a player is out, presses LEAVE while racing, or the round ends. A phone that drops without LEAVE while still racing gets no reward for that race, because the SDK renumbers or deletes its seat save before the leave event reaches the game.
- **Guests** see their rewards, but their save is not kept.
- **"Saved" on the phone** means the reward is on the player's profile. While a reward is still held (the save has not arrived or cannot be read), the phone shows "SAVING…" instead.
- **Reward rule** (a proposal, not yet confirmed; `PartyRewards` in `PartyRules.cs`): coins = gates × 2, XP = max(5, gates × 3), each plus a place bonus of 30 / 15 / 5 for 1st / 2nd / 3rd.
- **Karts:** Candy Classic, Sky Scooter and Berry Buggy are free in Party. Mochi Pod and Licorice Luxe need to be owned on the player's own profile. The Party shop sells karts only, paid with the player's own coins, and the catalog's unlock levels apply: below a kart's level the phone shows a grey "LV n" lock instead of a price, and the game refuses the buy too.
- **Names** come from the join or reconnect JSON: `displayName`, then `username`, cut to 12 characters. Without either, the player shows as P1–P4. **The platform still has to add these fields** to `player_joined` / `player_reconnected`.
- **Seat (helmet) colours** are P1 `#FF4D4D`, P2 `#FFA233`, P3 `#FFD633`, P4 `#5AD469`. Keep them equal in `PartyRules.cs` (`SeatColors`), `controller/controller.js` (`SEAT_COLORS`) and `Tools/pocket/render_heroes.py` (`SEATS`). The kart keeps the player's own paint on the big screen.

## Try it locally

1. Open Candy Karts in Unity 6000.0.73f1. Start from `Assets/_Game/Scenes/Boot.unity`.
2. From the `arsmi-games-platform` repo root, start the local realtime server in one terminal:

   ```powershell
   node apps/realtime-server/src/server.js
   ```

   In a second terminal, start the harness for the Unity Editor:

   ```powershell
   npm run pocket:dev "--" '--project=C:/_Harsh/UnityProjects/#ArsmiGames/CandyKart/PocketConsole' --unity-editor '--realtime=ws://localhost:3010/ws'
   ```

3. Open the printed screen link on the computer and phone link on a phone on the same Wi-Fi. In the Unity Editor, press Play. The included `PocketEditorLink` connects automatically to the local test tool. For the final check, build WebGL with **Arsmi Games > Build WebGL**, then run `pocket:dev` with `--game=<full build folder>` instead of `--unity-editor`.
4. One phone plays solo; connect two to four for Party (see the flow above).

The platform checks and creates the controller zip after a recorded real-phone run:

```powershell
npm run pocket:check "--" '--project=C:/_Harsh/UnityProjects/#ArsmiGames/CandyKart/PocketConsole' '--out=C:/_Harsh/UnityProjects/#ArsmiGames/CandyKart/PocketConsole/controller.zip'
```

The zip is for Studio's Pocket Console upload; the Unity build remains a separate game upload. Do not assume a local Editor run verifies the hosted game or real phone connection.

Without the platform tools, the same kind of zip can be built here:

```powershell
python Tools/pocket/build_controller.py --project PocketConsole --out PocketConsole/controller.zip
```

It writes `pocket.controller.json` and `controller/index.html` (the entry path) as one self-contained page. The CSS and JS are inlined; the kart pictures go in as data URLs through `window.POCKET_ASSETS`, which `asset()` in `controller.js` reads; the Lilita One font (`controller/fonts/`, SIL OFL 1.1, licence carried in the page) goes in the same way. Phones make no other request. It fails above the store's 2 MB ceiling, or if the page would still load anything from outside. It does not replace `pocket:check`'s real-phone evidence gate. `dev-preview/test.html` passes against both the folder and the built page.

## Before shipping: real-phone checks

These need real phones and the `arsmi-games-platform` tools, and have not been run yet.

**1. Editor run with `pocket:dev` and 3 phones** (setup above)

1. Note the coin count on the computer's main menu.
2. Play the whole flow: lobby, garage, race, results. In the garage, browse to a kart you don't own (Mochi Pod or Licorice Luxe): it shows LOCKED and a disabled **PICK ANOTHER KART** button instead of READY.
3. Let one player go out, open SHOP and buy a kart. This needs a profile with enough coins and the kart's unlock level; below the level the kart shows "LV n" and cannot be tapped.
4. Play a second time. Press LEAVE on one phone while its kart is still racing, then use PLAY AGAIN and HOME from the host's results screen.
5. Watch the Unity Console: the `PocketSetString` logs must name the right seat numbers.
6. Check that the computer's coin count has not changed (`SaveSystem.Profile.Coins`).

**2. WebGL build**

1. Switch the build target to WebGL if the Editor is on another one, then build with **Arsmi Games > Build WebGL**.
2. Run `pocket:dev` with `--game=<build folder>` and play on real phones.
3. Run `pocket:check` (command above). It must pass and produce `PocketConsole/controller.zip`.
4. Sign in on one phone, finish a race, then reopen the game on that account. The coins and XP from the race must be there.

Also check that real player names appear once the platform sends them.

## Phone pad

`controller/` is the phone pad built to the Pocket Party design boards. It reads the per-seat JSON from `PocketScreens.cs` and sends the control ids listed in `pocket.controller.json`. The kart pictures in `controller/img/` are rendered from the hero sprites with the seat-coloured helmet:

```powershell
python Tools/pocket/render_heroes.py --kart Assets/_Game/Art/Sprites/Kart --out PocketConsole/controller/img --width 320
```

`dev-preview/` is for development only and is not part of the controller zip. Serve the folder with `python -m http.server 8765 --directory PocketConsole`, then open `http://localhost:8765/dev-preview/#PadGarage` (one scenario per design board; the links are listed beside the pad) or `http://localhost:8765/dev-preview/test.html` (drives the pad with Pocket messages and checks what it sends back).
