# Changelog

## v4.5 (2026-12-19)
- **LAN without IP typing**: hotspot discovery — the host broadcasts a UDP beacon and answers TCP discovery probes; joiners listen for beacons and scan the local subnet (hotspot gateway first), then tap JOIN beside the host's name. Manual IP entry remains as a small fallback.
- **Ready + countdown**: both players press READY in the lobby, a 3-second countdown runs, then the match starts. Un-readying or disconnecting cancels the countdown. Tournament start uses the same countdown; REMATCH returns to the lobby with READY pressed.
- Verified: discovery join test (scan + probe, no IP typed) and direct-IP 1v1 both finish desync-free; balance, touch and visibility tests still pass.

## v4.4 (2026-12-19)
- **Device bug fixes** from phone playtest: fighters no longer invisible in arcade fights; touch controls, HUD and menus now anchor correctly on 21:9 phones (no cropped buttons, no black bars — background scales to aspect); "Development Build" watermark removed.
- **Fighting styles**: every fighter gets a unique 50-meter special — Dash Strike, Rising Uppercut (anti-air), Triple Slash (3 hits), Spin Slash (hits behind), Shield Bash (one-hit armor), Spear Lunge, Fireball (projectile; wizard AI plays zoner).
- **Throw**: unblockable grab that beats blocking — THROW button, PUNCH+KICK together, or J+K. Whiffs on airborne opponents; AI throws turtles.
- **Air special**: SP mid-air dives down-forward.
- **Feel**: 6-frame input buffer, health-bar damage trail, SP button pulses when the style move is ready, damage numbers, 3-2-1-FIGHT countdown, victory pose, hit vibration.
- **Menus**: style name + PWR/SPD/RNG stat bars on character select and ladder preview; HOW TO PLAY screen.
- Balance re-verified headlessly (proxy ladder 100/98/80/65/28/40/33/20); LAN lockstep re-verified desync-free with the new moves.

## v4.3 — FLASH WARRIORS (2026-12-19)
- Renamed from NEON CLASH to **FLASH WARRIORS**.
- Full premium menu redesign: left teal panel, mountain logo, angled buttons with orange highlight, English labels.
- Character select and arcade ladder now show a large fighter preview.
- New Settings screen: difficulty + sound on/off.
- Repo renamed to flash-warriors and made public; latest source published.

## v4.2 (2026-12-18)
- Proper game flow: intro → main menu → mode select → character select → fight.
- Character select: 7 fighters, saved choice, shown to LAN opponents.
- Arcade ladder locks unreached opponents.
- Practice mode: opponent + behavior (Dummy / Block only / Easy / Normal), endless with health refill.
- Difficulty: Easy / Normal / Hard (default Easy) — balance-verified.

## v4.1 (2026-12-18)
- New touch controls: floating virtual joystick (drag = move, up = jump, down = block, flick = dash) and big round action buttons with press feedback.
- Multi-touch fixed (joystick + buttons register simultaneously). Pause menu added.

## v4.0 (2026-12-18)
- Real sprite art: 7 hand-drawn fighters (LuizMelo, CC0) with slash-arc attacks matched to frame data; Sakura Dusk 5-layer parallax arena; portrait medallions from real character faces.
- ASTC texture compression, fixed 60 fps.

## v3.1 / v3.0 (2026-12-17/18)
- Unity rebuild (C#): deterministic sim, AI ladder, LAN lockstep 1v1 + 8/16 tournament — all verified desync-free in two-instance tests.

## v2.x (2026-12-17)
- HTML5 original + Android WebView app: Shadow-Fight-style silhouettes, WebRTC LAN, knockout tournaments.

## v1.0 (2026-12-17)
- First playable build: 8-fighter ladder, balance-tuned with a headless simulator.
