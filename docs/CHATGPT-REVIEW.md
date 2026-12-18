# ChatGPT design review — 2026-12-19

Discussion: https://chatgpt.com/c/6b25b0e2-2f64-83ee-8190-b784fc3ffbde
Salman authorized consulting ChatGPT for design/control ideas. Summary of the
critique and what was adopted into v4.4.

## ChatGPT's top-5 (by ROI)
1. Hit-stop + hit sparks — already in the game (frame-based hit-stop, particles).
2. Multi-touch input improvements — already independent touch tracking; v4.4 fixes the canvas-mapping bug.
3. Health-bar damage trail + meter glow — **adopted**.
4. Dedicated optional THROW button — **adopted** (PUNCH+KICK kept as shortcut).
5. Character victory animations — **adopted** (winner plays a victory clip on the result screen).

## Adopted into v4.4
- Dedicated THROW button next to the action arc.
- Health-bar damage trail (delayed trailing bar) + SP button pulses at ≥50 meter.
- Armor rebalanced: Shield Bash absorbs ONE hit only (×0.35 damage, no interrupt); throws beat armor.
- Throw startup 11f (was 8f), whiff punishable; loses to jumping.
- Fireball: damage 10, startup 16f, max 1 active per fighter.
- 6-frame input buffer for attack presses (deterministic, sim-side).
- Fighter stat bars (POWER/SPEED/RANGE) + style name on character select.
- HOW TO PLAY panel (controls + move list) from the main menu.
- Round countdown (3·2·1·FIGHT) in the intro window.
- Damage number popups; short vibration on heavy hits/KO (presentation only).

## Not adopted (with reasons)
- Remove the JUMP button: rejected — Salman approved the v4.1 layout including JUMP; redundancy helps beginners.
- Full interactive tutorial: deferred to v4.5 (HOW TO PLAY panel covers the need for now).
- Left-handed layout / button-size settings: deferred to v4.5.
- Daily challenges, character mastery, local records: deferred to a v4.5 retention pack.
- Training hitbox visualization: stretch goal for v4.5.

## Already present before the review
Deterministic 60 Hz sim with frame-indexed inputs + state-hash desync checks,
hit-stop/camera shake/hit flash/knockback, combo counter, round pips,
8-fighter unlock ladder, practice modes, LAN lobby + host-authoritative
tournament brackets.
