# Pocket Console Party: Pad and Big Screen Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the approved Pocket Console phone pad and big-screen Party designs into Candy Karts. Each phone plays on its own Arsmi profile and shows its player's name.

**Architecture:**
- **Pure rules** (plain C#, NUnit-tested, no scene objects):
  - the lobby and garage model, kart rules and standings;
  - rewards, seat names and the seat-screen payloads.
- **Unity glue:**
  - `PocketConsoleController` drives the flow and talks to the SDK (GameHubBridge 4.8.0, per-seat saves).
  - `PartyRace` runs the countdown and race with per-seat kart looks.
  - A new `PartyScreen` canvas, built by `UIKitBuilder`, draws the big screen.
- **Phone pad:** the HTML controller in `PocketConsole/controller`, rewritten to the pad boards.

**Tech Stack:** Unity 6000.0.73f1 (URP, uGUI, TMP), C#, NUnit EditMode, com.arsmi.gamehub 4.8.0, plain HTML/CSS/JS controller, Python/PIL for the phone's kart images.

**Spec:** `docs/superpowers/specs/2027-01-01-pocket-party-design.md`, plus the canvas boards it links (the visual source of truth for every screen).

## Global Constraints

- The game must still build and run as a normal solo game with no phones connected. A solo run started from a phone is the existing solo game.
- Seat (helmet) colours: P1 `#FF4D4D`, P2 `#FFA233`, P3 `#FFD633`, P4 `#5AD469`. The kart keeps the player's own paint (`EquippedPaintId`). No tint, overlay or outline on party karts.
- Free in Party: `body_tub`, `body_scooter`, `body_buggy`. `body_pod` and `body_luxe` need the player's own ownership.
- A seat's profile is the JSON under key `candykart.profile` in that seat's save (`GameHubBridge.PocketGetString/PocketSetString`). Party never writes to `SaveSystem.Profile` (the screen's save).
- Never write a seat's profile before that seat's save has arrived (`PocketSaveReady(slot)`). Hold the change and apply it on `OnPocketPlayerData`.
- Name fallback: `P{slot}`. Names are trimmed and cut to 12 characters on screen.
- Font Lilita One and the UI kit prefabs (`Control_*`) for every new big-screen element. The canvas boards set the layout.
- EditMode test run (Unity closed):
  `"/c/Program Files/Unity/Hub/Editor/6000.0.73f1/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -assemblyNames CandyKart.Tests.EditMode -testResults Temp/editmode.xml -logFile Temp/editmode.log`. Pass = exit code 0 and `failed="0"` in `Temp/editmode.xml`.

## Open decisions (owner)

1. **Where the player name comes from.** SDK 4.8.0 sends no name for a phone seat: the join message carries `playerSlot`, and the seat save carries game data only. This plan reads `displayName`, then `username`, from the join/reconnect JSON (the names the SDK already uses for the screen's user profile). That works once the platform adds those fields to `player_joined` / `player_reconnected`. Until then everyone shows as P1–P4. If the owner puts the name somewhere else, only `PocketSeatName.From` changes (Task 2).
2. **Party reward rule** (proposed, pinned by tests in Task 2; change the numbers there):
   - Coins = `gates × 2` + place bonus (1st +30, 2nd +15, 3rd +5).
   - XP = `max(5, gates × 3)` + place bonus (1st +30, 2nd +15, 3rd +5).

## Review Focus

1. **A seat's save arrives after the player is already out.** Expected: their rewards are applied on top of the arrived profile, never over an empty one (test in Task 4).
2. **A player leaves mid-race while still alive.** Expected: LEAVE on the phone sends `leave` first, so the game eliminates them and writes their rewards before the phone disconnects. A phone that just drops keeps nothing from that race (tests in Tasks 4 and 6).
3. **Seats renumber after a leave** (P3 leaves, P4 becomes P3). Expected: the name, pick, ready state, pending rewards and helmet colour move with the player. The helmet colour is the new seat's colour, because the platform recolours the phone (test in Task 3).
4. **A player picks a kart they don't own** (Pod or Luxe). Expected: READY is refused and the big screen keeps them at PICKING (test in Task 3).
5. **Two players eliminated on the same gate row.** Expected: they share the place, and both get that place's bonus. If that row eliminates everyone left, there is no winner and no 1st place (test in Task 5).

---

### Task 0: Preconditions

- [ ] **Step 1:** The working tree holds the owner's uncommitted Party work (`PartyRace.cs`, `PartySmoke.cs`, `PocketEditorLink.cs` moved to `Systems/`, controller changes). Ask the owner to commit it, or get their OK to commit it as "feat: party race prototype", before Task 1. Do not start on a dirty tree.
- [ ] **Step 2:** Branch `pocket-party` from the current branch.

### Task 1: SDK 4.8.0

**Files:**
- Modify: `Packages/manifest.json` (`com.arsmi.gamehub` hash `17f2732ff8f46f23dbcc29fd04606026453b9192` → `ee17fd5c76ee5bc56b0f34651bb2c48f71c94bd4`), `Packages/packages-lock.json` (Unity rewrites it)
- Modify: `Assets/WebGLTemplates/ArsmiGames/gamehub-sdk.js`, `index.html`: reinstall them with **Arsmi Games > Reinstall WebGL template** (web SDK 2.7.0)
- Modify: `Assets/_Game/Scripts/Systems/PocketEditorLink.cs`: add the cases `OnGameHubPocketPlayerData` and `OnGameHubControlMode` to the `Update` switch

**Interfaces:**
- Produces: `GameHubBridge.OnPocketPlayerData (Action<int slot, bool signedIn>)`, `PocketSaveReady(int)`, `PocketSaveSignedIn(int)`, `PocketGetString(int, string, string)`, `PocketSetString(int, string, string)`, `PocketFlush(int)`.

- [ ] **Step 1:** Change the hash and open Unity, so it resolves the package. Confirm `Library/PackageCache/com.arsmi.gamehub@*/package.json` says `"version": "4.8.0"`.
- [ ] **Step 2:** Reinstall the WebGL template. `git diff --stat Assets/WebGLTemplates` should show only `gamehub-sdk.js` (and `index.html` if the package changed it).
- [ ] **Step 3:** Add the two editor-link cases.
- [ ] **Step 4:** Run the EditMode tests (command in Global Constraints). Expected: all pass. Run **Candy Kart > Party Smoke** (`PartySmoke.Run`). Expected: the log says `[party-smoke] PASS`.
- [ ] **Step 5:** Commit: `chore: update GameHub SDK to 4.8.0 (per-player Pocket saves)`.

### Task 2: Party rules: karts, rewards, names, seat colours

**Files:**
- Create: `Assets/_Game/Scripts/Systems/PartyRules.cs` (namespace `CandyKart.Systems`)
- Test: `Assets/_Game/Scripts/Tests/EditMode/PartyRulesTests.cs`

**Interfaces:**
- Produces:
  - `enum PartyKartState { Free, Owned, Locked }`
  - `static class PartyKarts { static readonly string[] Order = { "body_tub", "body_scooter", "body_buggy", "body_pod", "body_luxe" }; static bool IsFreeInParty(string bodyId); static PartyKartState StateOf(PlayerProfile profile, string bodyId); static bool CanRace(PlayerProfile profile, string bodyId); }`
  - `readonly struct PartyReward { int Coins; int Xp; }` and `static class PartyRewards { static PartyReward For(int place, int gates); static void Apply(PlayerProfile profile, PartyReward reward); }`. `place` is 1-based; 0 means no place (a draw row), with no bonus.
  - `static class PocketSeatName { const int MaxChars = 12; static string From(string joinJson, int slot); }`
  - `static class SeatColors { static Color32 For(int slot); static string Hex(int slot); }`

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void FreeBodiesRaceWithoutOwnership() { var p = new PlayerProfile();
  Assert.AreEqual(PartyKartState.Free, PartyKarts.StateOf(p, "body_buggy"));
  Assert.AreEqual(PartyKartState.Locked, PartyKarts.StateOf(p, "body_pod"));
  Assert.IsFalse(PartyKarts.CanRace(p, "body_luxe")); }
[Test] public void OwnedPremiumBodyRaces() { var p = new PlayerProfile(); p.OwnedItemIds.Add("body_luxe");
  Assert.AreEqual(PartyKartState.Owned, PartyKarts.StateOf(p, "body_luxe")); Assert.IsTrue(PartyKarts.CanRace(p, "body_luxe")); }
[Test] public void UnknownBodyIsLocked() => Assert.AreEqual(PartyKartState.Locked, PartyKarts.StateOf(new PlayerProfile(), "body_rocket"));
[Test] public void RewardRule() {
  Assert.AreEqual((54, 66), Pair(PartyRewards.For(1, 12)));   // 24+30, 36+30
  Assert.AreEqual((29, 36), Pair(PartyRewards.For(2, 7)));    // 14+15, 21+15
  Assert.AreEqual((5, 10), Pair(PartyRewards.For(3, 0)));     // 0+5, max(5,0)+5
  Assert.AreEqual((10, 15), Pair(PartyRewards.For(4, 5)));
  Assert.AreEqual((6, 9), Pair(PartyRewards.For(0, 3))); }   // draw row: no bonus
[Test] public void ApplyAddsCoinsAndXp() { var p = new PlayerProfile(); PartyRewards.Apply(p, PartyRewards.For(1, 12));
  Assert.AreEqual(54, p.Coins); Assert.AreEqual(66, p.TotalXp); }
[Test] public void NameFromDisplayNameThenUsernameThenSeat() {
  Assert.AreEqual("Mira", PocketSeatName.From("{\"playerSlot\":2,\"displayName\":\"  Mira \",\"username\":\"mira7\"}", 2));
  Assert.AreEqual("mira7", PocketSeatName.From("{\"playerSlot\":2,\"username\":\"mira7\"}", 2));
  Assert.AreEqual("P2", PocketSeatName.From("{\"playerSlot\":2}", 2));
  Assert.AreEqual("P3", PocketSeatName.From("not json", 3));
  Assert.AreEqual("Bartholomew", PocketSeatName.From("{\"displayName\":\"Bartholomew Candyfloss\"}", 1)); }  // cut to 12, then trimmed
[Test] public void SeatColoursMatchThePhone() {
  Assert.AreEqual("#FF4D4D", SeatColors.Hex(1)); Assert.AreEqual("#5AD469", SeatColors.Hex(4)); }
```

- [ ] **Step 2:** Run the tests. Expected: they fail to compile (the types don't exist yet).
- [ ] **Step 3:** Implement `PartyRules.cs`. Read the names with `JsonUtility` into a `[Serializable]` class with `displayName` and `username`. Trim the name, cut it to `MaxChars`, then trim again. Treat whitespace or empty as missing.
- [ ] **Step 4:** Run the tests. Expected: they pass.
- [ ] **Step 5:** Commit: `feat(party): kart, reward, name and seat-colour rules`.

### Task 3: Lobby and garage model

**Files:**
- Create: `Assets/_Game/Scripts/Systems/PartyLobby.cs`
- Test: `Assets/_Game/Scripts/Tests/EditMode/PartyLobbyTests.cs`

**Interfaces:**
- Consumes: `PartyKarts`, `PocketSeatName` (Task 2).
- Produces:
  - `enum PartyPhase { Lobby, Garage, Racing, Results }`
  - `sealed class PartySeat { int Slot; string Name; bool Joined; int KartIndex; bool Ready; PlayerProfile Profile; string BodyId => PartyKarts.Order[KartIndex]; }`
  - `sealed class PartyLobby`, with:
    - `PartyPhase Phase`, `int Count` (joined seats), `PartySeat Seat(int slot)`;
    - `void Join(int slot, string name)`, `void Rename(int slot, string name)`, `void Leave(int slot)` (compacts seats above `slot` down by one, like the platform), `void SetProfile(int slot, PlayerProfile profile)`;
    - `bool OpenGarage()` (needs `Count >= 2`; clears Ready and keeps picks), `void Browse(int slot, int direction)` (wraps around and clears Ready), `bool TryReady(int slot)` (false when `!PartyKarts.CanRace(profile, BodyId)`), `void Unready(int slot)`, `bool AllReady`;
    - `void BeginRace()`, `void ShowResults()`, `void BackToLobby()`;
    - `event Action Changed`.
  - A seat's first pick is its profile's `EquippedKartId` when it can race that kart, else `body_tub`.

- [ ] **Step 1: Write the failing tests**
  - `GarageNeedsTwoPlayers`: one joined → `OpenGarage()` is false; two → true, and `Phase == Garage`.
  - `FirstPickIsEquippedWhenRaceable`: profile equipped `body_pod` and not owned → `BodyId == "body_tub"`; owned → `"body_pod"`.
  - `LockedKartCannotBeReady`: browse P2 onto `body_pod` with no ownership → `TryReady(2)` false, `Seat(2).Ready` false, `AllReady` false.
  - `BrowsingClearsReady` and `BrowseWrapsAround`: from index 0, `Browse(-1)` gives `body_luxe`.
  - `AllReadyWhenEveryJoinedSeatReady`: 3 joined, 2 ready → false; 3 ready → true.
  - `LeaveCompactsSeats`: seats 1–4 named A–D, P4 ready on `body_buggy`, `Leave(3)` → `Count == 3`, `Seat(3).Name == "D"`, `Seat(3).BodyId == "body_buggy"`, `Seat(3).Ready` true, `Seat(4).Joined` false.
  - `LeaveDuringGarageBelowTwoReturnsToLobby`: 2 in the garage, one leaves → `Phase == Lobby`.
  - `PlayAgainKeepsPicksClearsReady`: race, then results, then `OpenGarage()` → the picks are the same and every Ready is false.
- [ ] **Step 2:** Run the tests. Expected: they fail to compile.
- [ ] **Step 3:** Implement `PartyLobby.cs`. Seats are an array of 4. Raise `Changed` after each state change.
- [ ] **Step 4:** Run the tests. Expected: they pass.
- [ ] **Step 5:** Commit: `feat(party): lobby and garage model`.

### Task 4: Seat profiles on the player's own save

**Files:**
- Modify: `Assets/_Game/Scripts/Systems/SaveSystem.cs`. Add `public static PlayerProfile ParseProfile(string json)`, which parses, migrates and sanitises exactly as `Load` does (null for empty or unreadable), and `public const string ProfileKeyName = ProfileKey`.
- Create: `Assets/_Game/Scripts/Systems/PocketSeatProfiles.cs`
- Test: `Assets/_Game/Scripts/Tests/EditMode/PocketSeatProfilesTests.cs`

**Interfaces:**
- Consumes: `PartyRewards` (Task 2), `ShopRules.TryBuy` (existing).
- Produces:
  - `interface ISeatSaveStore { bool Ready(int slot); bool SignedIn(int slot); string Get(int slot, string key); void Set(int slot, string key, string value); void Flush(int slot); }`
  - `sealed class HubSeatSaveStore : ISeatSaveStore`, over `GameHubBridge`.
  - `sealed class PocketSeatProfiles` (ctor `(ISeatSaveStore store)`), with:
    - `PlayerProfile Get(int slot)` (a fresh profile until the save arrives);
    - `void OnSaveArrived(int slot)` (reloads, then applies anything held);
    - `void Reward(int slot, PartyReward reward)`;
    - `PurchaseResult Buy(int slot, ShopCatalog.ItemDef item, int level)`;
    - `void Leave(int slot)` (drops that seat's entry and shifts the higher seats down).
  - Every write is `Set(slot, SaveSystem.ProfileKeyName, JsonUtility.ToJson(profile))` followed by `Flush(slot)`.

- [ ] **Step 1: Write the failing tests** (with a `FakeStore : ISeatSaveStore` in the test file)
  - `RewardBeforeSaveArrivesIsHeldThenApplied`: the store isn't ready → `Reward(2, (54, 66))` makes no `Set` call. The store becomes ready with a profile of 100 coins and 10 XP → `OnSaveArrived(2)` → one `Set`, with 154 coins and 76 XP in the JSON, and one `Flush(2)`.
  - `RewardAfterSaveWritesOnce`: a ready profile with 0 coins → `Reward` → exactly 1 `Set` and 1 `Flush`.
  - `BuyUsesTheSeatsCoins`: seat 3 has 900 coins → `Buy(body_buggy at 800)` → `Purchased`; the stored JSON has 100 coins and owns `body_buggy`. `SaveSystem.Profile` is untouched (compare its coins before and after).
  - `BuyWithoutEnoughCoinsWritesNothing`.
  - `LeaveShiftsHeldRewards`: a reward held for seat 4, then `Leave(3)`, then seat 3's save arrives → the reward lands on seat 3.
- [ ] **Step 2:** Run the tests. Expected: they fail.
- [ ] **Step 3:** Implement. `HubSeatSaveStore` maps straight onto `PocketSaveReady`, `PocketSaveSignedIn`, `PocketGetString`, `PocketSetString` and `PocketFlush`.
- [ ] **Step 4:** Run the tests. Expected: they pass, and the existing `ProfileMigrationTests` still pass.
- [ ] **Step 5:** Commit: `feat(party): seat profiles on each player's own save`.

### Task 5: Standings, countdown and per-seat karts in PartyRace

**Files:**
- Create: `Assets/_Game/Scripts/Gameplay/PartyStandings.cs`
- Test: `Assets/_Game/Scripts/Tests/EditMode/PartyStandingsTests.cs`
- Modify: `Assets/_Game/Scripts/Gameplay/PartyRace.cs`:
  - `Begin(int players)` → `Begin(KartLookData[] looks)` (one look per seat);
  - delete `Tint` and `OnGUI`;
  - add the countdown and the read-only state below.
- Modify: `Assets/_Game/Scripts/Gameplay/KartLook.cs`. Add `public void ShowSeat(KartLookData look)`: it pins this renderer to `look`, stops following `KartAppearance.Changed`, and `ClearSeat()` undoes that.
- Modify: `Assets/_Game/Scripts/Gameplay/KartController.cs`. `ShowPartyVisuals()` keeps working for the pinned look.
- Modify: `Assets/_Game/Scripts/Editor/PartySmoke.cs`, for the new `Begin` and to wait out the countdown.

**Interfaces:**
- Consumes: `SeatColors` (Task 2), `KartAppearance.With`, `KartLookData` (existing).
- Produces:
  - `sealed class PartyStandings` (ctor `(int players)`), with: `void RowJudged(IReadOnlyList<int> eliminatedSlots, int aliveAfter)`, `int PlaceOf(int slot)` (0 until decided), `int Winner` (0 = none), `void Finish(IReadOnlyList<int> aliveSlots)`, `void Leave(int slot)` (compacts).
    - Place for a row = `aliveAfter + 1`, shared by the whole row.
    - At the finish, one survivor gets place 1. If the last row eliminates everyone, that row's place is 1 and `Winner == 0`.
  - `PartyRace`:
    - `bool IsCountingDown`, `float CountdownLeft` (starts at 3);
    - `int Gates(int slot)`, `int PlaceOf(int slot)`;
    - `GateRow Prompt`, `Rect PaneRect(int slot)` (the camera viewport rect for that seat);
    - `event Action<int> SeatEliminated` (existing).
  - The seat look is `new KartLookData(body, paintColour, SeatColors.For(slot), trail)`, built in `PocketConsoleController` (Task 6).

- [ ] **Step 1: Write the failing standings tests**
  - `FirstOutOfFourIsFourth`: `RowJudged([3], 3)` → `PlaceOf(3) == 4`.
  - `SameRowSharesPlace`: `RowJudged([2, 4], 2)` → both 3rd.
  - `SurvivorWins`: after rows leaving one alive, `Finish([1])` → `PlaceOf(1) == 1`, `Winner == 1`.
  - `LastRowTakesEveryoneIsADraw`: 2 alive, `RowJudged([1, 2], 0)` → both `PlaceOf == 1`, `Winner == 0`.
  - `LeaveCompacts`: place stored for seat 4, then `Leave(2)` → it's at seat 3.
- [ ] **Step 2:** Run the tests. Expected: they fail.
- [ ] **Step 3:** Implement `PartyStandings`, then wire it into `PartyRace.JudgeRow`, `LeaveSeat` and `Finish`.
  - `StartRound` sets `IsCountingDown = true`, `CountdownLeft = 3`, and track speed 0.
  - `Update` counts down on unscaled time, then sets `IsRunning = true`. Steering is ignored during the countdown.
  - Raise `Changed` when the countdown starts and ends.
- [ ] **Step 4:** Add `KartLook.ShowSeat`. In `Setup`, call it on each cloned kart with its look, then delete `Tint`.
- [ ] **Step 5:** Run the EditMode tests and Party Smoke. Expected: all pass. Update the smoke to check each party kart's `_HelmetColor` equals `SeatColors.For(slot)`, and that its sprite colour is white (no tint).
- [ ] **Step 6:** Commit: `feat(party): standings, countdown and seat looks`.

### Task 6: Flow and phone screens in PocketConsoleController

**Files:**
- Create: `Assets/_Game/Scripts/Systems/PocketScreens.cs` (pure payload builders)
- Test: `Assets/_Game/Scripts/Tests/EditMode/PocketScreensTests.cs`
- Modify: `Assets/_Game/Scripts/Systems/PocketConsoleController.cs`
- Modify: `PocketConsole/pocket.controller.json`

**Interfaces:**
- Consumes: `PartyLobby` (Task 3), `PocketSeatProfiles` (Task 4), `PartyRace` and `PartyStandings` (Task 5), `PocketSeatName`, `PartyRewards`, `PartyKarts` (Task 2).
- Produces:
  - Phone screen ids:
    - solo: `lobby`, `playing`, `paused`, `revive`, `over`;
    - party: `party_garage`, `party_race`, `party_out`, `party_shop`, `party_wait`, `party_paused`, `party_over`.
  - Controls:
    - solo: `start`, `left`, `right`, `pause`, `resume`, `home`, `revive`, `decline`, `again`;
    - garage: `kart_prev`, `kart_next`, `ready`, `unready`;
    - shop: `shop`, `back`, `buy_body_scooter`, `buy_body_buggy`, `buy_body_pod`, `buy_body_luxe`;
    - anywhere: `leave`.
  - `[Serializable] sealed class SeatScreen`, built by `static string PocketScreens.Seat(...)`. Fields:
    - every screen: `slot`, `name`, `host` (slot==1), `coins`;
    - player list: `players` (array of `{slot, name, state}`, where state is "host" | "joined" | "picking" | "ready" | "racing" | "out");
    - garage: `kart` (body id), `kartState` ("free" | "owned" | "locked"), `ready`;
    - race and out: `gates`, `place`, `rewardCoins`, `rewardXp`, `signedIn`;
    - results: `ranks` (array of `{place, slot, name, gates, coins, xp}`), `winner`;
    - shop: `shop` (array of `{id, price, state}`, state "owned" | "buy" | "short").
  - `mode` and `points` are kept for the solo screens.

- [ ] **Step 1: Write the failing payload tests**
  - `GaragePayloadForLockedPick`: P2 on `body_pod` not owned → JSON has `"kart":"body_pod"`, `"kartState":"locked"`, `"ready":false`, `"host":false`.
  - `PlayersListStates`: P1 ready, P3 picking → `players[0].state == "ready"`, `players[2].state == "picking"`.
  - `OutPayloadCarriesPlaceAndRewards`: P3 is 3rd with 7 gates → `place 3`, `gates 7`, `rewardCoins 19`, `rewardXp 26` (from `PartyRewards.For(3, 7)`).
  - `ResultsRanksSortedByPlace`, and `ShopStates`: coins 900 → luxe "short", buggy "buy", tub "owned" (all five karts listed, as on the board).
  - `NamesFallBack`: a seat with no name gives `"name":"P2"`.
- [ ] **Step 2:** Run the tests. Expected: they fail.
- [ ] **Step 3:** Implement `PocketScreens`.
- [ ] **Step 4:** Rewire `PocketConsoleController`:
  - **Join and reconnect:** `lobby.Join(slot, PocketSeatName.From(json, slot))` (a reconnect calls `Rename`). Subscribe `OnPocketPlayerData` → `profiles.OnSaveArrived(slot)`, then `lobby.SetProfile`.
  - **`start` from P1 in Menu:** with `Count == 1`, the existing `game.StartRun()`. With `Count >= 2`, `lobby.OpenGarage()`.
  - **Garage:** `kart_prev`/`kart_next` go to `Browse`, `ready` to `TryReady`, `unready` to `Unready`. When `AllReady`, call `BeginRace()` and `PartyRace.Begin(looks)`. Build `looks[i]` from the seat's body item, its profile's paint colour, `SeatColors.For(slot)` and the profile's trail.
  - **`SeatEliminated(slot)`:** `profiles.Reward(slot, PartyRewards.For(race.PlaceOf(slot), race.Gates(slot)))`, then show `party_out` for that seat.
  - **Race finish:** reward the winner (and a draw row), call `ShowResults()`, and show `party_over` on every seat.
  - **`shop`, `back`, `buy_*`:** only allowed while that seat is out or in results. A buy goes to `profiles.Buy`, then the seat's screen is pushed again.
  - **`leave`:** while racing and alive, eliminate (which rewards) and push screen `left` to that seat. In other phases, push `left` at once. The platform's `player_left` then runs `lobby.Leave`, `profiles.Leave` and `race.LeaveSeat`.
  - **P1 `again` in Results:** `PartyRace.ReturnToMenu()`, then `lobby.OpenGarage()`. **P1 `home`:** `ReturnToMenu()` and `BackToLobby()`.
  - Push every seat's screen whenever `lobby.Changed` or `PartyRace.Changed` fires, as the old `SyncState` did. Replace the `PocketSchema` button list with the control ids above.
- [ ] **Step 5:** Update `pocket.controller.json`: the screens and controls above, each control on its screens, `leave` on every screen except `lobby`. Run
  `npm run pocket:dev "--" '--project=C:/_Harsh/UnityProjects/#ArsmiGames/CandyKart/PocketConsole' --unity-editor '--realtime=ws://localhost:3010/ws'` (from the platform repo). Expected: it loads the manifest with no errors.
- [ ] **Step 6:** Run the EditMode tests and Party Smoke. Expected: all pass.
- [ ] **Step 7:** Commit: `feat(party): round flow, seat saves and phone screens`.

### Task 7: The phone pad

**Files:**
- Create: `Tools/pocket/render_heroes.py` (from the canvas work: it recolours the hero layers with the helmet mask, with the same maths as `Shaders/KartTint.hlsl`)
- Create: `PocketConsole/controller/img/{tub,scooter,buggy,pod,luxe}_p{1..4}.png` (20 files, 320 px wide, the classic paint) and `dizzy_p{1..4}.png`
- Modify: `PocketConsole/controller/index.html`, `controller.css`, `controller.js` (rewritten)

**Interfaces:**
- Consumes: the screen ids, controls and `SeatScreen` fields from Task 6.

- [ ] **Step 1:** Render the images with `python Tools/pocket/render_heroes.py --out PocketConsole/controller/img --width 320`. Expected: 24 PNGs, together under 1.5 MB. Check it with `du -ch PocketConsole/controller/img/*.png | tail -1`.
- [ ] **Step 2:** Build the screens to the canvas boards, using the same copy, layout and seat-colour variable `--seat`:
  - **Lobby:** `PadJoinHost` / `PadJoinMember`, chosen by `host`.
  - **Solo popup:** `PadJoinSolo`. It's client-side: it appears when the host taps START with `players.length == 1`, and its "START SOLO" sends `start`.
  - **Garage:** `PadGarage` / `PadGarageLocked` / `PadGarageReady`.
  - **Race:** `PadRace`.
  - **Out:** `PadOut`.
  - **Shop:** `PadShop` (the karts tab only).
  - **Leave confirm:** `PadLeave`. Its LEAVE sends `leave`, then posts `gamehub:pocket:back` when the `left` screen arrives, or after 1.5 s.
  - **Results:** `PadResultsHost` / `PadResultsMember`.
  - Show `name` in the top bar next to the seat pill. Keep the solo `playing`/`paused`/`revive`/`over` screens working, restyled in the same kit.
- [ ] **Step 3:** Check it in the `pocket:dev` harness with 1, 2 and 4 phone tabs (the harness's phone link opened in 4 browser tabs).
  - Every board's screen must appear, the buttons must reach Unity (Console shows the Party state changing), and the controller log must show no errors.
  - Take a screenshot of each screen at 390×844 and compare it with its board. Pass = the same layout and copy. Fix differences before going on.
- [ ] **Step 4:** Commit: `feat(pocket): new phone pad`.

### Task 8: The big screen

**Files:**
- Create: `Assets/_Game/Scripts/UI/Party/PartyScreen.cs` (shows one panel per phase and owns the views), `PartySeatCardView.cs` (lobby and garage card), `PartyPaneTagView.cs`, `PartyOutView.cs`, `PartyResultsView.cs`
- Create: `Assets/_Game/Scripts/Editor/UIKitBuilder.Party.cs` (partial `UIKitBuilder`: `BuildParty(Transform canvas)`, called from `RebuildAll`)
- Modify: `Assets/_Game/Scripts/Editor/UIKitBuilder.cs` (call `BuildParty` into a new "Party Canvas" in the Game scene, sort order above `UIRoot`'s canvas)
- Modify: `Assets/_Game/Scripts/Dev/CaptureDirector.cs` (a `-candymode party` capture: 4 fake seats with names through lobby, garage, countdown, race, out and results)

**Interfaces:**
- Consumes: `PartyLobby` and `PartyPhase` (Task 3), `PartyRace.IsCountingDown/CountdownLeft/Gates/PlaceOf/Prompt/PaneRect` (Task 5), `SeatColors`, `PartyRewards` (Task 2), kit prefabs `Control_CountdownRing`, `Control_SignPlate`, pills and cards, and the `KartHeroView` prefab (`followEquipped = false`, `Show(KartLookData)`).
- Produces: `PartyScreen.Bind(PartyLobby lobby, Func<PartyRace> race)`, called by `PocketConsoleController` once it has a lobby.

- [ ] **Step 1:** Implement the views to the canvas boards:
  - **BigLobby:** seat cards with name, hero, HOST/JOINED; dashed open seats; a join-code slot left empty for the platform's own join overlay; "WAITING FOR P1 TO PRESS START".
  - **BigGarage:** live picks, READY or PICKING, the "N OF M READY" dots.
  - **BigCountdown:** the ring from `CountdownLeft`, and a tag per pane.
  - **BigRace2 / BigRaceOut:** pane tags at each `PaneRect` corner (name and gates), one shared sign from `Prompt` (TAKE/AVOID + colour word + swatch), the "N STILL RACING" pill, and the out overlay on the seat's pane (name, place, gates, rewards).
  - **BigResults:** a podium for the top 3 with a crown on 1st, a side card for 4th, and the footer.
  - The screen shows when phones are connected and the game is in Menu (lobby and garage), and during Party phases. The solo `UIRoot` is hidden while it's up.
- [ ] **Step 2:** Run **Candy Kart > Rebuild UI Kit + Screens**. Expected: no errors, and `SceneAudit` passes.
- [ ] **Step 3:** Make a capture build (`DevBuild.BuildWindows`, then the player with `-candymode party -candyshots <dir>`). Compare each frame at 1280×720 with its big-screen board. Pass = the same layout, copy and colours. Also check that names appear on cards, tags, the out overlay and the podium.
- [ ] **Step 4:** Run the EditMode tests and Party Smoke. Expected: all pass.
- [ ] **Step 5:** Commit: `feat(party): big screen`.

### Task 9: End-to-end check and docs

**Files:**
- Modify: `PocketConsole/README.md` (new flow, controls, per-player saves, name source), `docs/PRODUCTION_PLAN.md`, `docs/DECISIONS.md` (reward rule, name source, free karts)

- [ ] **Step 1:** Editor run with `pocket:dev` and 3 real phones. Play the whole flow twice: lobby, garage (one locked pick refused), race, one out, then shop with a buy. Then one LEAVE while alive, results, PLAY AGAIN, HOME.
  - Watch the Console for `PocketSetString` logs on the right seats. The screen's save coins must be unchanged: compare `SaveSystem.Profile.Coins` before and after.
- [ ] **Step 2:** WebGL build (**Arsmi Games > Build WebGL**), then `pocket:dev --game=<build>` with real phones, then `pocket:check` to produce `PocketConsole/controller.zip`. Expected: the check passes. Sign in on one phone, finish a race, and reopen the game on that account. Expected: the coins and XP from the race are there.
- [ ] **Step 3:** Update the docs, then commit: `docs: Pocket Console party flow`.
