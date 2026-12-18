# FLASH WARRIORS — how the LAN system works

Two phones on the same WiFi or hotspot can fight 1v1, or run an 8/16-player
knockout tournament. There is no game server and no internet involved — the
phones talk directly to each other.

## Connection model

- Transport: **TCP, port 7777**, star topology.
- One phone is the **host** (peer 1). Every other phone (guest) connects to
  the host's local IP address.
- The host relays messages between guests, so guest-vs-guest matches work
  even though guests never connect to each other directly.
- Messages are framed as `[type byte][length int32 LE][payload]`: hello,
  welcome, lobby, match start, input, hash, result, bracket, peer-left.

## Lockstep netcode (why both phones stay in sync)

The fighting simulation is **deterministic**: same inputs always produce the
same result (seeded RNG, fixed 60 Hz timestep, frame-based hit-stop and
slow-motion). So the phones never send positions or health — they only
exchange **input bitmasks**:

```
bit 0 Left · 1 Right · 2 Block · 3 Punch · 4 Kick · 5 Special · 6 Jump · 7 Dash
```

1. Each phone simulates the fight locally at 60 fps.
2. Your inputs are applied with a **3-frame input delay** (50 ms), which
   hides small network jitter.
3. Every 60 frames both phones compare an **FNV-1a hash of the full game
   state**. If the hashes ever differ, the game shows a desync warning
   instead of silently drifting apart.

Because only a few bytes per frame cross the network, LAN play stays smooth
even on a weak hotspot.

## Tournament flow

- The host is the **bracket authority**: it seeds the bracket (empty slots
  become AI fighters), starts matches, and validates results.
- AI-vs-AI matches are simulated instantly by the host.
- Human-vs-AI matches run locally on that player's phone.
- Human-vs-human matches run over lockstep; **both** players report the
  result and the host checks they agree (disagreement = replay; an 8-second
  single-report timeout covers a dropped phone).
- If a player disconnects mid-tournament, their match becomes a walkover.

## How to play

1. Both phones join the same WiFi network, or one phone turns on its hotspot
   and the other joins it.
2. Player 1: **LAN / TOURNAMENT → HOST 1v1** (or HOST TOURNAMENT). The game
   shows the host IP.
3. Player 2: **JOIN 1v1** (or JOIN TOURNAMENT), type the host IP, connect.
4. Pick characters as usual — your chosen fighter is shown to your opponent.
5. Host starts the match/tournament.

## Verified behaviour

Two-instance tests (host + guest running the real game code) pass with
**desync = 0** and identical state hashes for 1v1, tournament, and
guest-vs-guest relay matches. A real two-phone test on physical devices is
the remaining field check.
