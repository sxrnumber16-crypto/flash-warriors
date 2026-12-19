# FLASH WARRIORS — Sunset Duels

![Unity](https://img.shields.io/badge/Unity-2022.3.44f1-black?logo=unity)
![Platform](https://img.shields.io/badge/Android-7.0%2B%20(ARM64)-green?logo=android)
![Version](https://img.shields.io/badge/version-4.5-orange)
![License](https://img.shields.io/badge/code%20license-MIT-blue)

A fast 2D arena fighting game for Android. Sunset duels on a pixel-art arena: climb an 8-fighter AI ladder, train in endless practice, or fight a friend over LAN with a full 8/16-player knockout tournament.

![Main menu](docs/screenshots/01-menu.png)

## Download

**[⬇ Latest APK — FLASH WARRIORS v4.5](https://github.com/sxrnumber16-crypto/flash-warriors/releases/latest)**

Android 7.0+ · ARM64 · 19 MB · installs as an update over previous versions.

## Features

- **Arcade ladder** — 8 AI opponents from Raju to Tiger Sohel, the Champion. First to 2 rounds, 60-second rounds, unlock the next fighter by winning.
- **Practice mode** — endless training against any opponent: Dummy, Block only, Easy fight, Normal fight. Health refills after every KO.
- **LAN 1v1 & tournaments** — hotspot hosting with automatic discovery (no IP typing: join the host's Wi-Fi, tap JOIN beside their name, both press READY, 3-second countdown), deterministic lockstep netcode (desync-checked every 60 frames), 8/16-player knockout brackets with AI fill-ins.
- **Difficulty** — Easy / Normal / Hard, tuned and verified with a headless balance simulator.
- **Fighting styles** — 7 fighters, each with a unique 50-meter special (dash strike, rising uppercut, triple slash, spin slash, armored shield bash, spear lunge, fireball) plus a block-beating throw and air-dive specials.
- **Premium menu design** — angled buttons, fighter previews with PWR/SPD/RNG stat bars, HOW TO PLAY screen.
- **60 fps** — ASTC-compressed sprites, fixed-timestep simulation, pooled particles.

| Character select | Fight |
|---|---|
| ![Character select](docs/screenshots/08-char.png) | ![Punch](docs/screenshots/03-punch.png) |

| Special move | KO |
|---|---|
| ![Special](docs/screenshots/05-special.png) | ![KO](docs/screenshots/06-ko.png) |

| LAN — tap JOIN beside a name | LAN — ready countdown |
|---|---|
| ![LAN join](docs/screenshots/11c-lan-join.png) | ![LAN countdown](docs/screenshots/11e-lan-countdown.png) |

## Controls

| Action | Touch | Keyboard |
|---|---|---|
| Move | Joystick drag | A / D or ← / → |
| Jump | Joystick up / JUMP | W / ↑ |
| Block | Joystick down / BLK | S / ↓ |
| Dash | Double-flick joystick | Double-tap A / D |
| Punch | PUNCH | J |
| Kick | KICK | K |
| Throw (beats block) | THROW / PUNCH+KICK | J+K |
| Style special (50 meter) | SP (in air = dive) | L |
| Pause | ❚❚ button | P / Esc |

## How the game is built

```
Assets/Scripts/
├── Sim/        Deterministic simulation — fighters, AI, match state (pure C#, no engine refs)
├── View/       Sprite fighters, parallax arena, particles, portrait medallions
├── Net/        LAN lockstep + tournament bracket (TCP 7777)
├── Main.cs     Game flow, menus, HUD, touch controls
└── Sfx.cs      Synthesized sound effects
Assets/Editor/  Build + art-import + automated playtest/capture tooling
tools/          Headless balance harness (40 seeded matches per level)
docs/           Design notes, changelog, screenshots
```

The simulation is fully deterministic (seeded RNG, frame-based hit-stop and slow-motion), which is what makes LAN lockstep possible: both phones run the identical 60 Hz sim and exchange only per-frame input bitmasks, verified by a state hash every 60 frames.

**Balance** (simulated, mid-skill proxy vs ladder): 100 / 85 / 75 / 53 / 28 / 18 / 18 / 20% win rates across levels 1–8; button-mashing wins 0% from level 3 up. See [docs/DESIGN.md](docs/DESIGN.md).

## Building from source

1. Install **Unity 2022.3.44f1** with the Android module.
2. Download the full project zip from the [latest release](https://github.com/sxrnumber16-crypto/flash-warriors/releases/latest) (`flash-warriors-source-v4.5.zip` — includes all art assets) and open it in Unity. The code in this repo mirrors the zip's `Assets/Scripts`, `Assets/Editor` and `tools` folders for browsing.
3. Build: `NeonClash.EditorTools.BuildScript.BuildAndroidFromCli` (package `com.salman.neonclash`, minSdk 24, targetSdk 34, ARM64, IL2CPP).

## Credits

- **Fighter sprites:** [LuizMelo](https://luizmelo.itch.io/) — Martial Hero 1/2/3, Fantasy Warrior, Hero Knight, Huntress, Evil Wizard (CC0)
- **Arena background:** [LukaRaii](https://lukaraii.itch.io/pixel-parallax-backgrounds-vol-1) — Pixel Parallax Vol. 1, Sakura Dusk
- **Font:** [Rajdhani Bold](https://fonts.google.com/specimen/Rajdhani) (OFL)
- **Engine:** Unity 2022.3 LTS

## License

Game code is released under the [MIT License](LICENSE). Third-party art assets remain under their own licenses (see Credits).
