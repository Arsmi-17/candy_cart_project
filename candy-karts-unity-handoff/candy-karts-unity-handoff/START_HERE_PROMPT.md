# Prompt to give Claude CLI

Copy everything in the block below as your first message. Run it from the folder that contains `CLAUDE.md`.

```
Read CLAUDE.md fully, then spec/components.json, spec/design-tokens.json, spec/game-balance.json and spec/SCREENS.md.

Build "Candy Karts" as a Unity 6 LTS game with BOTH a portrait layout (390x844) and a landscape layout (1280x720), WebGL first, then Android and iOS.

Important constraints:
- Do not import any image, screenshot, SVG or HTML artifact from _reference_do_not_import into the Unity project. Look at the renders only to compare. Build every component from the specs in spec/*.json, with the required stats.
- For each component or screen follow Check -> Build -> Verify from CLAUDE.md, and show me the ComponentCatalog screenshots.
- Create the Unity project in a new sibling folder (not inside _reference_do_not_import).

Start with Milestone M0 only: project setup, spec importer, font, StickerGraphic, token tests and the ComponentCatalog scene. When M0 is done, stop and give me a summary with screenshots and test results before starting M1.
```

Tips
- After each milestone, say "continue with M1", "continue with M2", and so on.
- If the CLI wants to copy a PNG into Assets, tell it: "No. Rebuild it from spec/components.json."
- Keep the Unity Editor installed and licensed on the machine so the CLI can run batch-mode tests and builds. Some steps (opening the editor, pressing Play) may need you.
