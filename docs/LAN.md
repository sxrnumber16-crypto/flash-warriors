# FLASH WARRIORS — how the LAN system works

Two phones on the same WiFi or hotspot can fight 1v1, or run an 8/16-player
knockout tournament. There is no game server and no internet involved — the
phones talk directly to each other. **No IP addresses to type**: the host is
found automatically.

## How to play

1. Player 1 turns on their phone **hotspot**, then in the game:
   **LAN / TOURNAMENT → HOST 1v1** (or **HOST TOURNAMENT**).
2. Player 2 joins that hotspot's Wi-Fi, then in the game:
   **JOIN GAME** (or **JOIN TOURNAMENT**). The host's name appears in the
   list — tap **JOIN** beside it.
3. Both players press **READY**. A 3-second countdown runs, then the match
   starts. (Tournament: the host presses **START TOURNAMENT**; the same
   countdown runs for everyone.)
4. After a 1v1 match, **REMATCH** puts both players back in the lobby with
   READY already pressed — the countdown starts as soon as both are ready.

An **ENTER IP MANUALLY** fallback stays on the join screen for unusual
networks, but the normal flow never needs it.

## Discovery (how JOIN finds the host)

- The host broadcasts a small UDP beacon (`FW1|name|char|7777`) on port
  7778 every 800 ms, and answers TCP discovery probes on the game port.
- The joining phone listens for beacons **and** scans its local subnet with
  TCP probes — the hotspot gateway (`.1`) first, then the rest of the /24 —
  repeating every 4 seconds. Hosts found either way appear in the list.
- The scan path is what guarantees discovery on phone hotspots, where UDP
  broadcast can be filtered: the host phone *is* the gateway, so it is the
  first address probed.

## Connection model

- Transport: **TCP, port 7777**, star topology.
- One phone is the **host** (peer 1). Every other phone (guest) connects to
  the host.
- The host relays messages between guests, so guest-vs-guest matches work
  even though guests never connect to each other directly.
- Messages are framed as `[type byte][length int32 LE][payload]`: hello,
  welcome, lobby, ready, countdown, match start, input, hash, result,
  bracket, peer-left — plus discovery probe/reply (types 200/201), which
  never create a peer.

## Ready + countdown

- Each player toggles **READY** in the lobby; the host tracks ready state
  and broadcasts it, so both phones show the same ticks.
- 1v1: when both are ready, the host broadcasts a 3-second countdown. If
  someone un-readies (or disconnects) during the countdown, it cancels.
- Tournament: guests can ready up in the lobby, but the host may start with
  at least one guest joined; the countdown is broadcast to everyone.

## Lockstep netcode (why both phones stay in sync)

The fighting simulation is **deterministic**: same inputs always produce the
same result (seeded RNG, fixed 60 Hz timestep, frame-based hit-stop and
slow-motion). So the phones never send positions or health — they only
exchange **input bitmasks**:

```
bit 0 Left · 1 Right · 2 Block · 3 Punch · 4 Kick · 5 Special · 6 Jump · 7 Dash · 8 Throw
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

## Verified behaviour

Two-instance tests (host + guest running the real game code) pass with
**desync = 0** and identical state hashes for 1v1, tournament, and
guest-vs-guest relay matches. The discovery test joins through the subnet
scan + probe path with no IP typed. A real two-phone test on physical
devices (one hotspot, one Wi-Fi join) is the remaining field check.
