# Online play: host on your own PC

*How a match with friends works. The netcode underneath (prediction, interpolation, lag compensation, measured numbers) is in [design.md](design.md), "Network test". Why these choices were made is in [decisions.md](decisions.md); status in [roadmap.md](roadmap.md).*

## What the player does

1. One friend picks **Host online game** on the menu. Their game becomes the server and shows a lobby with the addresses friends can use.
2. The others pick **Join online game**. Games on the same network (LAN) show up in a list by themselves; anyone else types the host's address (`203.0.113.7` or `203.0.113.7:47800`).
3. In the lobby everyone picks a team and their pylons. The host picks the match size and presses **Launch**. Empty seats are flown by bots.
4. The match plays as it does offline: map phase first, then the fight. After it, the host starts the next one or takes everyone back to the lobby.

Up to 8 people (4 a team). A team with people on it has its bots follow the first person on it; a team with nobody on it flies a random team plan.

Over the internet the host forwards **UDP port 47800** on their router to their PC (or everyone uses a tool such as a VPN that puts them on one network). Windows asks the host to let the game through the firewall the first time.

## How it works

The host's game runs the only real match. Everyone else's game is a window onto it.

```
 client (OnlineClient + NetClient)          host (OnlineHost beside the real World)
 ---------------------------------          ---------------------------------------
 stick, 60 times a second   ─────────────▶  each remote jet flown by a RemotePilot, one input a tick
 (the last 3 in every packet)               World.Tick at 60 Hz, as offline, with a PoseHistory
                            ◀─────────────  20 times a second, for each client: the Snapshot, plus
 your jet: predicted                          each jet's order and whether a person flies it,
 everyone else: 100 ms behind, smoothed       and the events that client hasn't confirmed
```

- **The same netcode as the in-game network test.** A client is a `NetClient` (prediction of your own jet, interpolation of the others) and the host flies each friend's jet with a `RemotePilot` and rewinds gun rounds through a `PoseHistory`, exactly as `NetSession` and `tools/NetTest` do over simulated links. Online play adds the real network around them: UDP, the lobby, and what a snapshot leaves out.
- **Server-authoritative.** Hits, kills, missiles, fuel and the win all come from the host. A client never decides an outcome.
- **Clocks.** A client starts its tick count at the first snapshot's tick and runs at 60 Hz from there. The host's `RemotePilot` measures the delay from each input's tick to the slot it flies, so whatever offset is left is absorbed there, and the view lag each input carries keeps lag compensation right.
- **Inputs** go out every tick, each packet repeating the two before, so a lost packet is usually covered by the next. The host takes each tick's input once, and only while it can still make its slot, so the repeats never make the link look slower than it is.
- **Events** (kills, launches, hits) carry a number. Each snapshot envelope repeats the ones the client has not confirmed yet, so none are lost and none arrive twice. A kill carries its cause, so the HUD can say what got you.
- **Flares** are not in the snapshot. Each pair released rides on its flare event: the host tick, the flares' age, and each flare's id, position and velocity (about 86 bytes a pair, sent once unless lost). A flare's flight is ballistic and its burn-out a timer, so the client flies the pair with the host's own step (`World.StepFlare`) and has it where the host has it, to the centimetre, and burning out at the same tick. Another jet's flares are flown to the render time (100 ms behind, as that jet is drawn); your own to the host tick your predicted jet stands for, so they leave the jet where you see it. The pair's sound plays when it appears. They are for show: the host decides what every missile chases.
- **Orders** given on the map go to the host the same way, numbered and repeated until confirmed, and the host checks them (only your own jet, or bots on your team). The client shows its order at once and keeps showing it until the host confirms.
- **Dev-menu values** that differ from the code defaults are sent by the host at the start of a match and used by everyone for that match, so prediction flies the host's jet; each client gets its own back afterwards. Camera settings stay local.
- **A friend who drops out** (no packet for 6 s, or they leave) is replaced by a bot in the same jet, and the match goes on.

All of it is plain UDP from `System.Net.Sockets`, with no Godot code and no wall clock (the game passes the time in), so the same host can later run as a headless program. The transport sits behind `ITransport`, so a relay can replace direct UDP without touching the game.

## Where the code is

| File | What |
| --- | --- |
| `sim/net/Transport.cs` | `ITransport`, plain UDP, a lag-and-loss wrapper, and an in-memory network for tests |
| `sim/net/Protocol.cs` | Packet types, limits, and the byte reader and writer |
| `sim/net/Lobby.cs` | A lobby player, and what a LAN search finds |
| `sim/net/MatchSetup.cs` | Builds the same match on host and client from a `MatchStart` |
| `sim/net/OnlineHost.cs` | Lobby, remote pilots, snapshot envelopes, events, orders, drop-outs |
| `sim/net/OnlineClient.cs` | Lobby, then a `NetClient` fed by the packets; events, orders, the dev-menu values |
| `sim/net/LanFinder.cs` | Finds games on the local network by broadcast |
| `sim/net/NetMatch.cs`, `Messages.cs` | The netcode both use: `RemotePilot`, `NetClient`, `PoseHistory`, `Snapshot`, `InputMessage` |
| `game/GameRoot.cs`, `game/Hud.cs` | Host, join and lobby screens; plugging the above into the frame loop |

## Testing it

- `dotnet test tools/SimTests`: `OnlineTests` run a host and clients over the in-memory network, with lag and loss, and check the lobby, that prediction agrees with the host, that every event arrives once, that flares are drawn where the host has them and burn out when it says, that orders apply only to your side, that a dropped player becomes a bot, and real UDP on this PC.
- Two copies on one PC: start one with `-- --host`, the other with `-- --join=127.0.0.1`.
- Fake a bad connection: add `--netlag=100 --netloss=5` (100 ms added to each packet this copy sends, 5% dropped).
- With no one at the keys: `--botseat` lets a bot fly your jet; `--host --autostart=2` launches once two people are in the lobby; `--netstats` prints the round trip, corrections and packet sizes every 5 s; `--quit=60` quits after 60 s of match (or 5 s after it ends). `--headless` works for both copies.

## Known limits

- **The host has no lag** and everyone else has some. On a LAN that is a few milliseconds; over the internet it is a small edge for the host.
- **Snapshots at 4v4 are about 1.4 KB**, near the size of one packet; with many gun rounds in the air they get bigger and travel as two IP fragments, so a loss of either loses the snapshot. Fine on a LAN; if internet play shows it, the snapshot can be packed tighter.
- **The match ends if the host quits.** No host migration.
- No relay yet: over the internet someone has to forward a port.
