# FLASH WARRIORS — design & balance notes

## Core loop
1v1 arena duels, first to 2 rounds, 60-second rounds. Win arcade fights to unlock stronger opponents; practice endlessly; or fight friends over LAN in 1v1 and 8/16-player knockout tournaments.

## Frame data (60 fps simulation)
| Move | Damage | Startup | Active | Recovery | Range | Notes |
|---|---|---|---|---|---|---|
| Punch | 6 | 6f | 4f | 12f | 84 | Fast, +7 meter on hit |
| Kick | 11 | 13f | 5f | 20f | 98 | Launches, +10 meter |
| Throw | 14 | 11f | 5f | 20f | 70 | Unblockable vs grounded, launches; long whiff. PUNCH+KICK together, THROW button, or J+K |
| Special | per style | per style | — | — | — | Costs 50 meter; see fighting styles below |

- Blocking: 1 chip damage, and the blocked move's total duration grows by +6f for the rest of the match — an anti-mash mechanic that makes spamming one button lose. Throws ignore block (and armor) but whiff against airborne opponents.
- Combos scale damage: `max(0.55, 1 - 0.09 × (combo - 1))`.
- Hit-stop: punch 3f / kick 4f / special 7f / throw 5f / fireball 4f; KO slow-motion 0.22×.
- Input buffer: presses made up to 6 frames before the fighter can act are stored and fire on the first actionable frame (deterministic, LAN-safe).
- Air special: pressing SP mid-air dives down-forward; landing mid-special extends recovery by 8f.

## Fighting styles (v4.4)
Every fighter has a unique 50-meter STYLE move. Character select and the ladder preview show PWR / SPD / RNG bars derived from this data.

| Fighter | Style | Damage | Startup | Total | Range | Notes |
|---|---|---|---|---|---|---|
| Martial Hero | DASH STRIKE | 17 | 10f | 40f | 90 | Long lunge |
| Martial Hero 2 | RISING UPPERCUT | 16 | 9f | 40f | 80 | Anti-air (170 vertical), big launch |
| Martial Hero 3 | TRIPLE SLASH | 7 × 3 | 8f | 44f | 92 | Three hits, combo scaling applies |
| Fantasy Warrior | SPIN SLASH | 15 | 12f | 42f | 120 | Also hits behind (cross-up guard) |
| Hero Knight | SHIELD BASH | 13 | 11f | 38f | 78 | Armor: absorbs one hit at ×0.35 damage, no interrupt |
| Huntress | SPEAR LUNGE | 15 | 12f | 41f | 150 | Fastest, longest lunge |
| Evil Wizard | FIREBALL | 10 | 16f | 40f | projectile | Speed 430, blockable (1 chip), one active at a time; AI plays zoner

## AI ladder
Each opponent is a finite-state AI with 8 Hz perception and a reaction delay. Difficulty scales reaction time, block/aggression/combo/counter chances, damage and HP.

| Lv | Fighter | HP | Dmg× | Reaction | Block | Aggression |
|---|---|---|---|---|---|---|
| 1 | Raju | 85 | 0.78 | 380 ms | 5% | 30% |
| 2 | Milon | 95 | 0.90 | 340 ms | 10% | 42% |
| 3 | Kalu | 100 | 0.95 | 300 ms | 16% | 48% |
| 4 | Shahin | 100 | 1.00 | 265 ms | 22% | 55% |
| 5 | Rasel | 105 | 1.05 | 230 ms | 28% | 60% |
| 6 | Tanvir | 110 | 1.08 | 185 ms | 40% | 64% |
| 7 | Arif | 112 | 1.08 | 175 ms | 44% | 68% |
| 8 | Tiger Sohel | 116 | 1.12 | 160 ms | 42% | 78% |

## Balance verification (headless simulator, 40 seeded matches per level)
- v4.4 (styles + throws + input buffer): mid-skill proxy win rates L1 100%, L2 98%, L3 80%, L4 65%, L5 28%, L6 40%, L7 33%, L8 20%.
- Button-mashing: 0% from L3 up. Idle player: 0%.
- Easy difficulty: a beginner mashing punch beats L1 100% of the time; the Champion stays hard.
- Scripted mechanic checks cover throw-beats-block, fireball spawn/hit, one-hit armor, throw-ignores-armor, input-buffer timing, triple-slash hit count and air-dive physics; a wizard-vs-MH3 AI match verifies projectile determinism (identical state hashes).

## Netcode
Deterministic lockstep over TCP (port 7777): both peers simulate identically at 60 Hz and exchange only input bitmasks (3-frame input delay). A FNV-1a state hash is compared every 60 frames; tournaments are host-authoritative with double-reported results and replay-on-dispute.
