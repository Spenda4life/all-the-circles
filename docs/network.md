# Online play: host on your own PC

*How a match with friends works. The netcode underneath (prediction, interpolation, lag compensation, measured numbers) is in [design.md](design.md), "Network test". Why these choices were made is in [decisions.md](decisions.md); status in [roadmap.md](roadmap.md).*

## What the player does

1. One friend picks **Host online game** on the menu. Their game becomes the server and shows a lobby with the addresses friends can use.
2. The others pick **Join online game**. Games on the same network (LAN) show up in a list by themselves; anyone else types the host's address (`203.0.113.7` or `203.0.113.7:47800`).
3. In the lobby everyone picks a team and their pylons. The host picks the match size and presses **Launch**. Empty seats are flown by bots.
4. The match plays as it does offline: map phase first, then the fight. After it, the host starts the next one or takes everyone back to the lobby.

Up to 8 people (4 a team). A team with people on it has its bots follow the first person on it; a team with nobody on it flies a random team plan.

Over the internet the host's lobby offers to open **UDP port 47800** on their router by itself (below); otherwise the host forwards it on their router to their PC by hand (or everyone uses a tool such as a VPN that puts them on one network). The installer adds a firewall rule for the game (UDP in, any network profile); running from source, Windows asks the host the first time.

**Builds.** Friends play from the Windows installer on the GitHub Releases page (README, "Install"). A release is tagged `vX.Y.Z` and the build stamps that version beside the commit (`BuildInfo.Label`, "v0.1.0 (3f2c9a1b7e04)"; "dev build ..." from source); the menu, the join screen and the lobby show it, and the game prints `[build] ...` at start. Everyone must be on the same protocol version to see and join each other; the same release keeps it simple. An installed release asks GitHub's latest release once at start and the menu says when a newer one is out (`sim/UpdateCheck.cs`; dev builds, headless and `--quit` runs and `--noupdatecheck` never ask, and every failure is silent); a host refusing an older protocol says where to get the new version, and because the host writes that text, old clients see it too.

## Opening the port by itself

When you host, the lobby asks: *open UDP port 47800 on your router automatically?* **Open it** asks the router over UPnP to send that one port to this PC, only while you host; **Always open it** does the same and stops asking (stored in the user folder as `open-port.txt`; **Close the port** in the lobby forgets it); **No thanks** leaves it to you. The lobby then shows what the router said:

| Line | Meaning |
| --- | --- |
| Port 47800 is open. Friends on the internet type **203.0.113.7** | Done: that is your public address. |
| Port is open, but the router didn't say your public address | Look it up ("what is my IP") and give it to friends. |
| Your router opened the port, but it sits behind another router | Two routers in a row (a mesh or second router behind the provider's modem). Forward UDP 47800 on the outer one to the inner one too, or put one in bridge or access-point mode. |
| Your provider shares one internet address | Carrier-grade NAT (the router's internet side is in 100.64/10): no port forward reaches you; use a VPN-style tool or ask for a public address. |
| Another device already has the port open | Another PC on the network holds 47800 on the router. |
| Your router said no / No router answered | UPnP is off in the router's settings, or the network has none: forward the port by hand. |

How: Godot's built-in UPnP (miniupnpc) finds the router; `sim/net/PortMap.cs` (engine-free, tested against a fake router) runs one hosting's mapping and `PortMapper` runs every request on one background thread, in order, so the frame loop never waits and a re-host never has its new port closed by the old one's late removal. The mapping has a 10-minute lease renewed every 5 minutes, so a crash leaves the port open for at most 10 minutes; leaving the lobby or quitting removes it (quit waits up to a second for that). A router that only takes permanent mappings gets one, removed on leaving as usual. `--portmap` opens it without asking, `--noportmap` never asks, `--netstats` prints each change.

## How it works

The host's game runs the only real match. Everyone else's game is a window onto it.

```
 client (OnlineClient + NetClient)          host (OnlineHost beside the real World)
 ---------------------------------          ---------------------------------------
 stick, 60 times a second   ─────────────▶  each remote jet flown by a RemotePilot, one input a tick
 (the last 3 in every packet)               World.Tick at 60 Hz, as offline, with a PoseHistory
                            ◀─────────────  20 times a second, for each client, one datagram of at most
 your jet: predicted                          1,200 bytes: its own Snapshot, plus each jet's order and
 everyone else: 100 ms behind, smoothed       whether a person flies it, and the events that client
 gun rounds: made and flown here              hasn't confirmed
```

- **The same netcode as the in-game network test.** A client is a `NetClient` (prediction of your own jet, interpolation of the others) and the host flies each friend's jet with a `RemotePilot` and rewinds gun rounds through a `PoseHistory`, exactly as `NetSession` and `tools/NetTest` do over simulated links. Online play adds the real network around them: UDP, the lobby, and what a snapshot leaves out.
- **Server-authoritative.** Hits, kills, missiles, fuel and the win all come from the host. A client never decides an outcome.
- **Clocks.** A client starts its tick count at the first snapshot's tick and runs at 60 Hz from there. The host's `RemotePilot` measures the delay from each input's tick to the slot it flies, so whatever offset is left is absorbed there, and the view lag each input carries keeps lag compensation right.
- **Inputs** go out every tick, each packet repeating the two before, so a lost packet is usually covered by the next. The host takes each tick's input once, and only while it can still make its slot, so the repeats never make the link look slower than it is.
- **One datagram, never more than 1,200 bytes** (`NetConfig.MaxDatagram`), either way, so no packet is split into IP fragments (losing either fragment loses the packet, and some routers and VPNs drop fragments outright). Each client gets its own snapshot: its jet in full (prediction replays inputs from it), every other jet packed to 55 bytes for drawing and interpolation (position exact, motion and attitude in small steps, the control surfaces and stores, no flight-computer memory), and only its own team's radar blips and orders. Then, while there is room: unconfirmed events (up to 240 bytes; the rest wait for the next envelope), missiles chasing or fired by this client, gun rounds fired since the last snapshot, the other missiles, and repeats of older rounds, each nearest first. What doesn't fit is left out of that snapshot; it never makes a bigger packet. `--netstats` prints the mean and largest envelope and how much was left out.
- **Gun rounds** are not sent as rounds. A round is ballistic, so each snapshot names the rounds fired since the last two snapshots: the shooter, which of its rounds, the tick it fired on, how late in the tick and its spread (5 bytes each). The client makes the round from the shooter's pose at that tick, between the snapshots around it (`World.NewRound`, the host's own arithmetic), and flies it with the host's step (`World.StepRound`) on the clock its shooter is drawn on, as flares are. The host decides every hit; the rounds that hit go in the next snapshots too, so the client stops each one where the host did. A client's round is within half a metre of the host's for 99% of rounds.
- **Events** (kills, launches, hits) carry a number. Each snapshot envelope repeats the ones the client has not confirmed yet, so none are lost and none arrive twice. A kill carries its cause, so the HUD can say what got you.
- **Flares** are not in the snapshot. Each pair released rides on its flare event: the host tick, the flares' age, and each flare's id, position and velocity (about 86 bytes a pair, sent once unless lost). A flare's flight is ballistic and its burn-out a timer, so the client flies the pair with the host's own step (`World.StepFlare`) and has it where the host has it, to the centimetre, and burning out at the same tick. Another jet's flares are flown to the render time (100 ms behind, as that jet is drawn); your own to the host tick your predicted jet stands for, so they leave the jet where you see it. The pair's sound plays when it appears. They are for show: the host decides what every missile chases.
- **Orders** given on the map go to the host the same way, numbered and repeated until confirmed, and the host checks them (only your own jet, or bots on your team). The client shows its order at once and keeps showing it until the host confirms.
- **Dev-menu values** that differ from the code defaults are sent by the host at the start of a match (6 bytes each, so all of them fit the lobby packet) and used by everyone for that match, so prediction flies the host's jet; each client gets its own back afterwards. Camera settings stay local.
- **A friend who drops out** (no packet for 6 s, or they leave) is replaced by a bot in the same jet, and the match goes on. See below: they can come back.

## A friend who drops out

- **The seat key.** Each install makes a random 64-bit token once and keeps it in `user://player-token.txt`; `--token=HEX` uses another, so two copies on one PC each have their own. Every hello carries it (protocol version 6). The host keeps it with the peer and never sends it to anyone. It is not a password: it only says "this is the player who had that seat", among friends.
- **The host keeps the seat.** When a seated player with a token drops out mid-match, a bot flies their jet and the host keeps one record a seat (the token, the lobby player, the jet) until the match ends. Their lobby id is not given to anyone else, and newcomers' full check and team pick count them as still there.
- **Coming back.** A hello whose token matches a record, while that match runs, skips the full check and gets the same lobby player back (id, name, team) on a new peer: the start (with the host's dev-menu values), then snapshots. The bot flies the jet until the player's first input arrives, then the player flies it on from where the bot left it. If the jet was shot down meanwhile, they spectate, as after their own death. Events from before the rejoin are not replayed: they start from the next one. The host says "X is back".
- **The client retries by itself.** After 6 s of silence in a match the client shows "Lost the host, reconnecting… 23 s" over the last picture of the match and says hello four times a second; the host's start begins the match afresh. It gives up with "Lost connection to the host" after 30 s of silence (`NetConfig.RejoinWindow`). A gap shorter than 6 s changes nothing. A client that gets back in touch but is given no seat (the match ended meanwhile, or its token didn't match) goes to the lobby. A restarted game (a crash) rejoins the same way, with the kept token.
- **If the host still holds the old peer** (the player is back on a new address before the host noticed the old one go quiet), a hello with that token gets no answer and creates nothing until the old peer times out (within 6 s); the next hello takes the seat. If the host still hears the player on the same address while the player hears nothing from it, the host gives the seat back as soon as the player's game says hello: a bot flies it until the player's first input.
- **A duplicate token can't rejoin.** A player joining with a token someone in the game already holds is stored with no token: they play, but their seat isn't kept if they drop. Mid-match, a new address with the token of a seated player who is still connected is the case above (ignored until that peer times out), not a duplicate.
- **Everyone is told.** Each client sees a seat change hands between a person and a bot in the snapshots (the "person" flag each jet already carries) and shows "X lost connection" and "X is back"; the host shows its own notices. No packet changed for it.

## Packets the host doesn't trust

With the port forwarded, anything on the internet can send the host bytes, so the host treats every datagram as possibly broken or hostile. One bad packet must never end the match for everyone.

- **Whose a packet is comes from its address, never from what it says.** The transport gives each address a peer number; a packet speaks only for the player who joined from that address. An input always flies the sender's own jet (whatever jet it names), an order is taken only for the sender's own jet or the bots on its team, a hello changes only the sender's own name, team and pylons (and only in the lobby), and a leave removes only the sender. A stranger's input, order or leave does nothing.
- **A broken packet changes nothing.** Every packet is read in full and checked before any of it is used: too short, too long, a count over its limit, an input of the wrong size, a number that isn't finite, a type nobody sends the host: the whole packet is dropped (counted in `OnlineHost.Dropped`). Nothing is allocated from a length or count in a packet without a bound: names and texts are at most 255 bytes, a packet carries at most 3 inputs (`NetConfig.MaxInputsPerPacket`) and 32 orders (`MaxOrdersPerPacket`), a lobby at most 8 players, a snapshot at most 255 jets and 24 events. An input more than 10 s ahead of the host (`MaxInputLead`) could never be flown and is dropped; a peer has at most 64 inputs waiting for the next tick (`MaxArrivedInputs`); an event ack for an event not yet sent is ignored.
- **Nothing throws out of the frame.** Each packet is handled inside a guard: if handling one ever threw it would be dropped and counted (`Faults`) and the host would go on. The tests require that count to stay at zero, so a crash is found, not hidden.
- **Strangers cost little.** An address that hasn't joined is forgotten as soon as its packet is handled (the UDP transport keeps no entry for it). A LAN search gets one short answer (at most 71 bytes, 11 with a short host name); a join when the lobby is full or from another version gets one short refusal (about 20 to 45 bytes); anything else gets nothing. A join while a match runs takes a lobby seat for the next match, like any join (the menu says so): at most 8 people, dropped after 6 s of silence, and its lobby packets leave the match start out. Each `Poll` reads at most 512 datagrams (`MaxPacketsPerPoll`); a flood waits in the socket's buffer, and overflows there, instead of stalling a frame.
- **A client listens only to its host's address** (the UDP transport ignores everything else), and checks what it gets the same way: a broken lobby, start or snapshot is dropped (`OnlineClient.Dropped`), a start whose seats don't fit its match is never taken, an event of a kind it doesn't know breaks the packet, and a snapshot more than 10 s past the newest one (`MaxSnapshotJump`) is dropped so it can't stop the clock. If a client ever falls out of the match it has a seat in (it says hello, or sends inputs for another match), the host sends it the start again and it rejoins.
- **The LAN list** shows only answers that could come from a host (this build's protocol version, at most 8 players, a team size of 1 to 4), names cleaned like player names, at most 32 games. The search goes once a second to the limited broadcast, to loopback and to each network adapter's own broadcast address (a VPN or virtual adapter can take the limited one into the wrong network). A host on another protocol version is not a row (only its version can be read from another build's answer): the join screen adds one line, "A game on your network is on a newer (older) version of the game: everyone plays from the same build", for 3.5 s after it was last heard. `LanFinder.Accept` handles one answer, so `tools/SimTests/LanFinderTests.cs` covers the merge, expiry and sanity cases without a LAN.

Not covered: encryption, accounts, and forged source addresses. Someone who can forge the host's address to a client, or a player's address to the host, can act as them; plain UDP has no defence against that, and a relay (see Known limits) is where one would go.

All of it is plain UDP from `System.Net.Sockets`, with no Godot code and no wall clock (the game passes the time in), so the same host can later run as a headless program. The transport sits behind `ITransport`, so a relay can replace direct UDP without touching the game.

## Where the code is

| File | What |
| --- | --- |
| `sim/net/Transport.cs` | `ITransport`, plain UDP, a lag, loss, duplication and reordering wrapper, and an in-memory network for tests |
| `sim/net/Protocol.cs` | Packet types, limits, and the byte reader and writer |
| `sim/net/Lobby.cs` | A lobby player, and what a LAN search finds |
| `sim/net/MatchSetup.cs` | Builds the same match on host and client from a `MatchStart` |
| `sim/net/OnlineHost.cs` | Lobby, remote pilots, snapshot envelopes, events, orders, drop-outs |
| `sim/net/OnlineClient.cs` | Lobby, then a `NetClient` fed by the packets; events, orders, the dev-menu values |
| `sim/net/LanFinder.cs` | Finds games on the local network by broadcast |
| `sim/net/NetMatch.cs`, `Messages.cs` | The netcode both use: `RemotePilot`, `NetClient` (which also flies the flare pairs it is handed), `PoseHistory`, `Snapshot`, `InputMessage` |
| `sim/net/NetLog.cs` | The lines of the host's and the clients' net logs (#94) |
| `sim/net/PortMap.cs`, `game/UpnpGateway.cs` | Opening the host's port on the router by UPnP: the session and its ordered thread, and Godot's UPnP behind them |
| `game/GameRoot.cs`, `game/Hud.cs` | Host, join and lobby screens; plugging the above into the frame loop |
| `game/PlaytestRecorder.cs` | Writes each hosted match's replay and net log, and a client's net log (#94) |

## Testing it

- `dotnet test tools/SimTests`: `OnlineTests` run a host and clients over the in-memory network, with lag and loss, and check the lobby, that prediction agrees with the host, that every event arrives once, that flares are drawn where the host has them and burn out when it says, that orders apply only to your side, that a dropped player becomes a bot and can take their jet back (a crashed game from a new address, the same client after a 10 s cut both ways or one way, a new address while the host still holds the old peer, a dead jet, a full game, newcomers, forged and duplicate tokens, a cut past the 30 s window), and real UDP on this PC. Every datagram any of them sends is checked against the 1,200-byte budget, and one builds the worst case: 4v4 with eight people, every gun firing and every flare button held, 32 missiles in the air and a backlog of long events. Hostile packets: a seeded fuzz feeds the host and a client tens of thousands of broken packets (random bytes; real packets with bytes flipped, cut short, a length inflated or junk added) before and during a match, from strangers and from a friend who joined, and requires that nothing throws, the match goes on and the honest friend's prediction is as close as on a clean link; forged inputs, orders, hellos and leaves from another address change nothing of the player they name; strangers get one short answer or none and are not remembered; and with 20% of datagrams duplicated and 30% held back up to 150 ms (on top of lag and loss) every event arrives once, every order applies once and prediction stays as close as with lag and loss alone.
- Two copies on one PC: start one with `-- --host`, the other with `-- --join=127.0.0.1`.
- Fake a bad connection: add `--netlag=100 --netloss=5` (100 ms added to each packet this copy sends, 5% dropped).
- With no one at the keys: `--botseat` lets a bot fly your jet; `--host --autostart=2` launches once two people are in the lobby; `--netstats` prints the round trip, corrections and packet sizes every 5 s; `--quit=60` quits after 60 s of match (or 5 s after it ends); `--token=HEX` gives a copy its own seat key, so two copies on one PC can each drop out and rejoin. `--headless` works for both copies. A copy with `--quit` that has been in a match also quits when the match goes away under it (a lagging client's world runs behind the host's, so the host can quit first).
- `tools/smoke-online.sh` does all of this in the real game: builds, then runs headless host and join copies three times (a clean link; `--netlag=100 --netloss=5` on the join copy; a rejoin, killing the join copy mid-match and starting it again with the same `--token`) and checks both quit on time, the host saw `1 remote` in a match, the client reached `InMatch`, and neither printed an error. Exit 0 all pass, 1 a failure (both outputs printed), 2 could not run, 3 only known failures. On Linux it downloads the matching Godot .NET build once into the user cache; elsewhere set `GODOT` (on Windows, in Git Bash, the `_console.exe`).

## Play-test evidence (#94)

The host is authoritative, so its recording is the whole match: it records every match it hosts (`sim/Replay.cs`, as offline), friends' sticks included, and the view delay each remote jet's gun rounds look back by, and the playback keeps the same lag-compensation history, so a hosted match plays back true. The file goes to `user://replays/` when the match ends, is left or the game closes, with the build's git commit and the protocol version in its header, and a hash of the whole state once a second so a playback can say which second it parted at.

The connection figures are split: the host writes beside each replay `<name>.netlog.txt` with, once a second, a line per friend of what it can measure (seconds since it last heard them, new inputs that arrived in time that second, their input delay in ticks, slots it had to stand in for a late input, the last and largest snapshot sent to them, missiles and rounds left out of their snapshots) and a line for itself (dropped and broken packets), and a line with the tick for each join, drop, return, bot takeover and change of the shared tuning. Round trip and corrections are measured only on each client, so each client writes `user://netlogs/<UTC time>-client.netlog.txt`: once a second what `--netstats` prints, and a line when the host goes quiet and when it is back. Every log starts with the build, protocol and tuning fingerprint. The newest 20 of each are kept; `--norecord` or the dev menu's Network test switch turns it all off. Shared dev-menu values are sent and saved as the shortest text that reads back as the same float, so what a client or a playback applies is bit for bit what the host flew.

## Known limits

- **The host has no lag** and everyone else has some. On a LAN that is a few milliseconds; over the internet it is a small edge for the host.
- **In a crowded sky some things are left out.** A 4v4 envelope is about 640 bytes (12 KB/s per friend), 930 with every gun firing and every flare button held, and never over 1,200. With all eight guns firing and eight missiles in the air some repeats and far missiles miss a snapshot, and with 32 missiles and a backlog of events far missiles go missing for as long as that lasts; nearly every round (93% or more for every client, 98% with eight missiles) is still drawn. A far missile left out is not drawn for that snapshot; a round left out of both snapshots it could ride in is never drawn (the host still flies it and decides its hits).
- **The match ends if the host quits.** No host migration.
- **Opening the port trusts the home router** and needs UPnP on it. It opens one router: with two in a row (the owner's TP-Link Deco X60 behind the provider's router, 2026-12-10) the outer one still needs a forward, and the lobby says so. A crash on a router that only takes permanent mappings leaves 47800 open until the next hosting closes it or it is removed in the router's settings. No NAT-PMP or IPv6.
- **A seat key is only as secret as a friend's PC.** Anyone who has a player's token (and the host's address) can take that player's seat after they drop. Among friends that is fine; it is not authentication.
- **Missed events are not replayed** after a rejoin: the kill feed starts again from the rejoin.
- **A join is not a handshake.** A hello from a forged address takes a lobby seat and draws lobby packets (a couple of hundred bytes, four a second) to that address until it times out after 6 s, so the host can be used to send a few KB to someone else. Bounded by the 8 seats; a join cookie would close it.
- No relay yet: over the internet someone has to forward a port.
- **Only the host records the match.** A client's log has its connection figures but no replay; what the client saw (its predicted and interpolated picture) is not recorded.
