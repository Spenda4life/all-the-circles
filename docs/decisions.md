# Decisions

*Implementation calls made without stopping to ask, and why. Newest first. Direction itself lives in [vision.md](vision.md).*

## 2026-12-07: Online play, hosted on a player's PC

The owner made locally hosted online play the only milestone: one player hosts on their own PC, friends join over the network. The design is in [network.md](network.md).

- **Server-authoritative snapshots, not lockstep.** The physics is float and runs at 240 Hz; lockstep would need bit-identical floats on every PC and would stall everyone on the slowest connection. The host runs the one real `World` and sends state.
- **The host's game is the server (listen server).** No separate program to start. The server code is engine-free (`sim/Net/`), so the same code can run as a headless server on a rented machine later without changes to the game.
- **Plain UDP from `System.Net.Sockets`, not Godot's ENet or high-level multiplayer.** It keeps the server free of Godot (the rule for `sim/`), lets the command-line tests run real host and client code, and avoids a native dependency. Nothing needs reliable ordered delivery: inputs are resent in every packet (last 8 ticks), snapshots replace each other, and events and orders are numbered and repeated until confirmed. It sits behind `ITransport` so a relay (Steam sockets, a relay service) is one new class.
- **Network code lives in `sim/Net/`.** It uses only `System.*` and never touches the wall clock: the caller passes the time in. The match itself stays deterministic and never sees the network.
- **Client prediction for your own jet, interpolation for everything else.** The client keeps a mirror `World`; it never calls `World.Tick`. Your jet is flown locally through the same `FlightBody` and `PlayerPilot`, then reset to the host's state and replayed when a snapshot arrives. Others are drawn 100 ms in the past between snapshots. This lets the HUD, map, sound and camera read the mirror exactly as they read the real world offline, with no changes.
- **Stick values are rounded to 16 bits before the client uses them,** so client and host fly exactly the same input and replays usually agree to the bit.
- **Full physics state for your own jet, a compact state for the others.** The own jet needs every filter inside the fly-by-wire to replay exactly (`FlightBody.Capture`/`Restore`); other jets only need what is drawn. Snapshots are about 1 KB, 30 a second per client.
- **Gun tracers are drawn on each client from a "firing" flag,** not sent round by round (the gun fires dozens a second). Only the host's rounds hit; sparks come from the host's hit events.
- **Online names are global** ("Blue 2", "Red 3", players' own names) because event text is written on the host and read by everyone. Offline keeps "You", "Wing", "Bandit".
- **No pause online.** Esc opens the menu but the match keeps going and your jet flies its map order meanwhile. Fast-forward while spectating is off too.
- **The host's dev-menu changes apply to everyone for the match.** Otherwise a client's prediction would fly a different jet from the host's. Camera settings stay local.
- **LAN games are found by broadcast** (no typing, so a controller can join); internet play is by address and a forwarded UDP port. A relay or rented server is out of scope for now.
- **No lag compensation yet.** The host checks gun hits where jets really are, not where the shooter saw them. On a LAN the difference is a few milliseconds; revisit if internet play shows it matters.
- **A client who drops out is replaced by a bot; the match ends if the host leaves.** Host migration is not worth it for friends' matches.
- **Late joiners wait in the lobby** for the next match instead of spawning mid-fight (elimination has no respawns).
