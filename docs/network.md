# Online play: host on your own PC

*How a match with friends works. Why these choices were made is in [decisions.md](decisions.md). Status is in [roadmap.md](roadmap.md).*

## What the player does

1. One friend picks **Host online game** on the menu. Their game becomes the server and shows a lobby with the addresses friends can use.
2. The others pick **Join online game**. Games on the same network (LAN) show up in a list by themselves; anyone else types the host's address (`203.0.113.7` or `203.0.113.7:47800`).
3. In the lobby everyone picks a team and a loadout. The host picks the match size and presses **Launch**. Empty seats are flown by bots.
4. The match plays as it does offline: map phase first, then the fight. After it, the host starts the next one or goes back to the lobby.

Up to 8 people (4 per team). A team with people in it has its bots follow the first person on it; a team with nobody on it flies a random team plan.

Over the internet the host has to forward **UDP port 47800** on their router to their PC (or everyone uses a LAN tool such as a VPN that puts them on one network). Windows asks the host to let the game through the firewall the first time.

## How it works

The host's game runs the only real simulation. Everyone else's game is a window onto it.

```
 client                                   host (server)
 ------                                   -------------
 stick, 60 times a second  ─────────────▶  queued, one per tick, into that player's PlayerPilot
 (last 8 ticks in every packet)            World.Tick at 60 Hz, as offline
                           ◀─────────────  snapshot, 30 times a second, for each client:
 your jet: predicted                         every jet, missile and flare, your own jet's full
 everyone else: 100 ms behind, smoothed      physics state, radar blips, new events
```

- **Server-authoritative.** Hits, kills, missiles, flares, fuel and the win all come from the host. A client never decides an outcome.
- **Your own jet is predicted.** The client flies its own copy of your jet through the same `FlightBody` with the same stick, so the controls answer at once. Each snapshot says which of your ticks the host has used; the client resets your jet to the host's state for that tick and flies the newer ticks again. Usually nothing changes, because the physics is the same code; a small error is blended out over about 0.15 s instead of jumping.
- **Everyone else is interpolated.** Other jets, missiles and flares are drawn 100 ms in the past, between two snapshots, so they move smoothly even when packets arrive unevenly.
- **Gun tracers are drawn on each machine.** The snapshot says which jets are firing; each client draws their rounds itself. Only the host's rounds can hit.
- **Events** (kills, launches, hits, flares) carry a number. Each snapshot repeats the ones the client has not confirmed yet, so none are lost.
- **Orders** given on the map go to the host the same way and the host checks them (only your own jet, or bots on your team).
- **Dev-menu values** that differ from the code defaults are sent by the host at the start of a match and used by everyone for that match, then each client gets its own back.

All of it is plain UDP from `System.Net.Sockets`, with no Godot code, so the same server can later run as a headless program on a rented machine. The transport sits behind `ITransport`, so a relay can replace direct UDP without touching the game.

## Where the code is

| File | What |
| --- | --- |
| `sim/Net/Transport.cs` | `ITransport`, plain UDP, a lag-and-loss wrapper, and an in-memory network for tests |
| `sim/Net/Protocol.cs` | Packet types and the byte reader and writer |
| `sim/Net/Lobby.cs` | A lobby player, and what a LAN search finds |
| `sim/Net/MatchSetup.cs` | Builds the same match on host and client from a `MatchStart` |
| `sim/Net/NetServer.cs` | Lobby, input queues, snapshots, events, orders, drop-outs |
| `sim/Net/NetClient.cs` | Lobby, prediction and replay, interpolation, tracers |
| `sim/Net/LanFinder.cs` | Finds games on the local network by broadcast |
| `game/GameRoot.cs`, `game/Hud.cs` | Host, join and lobby screens; plugging the above into the frame loop |

## Testing it

- `dotnet test tools/SimTests`: the netcode tests run a host and clients over the in-memory network with lag and packet loss and check that prediction agrees with the host, events arrive, orders apply and a player who drops out is replaced by a bot.
- Two copies on one PC: start one with `-- --host`, the other with `-- --join=127.0.0.1`.
- Fake a bad connection: add `--netlag=100 --netloss=5` (100 ms added to each packet this copy sends, 5% dropped).
- Without anyone at the keyboard: `--botseat` lets a bot fly your jet; `--host --autostart=2` launches once two people are in the lobby; `--netstats` prints ping, corrections and packet sizes; `--quit=60` quits after 60 s of match (or 5 s after it ends); `--shot=<folder>` on a client saves the lobby and three moments of the match.

## Known limits

- **The host has no lag** and everyone else has some. On a LAN that is a few milliseconds and doesn't matter; over the internet it is a small edge for the host.
- **Guns and lag:** other jets are drawn about 100 ms plus half your ping in the past, so over the internet you need slightly more lead than the pipper shows. The host doesn't rewind time to check hits (lag compensation); that is a follow-up if it matters in play.
- **The match ends if the host quits.** A client who drops out is replaced by a bot.
- No relay yet: over the internet someone has to forward a port.
