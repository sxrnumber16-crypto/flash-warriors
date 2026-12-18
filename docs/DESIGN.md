# FLASH WARRIORS — design & balance notes

## Core loop
1v1 arena duels, first to 2 rounds, 60-second rounds. Win arcade fights to unlock stronger opponents; practice endlessly; or fight friends over LAN in 1v1 and 8/16-player knockout tournaments.

## Frame data (60 fps simulation)
| Move | Damage | Startup | Active | Recovery | Range | Notes |
|---|---|---|---|---|---|---|
| Punch | 6 | 6f | 4f | 12f | 84 | Fast, +7 meter on hit |
| Kick | 11 | 13f | 5f | 20f | 98 | Launches, +10 meter |
| Special (Dash Strike) | 17 | 10f | 6f | 24f | 90 | Costs 50 meter, lunges forward |

- Blocking: 1 chip damage, and the blocked move's total duration grows by +6f for the rest of the match — an anti-mash mechanic that makes spamming one button lose.
- Combos scale damage: `max(0.55, 1 - 0.09 × (combo - 1))`.
- Hit-stop: punch 3f / kick 4f / special 7f; KO slow-motion 0.22×.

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
- Mid-skill proxy win rates: L1 100%, L2 85%, L3 75%, L4 53%, L5 28%, L6 18%, L7 18%, L8 20%.
- Button-mashing: 0% from L3 up. Idle player: 0%.
- Easy difficulty: a beginner mashing punch beats L1 100% of the time; the Champion stays hard.

## Netcode
Deterministic lockstep over TCP (port 7777): both peers simulate identically at 60 Hz and exchange only input bitmasks (3-frame input delay). A FNV-1a state hash is compared every 60 frames; tournaments are host-authoritative with double-reported results and replay-on-dispute.
