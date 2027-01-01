# Pocket Console Party: pad and big screen design

**Status:** approved by the owner on 2027-01-01.
**Visual design:** the "Candy Karts: Game Mockup" canvas, rows "New Pocket Console pad: design proposal" (12 phone boards) and "Pocket Console big screen: design proposal" (6 big-screen boards): https://claude.ai/artifact/BBfxb96H5MBVbzeJ7LV6Lh

## Intent

Candy Karts on Pocket Console: phones are the controllers, the computer is the shared screen. One to four players. The current build has a working Party race with placeholder UI (IMGUI boxes, tinted karts, a button-list controller). This design replaces that with the Sticker Pop look of the rest of the game and a proper round flow.

## Goals

- Phone pad and big screen follow the flow below, screen for screen, as drawn on the canvas.
- Each phone is its own Arsmi Games player: their own coins, owned karts, rewards and name.
- Players find themselves on the shared screen by seat colour and name.

## Non-goals

- Online play. Everything is one room, one screen.
- Changing solo play: a solo run started from a phone is the existing game.
- Trails and boosts in the Party shop (the phone shop sells karts in this version).

## Anti-goals

- A player's coins, karts or XP ending up on the host's or the screen's save.
- Any overlay, outline or tint on a kart to mark its player. The helmet colour does that.
- Losing rewards a player has already been shown.

## Flow

1. **Joined.** The host (P1) sees the title, the players and START. Members see the title and "Waiting for P1 to start". START with nobody else joined shows a "Playing solo" popup on the host's phone, then starts a solo run. The big screen shows the lobby: a seat card per player, an open card for each free seat, and the join code.
2. **Garage.** START with two or more players opens the garage on every phone and on the big screen. Each player browses karts and taps READY. The big screen shows each player's current kart live, and READY or PICKING. The race starts when everyone is ready.
3. **Race.** A 3-2-1 countdown over the split screen, then the race. Big screen: one shared colour sign; a tag per pane with helmet, name and gates. Phone: big LEFT and RIGHT buttons at the bottom.
4. **Out.** A player who takes a wrong gate gets their own game over on the phone: place, gates, coins and XP (already saved), and SHOP. They can shop with their own coins or wait until the race ends. On the big screen their pane greys out with "P3 IS OUT!", their place, gates and rewards.
5. **All over.** Ranks and winner on every phone and a podium on the big screen. Only the host has PLAY AGAIN and HOME.

Leave is available on every phone screen, with a confirm popup.

## Decisions

- **Karts.** Candy Classic, Sky Scooter and Berry Buggy are free for everyone in Party. Mochi Pod and Licorice Luxe only for a player who owns them on their own profile.
- **Seat colours** (helmet): P1 #FF4D4D, P2 #FFA233, P3 #FFD633, P4 #5AD469. The kart keeps the player's own paint.
- **Profiles.** Each phone's save is its own account's Candy Karts save (SDK 4.8.0 per-seat save), in the same format as the single-player save.
- **Rewards.** Coins and XP go to the player's own save when they are out, or when they leave. The amounts are a proposal in the plan (Party reward rule), to be confirmed by the owner.
- **Names.** Each player's name is shown on their seat card, pane tag, out overlay, podium and phone top bar. Source: see the plan's open question. Fallback: "P1" to "P4".

## Left to the builder

Layout at other aspect ratios than 16:9, animation timing, and sound, within the game's existing UI kit.
