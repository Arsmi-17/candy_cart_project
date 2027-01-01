# Candy Karts Pocket Console controller

This folder is the phone controller for solo runs and local Party rounds. It is separate from Unity's `Assets` folder so it is not included in the WebGL game download. Up to four phones can join.

The Unity side is `Assets/_Game/Scripts/Systems/PocketConsoleController.cs` on the Boot scene's GameHub object. It subscribes to phone input before calling `PocketReady(4)`, maps phone buttons to solo play or Party seats, and changes phone screens with the round state. `PartyRace` runs one shared gate sequence with a separate kart and camera for each joined phone. Candy Karts pins the Unity SDK to version 4.7.0 in `Packages/manifest.json`.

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
4. For solo, use Play, Change Mode, Left, Right, Pause, Resume, revive/decline when offered, and Play Again. For Party, connect 1–4 phones before starting, then tap **Start Party** on P1. Each phone steers its own kart in its screen section. Every kart sees the same gate row; a wrong gate eliminates that kart. The last kart standing wins; with one phone, Party is a survival round that counts cleared gates. P1 controls pause, replay and menu. A phone joining mid-round waits for the next Party setup. If a phone leaves, its kart is eliminated, the remaining views fill the screen, and the SDK's phone slots compact.

The platform checks and creates the controller zip after a recorded real-phone run:

```powershell
npm run pocket:check "--" '--project=C:/_Harsh/UnityProjects/#ArsmiGames/CandyKart/PocketConsole' '--out=C:/_Harsh/UnityProjects/#ArsmiGames/CandyKart/PocketConsole/controller.zip'
```

The zip is for Studio's Pocket Console upload; the Unity build remains a separate game upload. Do not assume a local Editor run verifies the hosted game or real phone connection.

## Phone pad

`controller/` is the phone pad built to the Pocket Party design boards. It reads the per-seat JSON from `PocketScreens.cs` and sends the control ids listed in `pocket.controller.json`. The kart pictures in `controller/img/` are rendered from the hero sprites with the seat-coloured helmet:

```powershell
python Tools/pocket/render_heroes.py --kart Assets/_Game/Art/Sprites/Kart --out PocketConsole/controller/img --width 320
```

`dev-preview/` is for development only and is not part of the controller zip. Serve the folder with `python -m http.server 8765 --directory PocketConsole`, then open `http://localhost:8765/dev-preview/#PadGarage` (one scenario per design board; the links are listed beside the pad) or `http://localhost:8765/dev-preview/test.html` (drives the pad with Pocket messages and checks what it sends back).
