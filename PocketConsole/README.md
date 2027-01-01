# Candy Karts Pocket Console controller

This folder is the phone controller for the existing single-kart game. It is separate from Unity's `Assets` folder so it is not included in the WebGL game download. The controller has one seat; a future Party mode can add more.

The Unity side is `Assets/_Game/Scripts/Systems/PocketConsoleController.cs` on the Boot scene's GameHub object. It subscribes to phone input before calling `PocketReady(1)`, maps phone buttons to the current game, tells the SDK when play starts or pauses, and changes phone screens with the run state. Candy Karts pins the Unity SDK to version 4.7.0 in `Packages/manifest.json`.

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
4. Use Play, Change Mode, Left, Right, Pause, Resume, revive/decline when offered, and Play Again. The phone screen follows the game state.

The platform checks and creates the controller zip after a recorded real-phone run:

```powershell
npm run pocket:check "--" '--project=C:/_Harsh/UnityProjects/#ArsmiGames/CandyKart/PocketConsole' '--out=C:/_Harsh/UnityProjects/#ArsmiGames/CandyKart/PocketConsole/controller.zip'
```

The zip is for Studio's Pocket Console upload; the Unity build remains a separate game upload. Do not assume a local Editor run verifies the hosted game or real phone connection.
