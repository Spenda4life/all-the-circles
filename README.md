# All the Circles *(codename)*

Online dogfighting on real flight physics, 1v1 to 4v4 elimination or a free-for-all of up to eight, first to 5 kills. Simple controls, a true sim underneath: heat-seeking missiles that run out of energy, flares and hard turns that shake them off, a gun that needs lead. Choose how to close, then fight the merge. SAM sites that come up from the map's edges to its middle are the clock.

- **Vision:** [docs/vision.md](docs/vision.md): the mission, the two bars the game must clear, and the principles
- **Design:** [docs/design.md](docs/design.md): the game as built, with numbers
- **Roadmap:** [docs/roadmap.md](docs/roadmap.md): what's next
- **Goals and decisions:** [GOALS.md](GOALS.md), [docs/decisions.md](docs/decisions.md). Development is agent-driven; agents start from [CLAUDE.md](CLAUDE.md).

The earlier arcade mode (three jets, Missile > Boost > Turn, jet picker) is gone for good; there is one game, on the flight sim.

## Install (Windows)

Download `AllTheCircles-Setup-<version>.exe` from the newest [release](https://github.com/Spenda4life/all-the-circles/releases/latest) and run it. The installer is not code-signed, so Windows SmartScreen may warn: choose **More info > Run anyway**. It adds Start menu and desktop shortcuts, lets the game through the Windows firewall for hosting, and installs over an older version; uninstall from Windows' Apps settings. Everyone in a match plays the same build: the main menu, the join screen and the lobby show it under the title (a build from source says "Dev build", its date and its commit). A host refuses a friend on any other build and both are told who is behind: whoever is behind relaunches through `tools/Play.ps1` (which builds the newest `main`) or installs the newest release, and the game offers a button to the releases page. The host can be the one behind. A host on another build shows in the LAN list greyed out.

**Cutting a release** (owner's PC): from an up-to-date `main` with nothing uncommitted, run `tools\Release.ps1 <x.y.z>` (for example `0.2.0`). It tags the commit `v<x.y.z>`, exports the game with Godot, checks that the exported game hosts a match, builds the installer with Inno Setup and publishes a GitHub Release with it and a list of the changes. `-NoPublish` builds and tests the installer only (`export<x.y.z>\`, no tag kept); `-AnyCommit` releases a commit not on `main`. Needs Godot 4.7.2 .NET, Inno Setup 6 (`winget install JRSoftware.InnoSetup`) and `gh` signed in; the export templates download themselves the first time.

## Play from source (Godot)

1. Install the **.NET build of Godot 4.7** (the download labelled ".NET", not the standard one) and the **.NET 8 SDK** or newer.
2. Open Godot → **Import** → pick `project.godot` in this folder.
3. Press **Play** (F5). Godot builds the C# project, then the game builds its world, jets and HUD from code (`game/GameRoot.cs`). `game/Main.tscn` is a single node; the only other scene is the flight test (`game/flight/`).
4. Pick a match size (teams of 1 to 4, or a **free for all** of 3 to 8 jets, where you come back after getting killed and the first to 5 kills wins) and how good the bots are (**Easy**, **Medium** or **Hard**), and press **Enter**.

### Online with friends
One person picks **Host** at the top of the front page; the others pick **Join**. On the same network the host shows up in a list; over the internet, type the host's address. Once in, everyone picks a team and a jet (rate jet or radius jet), the host picks the mode, the size and the bots' difficulty and presses **FLY**, and bots fill the empty seats. Up to 8 people. With **Free for All** picked there are no teams: everyone in the lobby flies for themselves.

- Over the internet the host's lobby offers to open **UDP port 47800** on the router by itself (UPnP) while hosting, and shows your public address, the one friends type; if the router won't, forward the port to the host's PC by hand. The installer lets the game through the Windows firewall; running from source, Windows asks the first time: allow it.
- No port forwarding (a test): the host picks **No port forwarding? Connect directly** in the lobby and the friend picks it on the join screen; send each other the address your game shows, type the other's, and both press **Connect** within a minute. Some routers don't allow it; then forward the port.
- Two copies on one PC: `godot --path . --windowed -- --host` and `godot --path . --windowed -- --join=127.0.0.1`. The game always opens fullscreen; Godot's own `--windowed` (before the `--`) gives a window instead.
- Keep up to date: an installed copy asks GitHub once at start whether a newer release is out. If so it updates itself: from the front menu it downloads the release, installs it (say Yes when Windows asks) and opens the new version. It never does that over a match or a lobby, and it starts each release by itself only once: after a No, or when you were already playing, the menu keeps a button for it. The "Get the latest release" buttons shown when a host turns away an older copy do the same. Version 0.4.0 needs a click on that button; copies older than 0.4.0 only open the download page. `--noupdatecheck` skips the question.
- Try a bad connection: add `--netlag=100 --netloss=5` (100 ms on each packet this copy sends, 5% lost).
- More: `--port=N`, `--name=NAME`, `--netstats` (round trip, corrections and packet sizes every 5 s), `--botseat` (a bot flies your jet), `--autostart=N` (host launches when N people are in), `--token=HEX` (this copy's seat key for rejoining after a drop, instead of the install's; for two copies on one PC), `--norecord` (no replays or net logs), `--portmap` / `--noportmap` (open the router's port without asking / never ask), `--noupdatecheck` (don't ask GitHub for a newer release). How it works: [docs/network.md](docs/network.md). Smoke test of the real game, host and join headless: `tools/smoke-online.sh` (set `GODOT` to the Godot .NET `_console.exe` on Windows, in Git Bash).
- `--ffa=N` picks a free-for-all of N jets (3 to 8), offline or with `--host`.
- `--airfield` picks attack and defend, offline or with `--host`; with `--shot=DIR` offline it saves pictures of both rounds from menu to results.
- `--seed=N` sets the first match's seed, which also picks its start spot.
- Offline, `--autostart --botseat --quit=60` flies a 4v4 with a bot in your seat and quits after 60 s, writing its replay. `--debrief=FILE` opens a replay's debrief, plays it at 8x and quits when it reaches the end, printing `[debrief] reached the end: ...` and `[debrief] marked N of N events; ...` (with `--quit=S`, exit 1 if it hasn't after S seconds; with `--shot=DIR`, it saves both cameras a third of the way in, or `--shotat=SECONDS` in, following jet `--shotjet=N`). `tools/smoke-debrief.sh` runs both headless. Online, a join copy with `--fetchdebrief` fetches the host's replay at the results screen and plays its debrief the same way (`tools/smoke-online.sh`'s fourth run); `--tuning=FILE` uses shared dev-menu values from a file (the dev menu's export format) for that run only.

**Send feedback.** The Esc menu has a box for a note to the people who make the game (up to 1,000 characters; ready-made ones for a controller). It becomes a GitHub issue, with the build, the screen, the match and the frame rate, which the box shows before you send; no name unless you type one. If it can't be sent, the note is kept. It goes through the relay in [tools/feedback-relay](tools/feedback-relay/README.md). `--feedbackurl=URL` tries another relay.

**Reporting a play-test problem.** Every offline match and every match you host is saved as a replay, with a net log beside it when you host; a friend who joins gets a net log of their own. They are in Godot's user folder (on Windows `%APPDATA%\Godot\app_userdata\All the Circles\`): `replays/` holds `<UTC date-time>-<size>.atcr` and, for hosted matches, `<same name>.netlog.txt`; `netlogs/` holds each client's `<UTC date-time>-client.netlog.txt`. The newest 20 of each are kept. When something felt wrong, open an issue, say roughly when in the match, and attach the files: the host attaches the replay and its net log, a friend attaches their client log. The replay holds the whole match (everyone's sticks, the host's dev-menu values, the build's git commit); an agent checks out that commit and plays it with `BalanceHarness -- replay <file>`. Turn recording off with the dev menu's Network test switch or `--norecord`. A change to a shared dev-menu value mid-match ends that match's replay at the tick before (a playback would part from the match after it).

The Godot.NET.Sdk version in `AllTheCircles.csproj` must match your editor version.

### Flight test
**Flight test** on the Settings page (Esc menu), or `godot --path . -- --flight`: one jet, no combat: the rate jet, or the radius jet with `--radius` or from the pause menu. `--gorge` starts it in the river gorge with the frame rate showing. F1 there has every number of both jets, five pages each, applied as you fly.

**Cockpit voice.** "Altitude", then "Pull up", when the jet's present path ends in the ground and the time to pull out is running out; never for just being low. **Voice warnings** on Settings picks the voice or turns it off.

**Older PCs.** Settings (Esc menu) has one choice, **Graphics: Normal** or **Simple (for older PCs)**, for a PC without a graphics card; the button beside it restarts the game with it. Simple needs OpenGL 3.3 and no Vulkan, and a PC without Vulkan gets it by itself. It looks plainer and plays the same, also online with friends on Normal. `-- --graphics=simple` tries it for one run.

**Jet looks.** `--jetstyle=classic` draws the jets' plain look (lighter on slow machines); `--jetshow --shot=DIR` flies both jets past set cameras and saves a picture of each, then quits; `--vapourclip=DIR` (with `--fixed-fps 25` before the `--`) films a hard turn frame by frame, `--view=chase|close|front|far|above|below`, `--jet=0|1`, `--overpull` for a stall, or with `--launch` two missile launches (views `side`, `under` and `wing` as well) (`--ortho` for plan, side and front views, `--only=TEXT` for just the pictures with that in their name). The two jets come from `game/models/*.jet`, made from STL files by `tools/JetModels/build.py`.

**River clip.** `--riverclip=DIR` flies a jet down the river gorge and saves every frame (`game/flight/RiverClip.cs` lists its options).

| Controller | Keyboard and mouse | |
|---|---|---|
| Right stick | WASD or arrows | Pitch and roll (the pull key and a full stick are caught at Best Rate or Best Radius, whichever speed is nearer, and the throttle is run for you unless the burner is on) |
| LB | Shift | Override (limiter off), held; let go and the pull is caught at Best Radius. Fast, pull past the G limit and trade speed for turn; slow, through about a second of heavy buffet into the stall (stall horn; a wing drops and the nose falls, flying again in about 2 s) |
| Left stick | Mouse | Look around (eases back) |
| RT | Space | Power, then burner (the key is full burner) |
| X (Square) | C | Slow down, held: engine to idle and speed brake out |
| Back, Start | R, Esc | Restart, menu (pauses) |
| L3 (left stick click) | F1 | Sliders |
| D-pad up / right / down | H / I / F3 | Hide help / invert pitch / flight data |
| | V | Centre the view |

### Controls (match)
The flying is the flight test's, plus weapons. These are the defaults. **Keybinds**, on the Esc menu of every screen (also in the middle of an online match) and in Settings, rebinds every one of them, grouped by screen (flying, looking, the fight, spectating, menus, match over, debrief, flight test): two keyboard/mouse slots and one controller slot per action. Click a slot and press the input; Esc cancels, Delete clears the slot, and a capture gives up after 6 s (so a controller alone can always get out). An input moves off any other action read on the same screen, so Space can still be burner in flight and play/pause in the debrief. The same page swaps which stick flies (right by default, look on the other), puts power and burner on RT or LT (that trigger then stops counting as a button: put flares on another button if you move the throttle to LT), turns mouse look off, and has keys for looking (unbound by default). All of it is saved to `keybinds.cfg` in the user folder, on each player's own PC: online, everyone sets their own.

| Keyboard and mouse | Controller | |
|---|---|---|
| WASD or arrows | Right stick | Pitch and roll (asks the flight computer for g and roll rate; it coordinates every turn, so there is no yaw). The pull key and a full stick are the same full pull, caught at the jet's Best Rate or Best Radius, whichever speed is nearer (Rate or Radius under the g; the speed is green in its band). Too fast it pulls harder and slows to it, too slow it eases off to speed up, and the throttle is run for you. The burner stays yours: the pull never lights it or cuts it, so low and fast come off it, or the jet won't slow down. A partial pull leaves the throttle to you |
| Shift | LB | Override (limiter off), held; let go and the pull is caught at Best Radius, so a tap at Best Rate drops you to it. Fast, the pull goes half as far again past the G limit, a harder turn paid for in speed, which strains a missile close behind you more; held, it slowly blacks out the screen, which takes up to 10 s to clear. Below the corner speed the pull goes past the alpha limit: about a second and a half of heavy buffet, then the stall. The stall horn (only with the limiter off) speeds up toward it; then a wing drops, the nose falls and the jet flies again in about 2 s |
| Space | RT | Power, then burner (the key is full burner) |
| C | X (Square) | Slow down, held: the engine goes to idle and the speed brake opens (BRAKE shows by the speed), about 110 to 140 kt off in 5 s. Let go for cruise power |
| Mouse (or look keys) | Left stick | Look around (inverted on both axes by default: mouse up looks down, mouse right looks left; **Settings** sets each axis) |
| Mouse wheel | D-pad up, down | Zoom: move the camera closer or farther (16 to 90 m, 36 to start with; also while spectating). **Settings → Camera distance** is the same number, and it is remembered |
| Left mouse | A | Gun (put the nose on the lead pip) |
| Right mouse | B | Missile, at the enemy you have designated and no other. Keep the nose on them: the red bar under their ring fills from any side, fastest from behind with your nose right on them and their burner lit; it fires once the growl turns to a clear tone, not before. In attack and defend, with the enemy airbase designated, it drops your bomb: fly the bomb mark onto the base and press at DROP |
| E | LT | Flares, held: a pair every 0.1 s in a fan behind the jet, each a burning ball trailing thick white smoke. 120 in the fuselage, about 6 s of holding |
| Tab | RB | Designate the next enemy out by range: missiles lock only that one (white speed ring inside corner brackets; on every enemy a bigger ring is a closer jet; the exact range is read off the TSD's rings; an arrow round the middle points to it when it is off screen or more than 30° off the nose) |
| V | Right stick click | Lock the view on the designated enemy (again: let go). The lock holds through up to 6 s out of sight (behind your tail, off the radar), on its last seen track, marked LOST. Your pitch lines, nose and flight path stay up in the middle, as they look straight ahead |
| M | Y | Enlarge the TSD over most of the screen, or shrink it back |
| F1 | L3 | Dev mode: sliders for missiles, flares, guns and more, and the network test (not during an online match, which flies the host's settings) |
| H | Back | Tips |
| Esc | Start | Menu, on every screen: keybinds, restart, leave, quit (pauses; online the match goes on and your jet flies on as it was: same bank, pull and power). Nothing pressed in the menu reaches the jet |
| F, T (when dead) | A, X | Next plane, ×4 speed |

Flares are yours to fire: hold the flare button once the missile is inside about 1 NM, keep holding until its bar is empty, and turn hard across its path while you do: flying straight, flares do less than half as much, and with the limiter off up to twice as much. Flares are at full strength inside 0.5 NM, half at 1 NM and nothing from 1.5 NM, and every pair in a held burst is stronger than the last, so half your flares, held for about 3.5 seconds, beat almost any missile even flying straight; a hard, well timed pull does it with about 24, and a tap does little. Each missile needs its own burst, unless they come right behind each other, and letting go starts the build-up over. Without a hard turn, two missiles empty the jet. As for the turn: the more g it needs to follow you, the faster its lock goes. Come off the burner, since your heat feeds it. Pulling straight away from it does little. A second of holding is about 20 flares. Shooting: past 4 NM the lock only growls, because a missile from there is easily outrun; full lock takes 3 NM or less, and it builds faster the closer you are.

**High, low or together.** The ground radar looks 10 seconds into a match and every 45 seconds after; the TSD counts down to it and shows its beam go round. Under 5,000 ft it misses you. A jet it sees lights up green as the beam passes. Within about 500 ft of a teammate (IN FORMATION shows) you are one dot to it. An enemy jet's own radar, 8 NM ahead of its nose, can't see through ground, and loses you beyond 2.7 NM when you are under 1,000 ft over it. It is also sharper: it takes about 165 ft (IN TIGHT FORMATION) to be one dot to that, until someone gets within sight, 2 NM.

**On the large TSD** you keep flying. Point at a bandit with the mouse (or the look stick) and press the gun button (left mouse, A) to designate it; Tab or RB still steps through them. The wheel or D-pad up/down zooms. The gun is off while it is open; missiles and flares work. Shot down, M or Y opens it round the jet you are watching.

**Play-testing the network:** F1, the Network test page: set "Simulated network" to 1, pick the delay each way, jitter and loss, close the menu and start a match (on or off applies from the next match; the delay, jitter and loss sliders apply at once). You then fly as an online client would: your jet is predicted, the others are shown a trip plus 100 ms in the past, and hits, kills and missiles come from the server a trip late. An amber line at the bottom of the screen shows the link and the measured round trip while it is on. Set it back to 0 (or "Reset this page") to play locally; the setting is saved with the other sliders.

### The final kill
When a match ends with a jet going down, the last two seconds before it play again in slow motion before the results screen. **Enter** (X on a controller), or a click on the line at the bottom, skips it; online that skips only yours. A match that ends on time goes straight to the results. Its length and speed are in the dev menu (F1, Flight feel).

`godot --path . --fixed-fps 30 -- --killshots=DIR --seed=3 --size=1` flies a bot match at speed and saves its final kill as numbered pictures.

### Debrief
After a match, **D** (or the Debrief button) on the results screen plays it back; **Debrief last match** on the main menu's Esc menu opens the newest replay on disk. It takes a moment to prepare (the match is played through once), then opens on the **follow** view: what that player saw, their own view and HUD at that moment, in a frame beside the controls. A bot has no HUD of its own, so it gets one looking straight ahead with no target picked. You hear what that player heard, too: engine, guns, lock tone, missile warning and the rest (not while paused, nor at 4x and 8x). Once the jet is down you see the spot from outside. **C** switches to **top-down**: every jet with its name and a fading flight path in its team colour, and missiles with their tracks, over the terrain, without clouds. Under each jet's name are its speed (kt), height (ft), g and energy height (**1** or Values switches them off and on). Every event has a mark on the timeline, always shown (guns, missile launches, hits and misses, flares, kills, mid-airs; shape by kind, colour by team; hover to read them, click to go there), and plays as a small animation as the playhead passes it: tracers, flare puffs, a flash for a hit, a mid-air or a kill, and a red X where a jet went down. The list of jets on the left follows the one you click. Under it the followed jet's EM diagram (turn rate against speed: lift limit, g limit, sustained turn, corner, radius lines) has a dot where it is at the playhead and its last 5 s behind it. The event log on the right follows the playhead (the wheel scrolls it); click a line to go there and follow that jet. Backspace or B goes back to where you opened it. It opens with the values, the log and the EM diagram off (1, 2 and 3 switch them on).

In attack and defend round 1's debrief opens by itself between the rounds; **N** (Y on a controller) starts round 2.

**Online, the host drives the debrief and everyone watches.** A friend's game fetches the host's recording as soon as the match ends (the results screen shows the download). When the host opens the debrief, it opens for every friend who has the file, and they see what the host shows: the same moment, speed, camera, jet and switches. Friends have no controls; Backspace stops watching (it opens again when the host next opens it), and when the host closes it, theirs closes too.

| Keyboard and mouse | |
|---|---|
| Space | Play, pause (at the end it starts over) |
| Left, Right | 5 s back, on; or click or drag the timeline |
| [ and ] | Slower, faster: 0.25x to 8x |
| C | Camera: follow a jet, top-down |
| F, Shift+F | Follow the next, previous jet still flying (or click a name in the jet list) |
| Right mouse | Pan (top-down); orbit (follow, once the jet is down) |
| Left mouse drag | Pan (top-down) |
| Wheel | Zoom (top-down about the mouse; follow, once the jet is down) |
| T | Top-down, fitted to everyone again (or the Fit button) |
| 1 2 3 | Values by the jets, event log, EM diagram |

Every control is also a button on screen, and every key here can be rebound (Keybinds, Debrief section). With a controller either stick moves the cursor, A clicks, X plays and pauses, the D-pad jumps 5 s (left, right) and zooms (up, down), and B goes back.

In menus either stick moves the cursor and A clicks. The front page shows how the game works in four small moving pictures (the donuts, one circle or two, missiles, shaking a missile off) over a strip of the main controls, as bound on this copy. On the left is the match, the same on every page: **Local | Host | Join**, the mode (**Dogfight | Attack and Defend | Free for All**), the teams (1v1 to 4v4) or in a free-for-all the jets (3 to 8), the bots' difficulty (Easy, Medium or Hard, remembered between launches), the jet (rate jet or radius jet, each with its outline from above) with its EM diagram (every jet carries four missiles, 120 flares and a gun with unlimited rounds that overheats after 60), and **FLY** (Enter or X). On **Host** and **Join** the moving pictures give way to the online parts: the players and how to invite friends, or the games on your network and the box for a host's address. After joining, the mode, teams and bots are the host's and greyed out. **Settings** and **Quit game** are on the Esc menu (the **Menu** button, top right). **Settings** holds the camera distance, mouse-look sensitivity, music volume (0 is off; music plays on the menus and over the final kill's replay, not in a match), pitch and look inverts (these are saved to `settings.cfg` in the user folder), the flight test, Dev mode (F1), the build and how to play with the controls; Backspace or B goes back to the front page (Enter does nothing there). F1 opens the dev menu from anywhere, as before.

**The Esc menu.** Esc (Start on a controller) opens the same menu over every screen: back, keybinds, restart the match (when there is one; online only the host can, for everyone), the way out of this screen, and quit the game; on the front page also **Settings** and **Debrief last match** (once a match is recorded). Pick with the mouse, the arrows and Enter, or the D-pad or stick and A; Esc, B or Start closes it. Offline it pauses the match, and it holds a debrief you are driving. `tools/smoke-menu.sh` (`--menu-dump`) opens it on every screen and uses it; `--menu-dump=DIR` without `--headless` also saves pictures.

## Repository layout

```
sim/      Pure C# simulation, no engine types (only System.*).
          Fixed 60 Hz tick, jets at 240 Hz. flight/ (FlightBody, fly-by-wire, terrain), World (match), Weapons (missile flight, gun lead),
          Sensors, Pilots (autopilot), Formation (bot wingmen), BotBrain, Definitions (all stats), Replay (recordings), BuildInfo (the commit built from).
          net/ (input and snapshot messages, a simulated link with delay, jitter and loss, a server and predicting, interpolating clients;
          online play over plain UDP: host, client, lobby, LAN search; net log lines).
game/     Godot layer: GameRoot (sim loop, chase camera, controls), flight/ (jet model, world, flight HUD, flight test),
          effects and trails, immediate-mode HUD and menu, sound (Sfx, and Audio/: generated one-shots and cockpit tones, engine-free), input,
          PlaytestRecorder (writes replays and net logs). Conv.cs maps sim axes (+Z forward) to Godot's (-Z forward).
project.godot, AllTheCircles.csproj   Godot project. Directory.Build.targets stamps the git commit, and a release tag's version, into every build. export_presets.cfg: the Windows export.
tools/
  Play.ps1         Desktop launcher: fetch main, build it in .claude/worktrees/play-main, start Godot.
  Release.ps1      Cuts a release: Godot export, smoke test, Inno Setup installer (installer/AllTheCircles.iss), GitHub Release.
  SimTests/        NUnit tests for the sim. Run without Godot.
  BalanceHarness/  Bot-vs-bot matches: pacing, weapons, and the plan-vs-plan strategy matrix.
  StatSheet/       The standard picture of a version: balance and both jets' numbers side by side, and a sheet for each jet.
  NetTest/         Matches through simulated links (0, 100, 150, 250 ms, 2% loss), with and without client prediction: crashes, input delay, corrections, interpolation error, traffic; gun hits with and without lag compensation.
  SoundLab/        Renders the generated sounds (game/Audio) to WAV for listening without the game.
  feedback-relay/  The Cloudflare Worker that turns "Send feedback" notes into GitHub issues, and how to set it up.
  check-sim-purity.sh  Fails if sim/, game/Audio/ or tools/ reference Godot (also run by SimTests).
docs/     Vision (why), design (what), roadmap (when), strategy (plan-vs-plan results), network (online play), decisions.
```

Keeping the sim engine-free means it can be tested and balanced from the command line, and later run on a headless dedicated server.

## Without Godot (needs .NET 8 SDK or newer)

```bash
dotnet test tools/SimTests
```

On a machine with only a newer SDK (e.g. .NET 10), set `DOTNET_ROLL_FORWARD=Major` first.

```bash
dotnet run -c Release --project tools/BalanceHarness -- 40
dotnet run -c Release --project tools/BalanceHarness -- 40 --json after.json            # also write the numbers as JSON
dotnet run -c Release --project tools/BalanceHarness -- --compare before.json after.json  # what moved, as a Markdown table
dotnet run -c Release --project tools/BalanceHarness -- --determinism                   # same seeds twice: identical or exit 1
```

```bash
python3 tools/StatSheet/sheet.py /tmp/sheets "0.9.3=v0.9.3"                  # overview.png is the standard picture; needs Chrome or Chromium, and Pillow
python3 tools/StatSheet/sheet.py /tmp/sheets "0.9.3=v0.9.3" "New jets=."     # two versions: before and after as well
```

The jets are measured on that version's own `sim/`. The balance is not: it comes from `tools/StatSheet/balance.json`, which whoever counts new bot fights updates (500 decided fights each for 1v1 and 2v2).

```bash
dotnet run -c Release --project tools/NetTest -- 10   # matches per link (optional team size after); CRASHES=1 lists crashes
```

```bash
dotnet run -c Release --project tools/BalanceHarness -- replay 4 4
```

The replay check (`tools/BalanceHarness/ReplayCheck.cs`, #65): records seeded bot matches (4 of 4v4 here, team plans varied) as inputs per tick (`sim/Replay.cs`), saves and loads each, plays it back with no bots, and exits 1 unless the state hash matches the recorded match on every tick. Prints each recording's size; `--save DIR` also writes each one as a `.atcr` file.

```bash
git checkout <the commit the file names>   # its header names it; the harness prints it too
dotnet run -c Release --project tools/BalanceHarness -- replay path/to/20261208-201500-2v2.atcr
```

Plays one replay file, such as a play-test's (#94): prints the build that recorded it beside the harness's own (a warning when they differ: playback is same-build only), puts the file's own shared tuning in place, compares the state hash once a second, and lists the match's events (kills, missiles, hits, flares) with their ticks and times. Exit 0 if every checkpoint held, 1 if one differed (it still prints the whole playback), 2 if the file was refused.

```bash
dotnet run -c Release --project tools/BalanceHarness -- replay path/to/20261208-201500-2v2.atcr --debrief
```

Prints the file's debrief (`sim/Debrief.cs`, #136): the event list with gun fire grouped into bursts (rounds, hits, on whom), then each jet's samples, when it went down, its top speed and g, lowest height and highest energy. Another build's file is refused (same build only). Exit codes as above.

```bash
dotnet run -c Release --project tools/BalanceHarness -- plans 50
```

The strategy matrix: every team plan against every other ([docs/strategy.md](docs/strategy.md)).

```bash
dotnet run -c Release --project tools/BalanceHarness -- jets 200 1
```

The jet matrix: harness-only airframe variants (burner, turner, missile carrier and the candidates of #58 and #63, `tools/BalanceHarness/Jets.cs`) against each other, with each one's measured top speed, turn, roll and heat ([docs/strategy.md](docs/strategy.md), #21). A third argument picks some jets: `jets 200 1 Standard,Delta,Delta6g`.

```bash
dotnet run -c Release --project tools/BalanceHarness -- duel 400 Full Classic
```

One 1v1 pairing of bot styles (`tools/BalanceHarness/Duel.cs`), from the normal start and from a neutral pass: every kill sorted by the phase of the match it came in (the first pass, the first turning fight, a stalemate run, the re-entry after it), and how the jets leave the first pass. `DUELTRACE=3,7` prints those seeds second by second (#54).

```bash
dotnet run -c Release --project tools/BalanceHarness -- situations 200
```

Scripted BFM situations (`tools/BalanceHarness/Situations.cs`, #125): starts where the full pull (selling out) or the managed turn should win, each with its reason, flown by bots that differ only in their pull rule (always pull, always manage, situational), then the situational bot against both over the mixed set. Apart from the mixed set, the Energy edge start (#133) puts a fast jet (always the row) against a slow always-pull jet, a table shows each jet's energy height at the start, at the first pass (`sim/FirstPass.cs`, #145) and 5 s after it, with how the pass came (by range or a shot) and its range, and a table counts the energy-fighter windows: how often, and how long, the managing jet is 300 / 600 / 1,000 m of energy height up with the other nose more than 90° off it and no shot near. Last, the two-circle stalemate (#155, `tools/BalanceHarness/Stalemate.cs`): two equal jets 180° apart on one circle at the best sustained turn, how often the tail chase is still locked (no kill, no near shot) at 60 s, 120 s and the end and how much angle either jet gains a turn, then what leaving costs (a 25 s leaver against a stayer that never leaves) for each of nine ways to go, with missiles and guns only. `SITGUNS=1` takes the missiles off (the stalemate section runs both anyway), `SITMIRROR=1` flies each rule against itself (the noise floor; in Energy edge, fast Pull v slow Pull on two sets of seeds), `SITTRACE=3,7` prints those fights second by second (with each jet's energy height and whether it is running out). `SITPROFILE=1` flies only always-pull against always-manage on the four starts and profiles them (#188, `tools/BalanceHarness/SitProfile.cs`): per speed bin (multiples of each jet's own 1 g stall speed at its height, with each bin's m/s at 1 and 5 km and its dynamic pressure), each side's share of time, flown turn rate, energy-height rate and share of the lift-limit rate, winner and loser apart; who got the other's tail first (inside 60° and 45°, 1,200 m, 2 s) and in which bins; the deciding shot's bins, range and time after the first pass; then #188's reading rule over the three manage starts. Its numbers go in `--json` under `situations-profile`.

```bash
dotnet run -c Release --project tools/BalanceHarness -- simrun tools/BalanceHarness/sims/rate-radius-free.json --out docs/sims/rate-radius-free.md
```

The standard sim run (`tools/BalanceHarness/SimRun.cs`, [docs/sim-report.md](docs/sim-report.md)): one JSON spec in three parts (aircraft, strategy, restrictions) fully defines a 1v1 run, and the report is always the same table: wins, kill types, first clean shot, first gun hit, turn flown, first to the six, match length, head-on kills and which circle the fight went into. Reports are kept in `docs/sims/`.

**The balance benchmark** (`tools/BalanceHarness/BalanceRun.cs`, [docs/sim-report.md](docs/sim-report.md#the-balance-benchmark)) is the standard check after a change to the jets, weapons or bots: two rate jets against two radius jets, with 1v1 beside it. It says who wins, who gains position in its own circle, how much energy each jet spends and whether its wins come early or late (about 3 minutes on 4 cores):

```bash
dotnet run -c Release --project tools/BalanceHarness -- balance 1000 --out docs/sims/balance-hard.md
dotnet run -c Release --project tools/BalanceHarness -- balance 300 medium --out docs/sims/balance-medium.md
```

Every `simrun` report comes with the balance picture: who wins unrestricted, two-circle and one-circle fights against the goals in [GOALS.md](GOALS.md), as an `.svg` beside the report and, when Chrome, Chromium or Edge is on the machine, a `.png`. The benchmark before 2026-12-30, 1v1 with restricted circles, is still there as a side check:

```bash
dotnet run -c Release --project tools/BalanceHarness -- simrun tools/BalanceHarness/sims/balance-benchmark.json --out docs/sims/balance-benchmark.md
```

```
dotnet run -c Release --project tools/SoundLab     # WAVs in tools/SoundLab/out
```

Tuning: the jets' numbers live in `sim/flight/JetAero.cs`, the rest in `sim/Definitions.cs`. Change it, rerun the harness with `--json`, and `--compare` the two runs.
