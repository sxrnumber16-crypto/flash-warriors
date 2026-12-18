# FLASH WARRIORS — Sunset Duels

A 2D arena fighting game for Android, built with Unity 2022.3.44f1 (IL2CPP, ARM64).

## Play
- **Arcade ladder:** 8 AI fighters (Raju → Tiger Sohel, Champion), first to 2 rounds, 60s rounds. Win to unlock the next opponent.
- **Practice:** endless training vs any opponent — Dummy, Block only, Easy fight, Normal fight.
- **LAN 1v1 & knockout tournament (8/16):** two phones on the same WiFi/hotspot, deterministic lockstep netcode.
- **Difficulty:** Easy / Normal / Hard (Settings). Sound on/off in Settings.

## Controls
- Floating joystick (left): drag = move, up = jump, down = block, double-flick = dash.
- Buttons (right): PUNCH, KICK, SP (special, 50 meter), JUMP, BLK. Pause top-right.
- Keyboard: A/D move, W jump, S block, J punch, K kick, L special, P pause.

## Source layout
- `Assets/Scripts/Sim/` — deterministic simulation (fighters, AI, match state). Pure C#, no engine references; balance-tested headlessly.
- `Assets/Scripts/View/` — sprite fighters, parallax background, particles, portraits.
- `Assets/Scripts/Net/` — LAN lockstep + tournament bracket (TCP 7777).
- `Assets/Scripts/Main.cs` — game flow, HUD, menus (premium left-panel design), touch controls.
- `Assets/Resources/art/` — fighter sprites (LuizMelo, CC0) + Sakura Dusk parallax background (LukaRaii).
- `Assets/Resources/ui/` + `labels/` — menu design sprites + English labels (Rajdhani Bold).
- `tools/` — balance harness + tests.

## Build
Unity 2022.3.44f1, Android module. `NeonClash.EditorTools.BuildScript.BuildAndroidFromCli` builds the APK (package `com.salman.neonclash`, minSdk 24, targetSdk 34, ARM64).

## Credits
- Fighter sprites: LuizMelo (itch.io, CC0) — Martial Hero 1/2/3, Fantasy Warrior, Hero Knight, Huntress, Evil Wizard.
- Background: LukaRaii Pixel Parallax Vol. 1 — Sakura Dusk.
- Font: Rajdhani Bold (OFL).
