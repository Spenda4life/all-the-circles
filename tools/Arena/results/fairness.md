# Fair play: what the newest bot sees, knows and does that a person can't

Asked by Michael, 2026-12-30: do the better bots win gun kills by aim no person has, or by position? Bot: generation 15,
`P12@tools/Arena/tuned/G15.txt`, with the one-bullet gun, the 2 NM awareness rule and the auto aim. Bot files are in `tools/Arena/gens/P12/`.

**Answer: position first against the older bot, and no superhuman aim.** Against Gen1, G15 is offensive 6 to 22% of the time and defensive 0 to 1%, and 70% of its gun kills come from behind or from the side.
Its aim is good, but the HUD gives a player the same exact lead, and it still wins 98.7 ±1.1 of 100 against Gen1 when it has to judge that lead by eye. Between two G15 position cancels out: 62% of the gun kills
are head-on passes, and there aim decides (35.8 ±2.2 of 100 with the lead judged by eye).

**It does have things a player can't have.** Six items fail clearly, three slightly. Taking all of them away costs 2.1 ±2.3 of 100 when the collision dodge is left as it is. What that leaves unsolved is collisions:

| Fair set | Wins of 100 v unchanged G15 | Collisions per 100 v itself (limit 5) | Ready? |
|---|---|---|---|
| All but the delay and the stick limit | 48.1 ±2.2 (1,800) | 2.4 | **Yes** |
| All but the delay | 49.7 ±3.2 (900) | 5.1 | On the limit |
| All | 52.0 ±2.2 (1,800), helped by the game of chicken | 32.4 | **No** |
| All, dodge still exact (not quite fair) | 47.9 ±2.3 (1,800) | 10.4 | **No** |
| All, dodges for 22 m and 0.1 s early | 41.0 ±3.4 (900) | 10.0 | **No** |
| Delay only, dodge still exact (not quite fair) | 48.8 ±2.0 (1,800) | 4.4 | Yes, if an exact dodge is accepted |
| Unchanged G15 | 50 | 4.2 | |

So the delay needs a dodge evolved for it before it can go in; the stick limit alone also breaks the limit (7.8).

## Pass or fail

A fail is something the bot has and a player can't. Its switch is in `Eyes.cs` (class `Cfg`), off by default. Cost: points lost of the 50 an equal bot wins.

| Item | Where | Verdict | Switch | Cost |
|---|---|---|---|---|
| Gun lead | `BotBrain.cs` `Lead`; `game/HudView.cs:58` | **Pass.** The bot's lead is `Gunnery.Aim`, the one the HUD pip is drawn from (1,800 m, 40 deg off the nose). | none needed | 14.2 if it had to judge the lead by eye |
| Holding the nose on it | `BotBrain.cs:831` | **Pass.** Its aim wanders by up to 0.5 deg; it hits with 12 of 100 rounds, Gen1 with 11. | `Level.Wobble` | 5.6 at 1.5 deg |
| Auto aim | `sim/World.cs:542`, `:569`; `sim/Definitions.cs:142-151`; `game/Hud.cs:953` | **Pass.** One code for every jet: no test for bot, player or level. The bot reads neither the lock nor its target; a player sees both as brackets round the pip. | `AimHelpOff=1` | 0.2 |
| Reaction time, exact enemy motion | `Foresight.cs:96`, `:230`; `BotBrain.cs:326` | **Fail.** It has the enemy's exact motion this very tick. It plans anew every 0.16 to 0.21 s, but nothing is late. | `EyesDelay=0.25` | 1.2 with the dodge exact (inside the error) |
| Stick speed | `Autopilot.cs:123`, `:147` | **Fail.** The stick can cross from stop to stop in one tick, 5.8 times a minute. | `HandSpeed=8,HandHold=0.1` | none measured |
| Missiles before the tone | `BotBrain.cs:625`; `sim/World.cs:237` | **Pass** for firing on the growl: the rule is any lock above 0, the same for a player, who sees the same lock as a bar (`game/Hud.cs:934`). | none needed | |
| Whether that missile can get there | `BotBrain.cs:625`; `sim/World.cs:372` | **Fail.** `LockInRange` is worked out for the bot; nothing in `game/` shows it. | `ShotHidden=1` | none measured |
| Thinking before a missile | `BotBrain.cs:627` | **Fail, small.** `MissileThink` 0.5 is a real wait of 0.1 to 0.5 s from the moment the shot is good, but a quick second missile skips it. | `ShotLate=0.25` | none measured |
| Enemies out of sight | `BotBrain.cs:941`, `:863` | **Fail, small.** A lost enemy is followed where it really is for up to 8 s; 0.24% of the time. | `EyesContact=1` | none measured |
| Enemy missiles and flares counted | `Matchup.cs:38`, `BotBrain.cs:314`, `:521` | **Fail.** It knows how many missiles are left, and counts every flare it has burned. | `StoresSecret=1` | 0.5 |
| Blackout | `BotBrain.cs:283`, `:812` | **Fail, small.** It keeps count of its own blackout and is stopped by it, but sees as well as ever while its sight is going. | `DarkPays=1` | 1.6 |
| Flying past the g limiter | `BotBrain.cs:264-279` | **Pass.** A player has the same button and pays the same blackout. | see `noover` below | 20.7 if it never could |
| Ground behind a ridge | `Autopilot.cs`, `GroundWatch.cs`, `Foresight.cs` (`Eyes.Ground`) | **Fail.** It knows the height of ground it can't see. | `GroundHidden=1` | 1.9 |
| Enemy health, in teams | `Team.cs:133` | **Fail**, team fights only: no HUD shows it. | `TeamHurt=1` | none measured (2v2 50.3 ±2.8, 4v4 50.5 ±5.3) |
| Missile bars | `BotBrain.cs:446`, `:482` | **Pass.** Lock and time of an incoming missile are bars on the HUD (`game/Hud.cs:1025`); the bot reads them exactly. | `BarBlur=0.25` | none measured |

"None measured" means the change was inside the error in 1,800 fights (900 for `ShotHidden` and `BarBlur` alone; `ShotLate` alone only on G14, 900).
Not found anywhere: a read of the enemy's stick, throttle or plan, of its lock on others, or a button a player hasn't got.

## Aim or position

`Arena advantage`, 75 seeds (150 fights) a pairing. Behind: the two point within 60 deg of the same way. Head-on: within 60 deg of opposite. Side: the rest.
Offensive: within 3 km, in the cone 60 deg round their tail with the nose within 60 deg of them.

| Fight | Behind | Head-on | Side | Offensive : defensive, % of the time within 3 km |
|---|---|---|---|---|
| G15 v Gen1, rate v rate | 107 | 3 | 38 | 22 : 0 |
| G15 v Gen1, radius v radius | 33 | 41 | 65 | 15 : 0 |
| G15 v Gen1, unlike jets | 11 | 82 | 44 | 6 : 1 |
| **G15 v Gen1, all** | **151 (36%)** | **126 (30%)** | **147 (35%)** | |
| G15 v itself, rate v rate | 39 | 11 | 10 | 7 : 7 |
| G15 v itself, radius v radius | 3 | 46 | 3 | 2 : 2 |
| G15 v itself, unlike jets | 0 | 43 | 5 | 0 : 0 |
| **G15 v itself, all (one side)** | **42 (26%)** | **100 (62%)** | **18 (11%)** | |

Hits of 100 rounds: G15 v itself 12.5, v Gen1 15.5, Gen1 v itself 10.6. Nose off the exact lead when firing: 1.18, 1.62 and 1.73 deg (`Arena fair`, 300 fights each).
The auto aim is locked 1% on average while it fires at itself and 5% at Gen1, so it hardly matters between bots.

G15 against Gen1 with its aim or its unfair knowledge taken away:

| Version | Wins of 100 | Fights | RR | XX | RX | XR | Collisions per 100 | Ground | Gun kills | Missile kills | Off:def % |
|---|---|---|---|---|---|---|---|---|---|---|---|
| G15 | **99.8 ±0.4** | 450 | 100 ±0 | 100 ±0 | 99 ±3 | 100 ±0 | 0.0 | 0:0 | 420:1 | 29:0 | 12:1 |
| Lead by eye | **98.7 ±1.1** | 450 | 100 ±0 | 99 ±1 | 95 ±5 | 99 ±3 | 0.0 | 0:0 | 415:3 | 28:2 | 14:1 |
| All fair | **100.0 ±0.0** | 450 | 100 ±0 | 100 ±0 | 100 ±0 | 100 ±0 | 0.4 | 0:0 | 430:0 | 18:0 | 26:0 |
| All fair and lead by eye | **97.8 ±1.3** | 450 | 100 ±0 | 99 ±1 | 96 ±4 | 92 ±6 | 0.2 | 0:0 | 415:5 | 23:1 | 23:0 |
| Aim wanders 1.5 deg | **99.1 ±0.9** | 450 | 100 ±0 | 100 ±0 | 96 ±4 | 99 ±3 | 0.0 | 1:0 | 420:3 | 26:0 | 13:1 |

## Each fair version against the unchanged G15

RR rate v rate, XX radius v radius, RX its rate jet v a radius jet, XR the other way. RX and XR are not 50 for equal bots: the unchanged bot wins about 38 in RX and 62 in XR.
Pairs a:b are the changed bot's, then the other's. Ground: jets lost to it.
Seeds 5,800,000 and 5,900,000 (150 each, pooled); the two rows with "dodge exact" for delay and all: 6,200,000 and 6,300,000.
Contact uses the game's own rule (`Aircraft.KnownContacts`: 2 NM in the open, radar) and the ground radar's sweep.

| Version | Wins of 100 | Fights | RR | XX | RX | XR | Collisions per 100 | Ground | Gun kills | Missile kills | Off:def % |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Gun lead judged by eye, dodge exact | **35.8 ±2.2** | 1800 | 39 ±4 | 41 ±4 | 14 ±4 | 42 ±6 | 2.5 | 8:11 | 393:907 | 231:204 | 5:5 |
| Own auto aim off | **49.8 ±0.2** | 1800 | 49 ±4 | 50 ±4 | 38 ±6 | 62 ±6 | 3.3 | 11:11 | 639:656 | 215:207 | 5:4 |
| 0.25 s delay, carried on | **52.1 ±2.2** | 1800 | 49 ±4 | 57 ±4 | 46 ±6 | 55 ±6 | 10.7 | 5:9 | 588:604 | 228:169 | 5:6 |
| The same, dodge exact | **48.8 ±2.0** | 1800 | 47 ±4 | 48 ±4 | 36 ±5 | 66 ±5 | 3.2 | 6:16 | 614:664 | 217:226 | 5:5 |
| Stick 8 half throws/s, buttons held 0.1 s | **50.6 ±2.1** | 1800 | 50 ±4 | 47 ±4 | 42 ±6 | 67 ±5 | 2.7 | 8:5 | 689:612 | 188:250 | 5:5 |
| Early missiles as a player could | **51.4 ±1.8** | 1800 | 55 ±4 | 50 ±4 | 38 ±5 | 61 ±6 | 2.6 | 8:6 | 710:624 | 188:216 | 6:5 |
| Contact | **50.2 ±0.7** | 1800 | 50 ±4 | 50 ±4 | 39 ±6 | 63 ±5 | 3.2 | 11:11 | 657:661 | 205:196 | 4:4 |
| Blackout paid | **48.4 ±1.5** | 1800 | 50 ±4 | 51 ±4 | 36 ±5 | 53 ±6 | 3.2 | 11:10 | 627:681 | 204:209 | 4:4 |
| Never past the limiter | **29.3 ±1.9** | 1800 | 30 ±4 | 18 ±3 | 36 ±5 | 46 ±6 | 3.0 | 7:7 | 301:1001 | 191:240 | 4:8 |
| Hidden ground | **48.1 ±1.9** | 1800 | 48 ±4 | 48 ±4 | 36 ±5 | 60 ±6 | 2.8 | 11:9 | 634:675 | 207:216 | 5:4 |
| Missiles and flares not counted | **49.5 ±0.4** | 1800 | 50 ±4 | 50 ±4 | 37 ±5 | 61 ±6 | 3.2 | 11:10 | 647:662 | 204:206 | 4:4 |
| Aim wanders 1.5 instead of 0.5 deg | **44.4 ±2.2** | 1800 | 53 ±4 | 42 ±4 | 25 ±5 | 51 ±6 | 2.7 | 7:3 | 567:770 | 203:202 | 5:5 |
| **All fair together** | **52.0 ±2.2** | 1800 | 56 ±4 | 51 ±4 | 42 ±6 | 56 ±6 | 12.2 | 7:15 | 609:574 | 161:213 | 5:4 |
| **All fair together, dodge exact** | **47.9 ±2.3** | 1800 | 56 ±4 | 41 ±4 | 38 ±5 | 56 ±6 | 3.9 | 6:7 | 636:685 | 178:216 | 6:4 |

"Dodge exact" (`EyesDodge=0`): only the collision dodge still has the enemy's exact motion. It is not fair, but it takes away the game of chicken described below, so
**the cost of a fair rule is read from that row**, not from the one above it.

One pass of 900 fights only (seeds 5,800,000):

| Version | Wins of 100 | Fights | RR | XX | RX | XR | Collisions per 100 | Ground | Gun kills | Missile kills | Off:def % |
|---|---|---|---|---|---|---|---|---|---|---|---|
| All, and lead by eye with the dodge delayed only | **36.6 ±3.1** | 900 | 43 ±6 | 40 ±6 | 21 ±6 | 33 ±8 | 7.3 | 0:1 | 201:427 | 105:98 | 5:5 |
| All, and everything by eye but the pip | **59.7 ±3.2** | 900 | 57 ±6 | 59 ±6 | 60 ±8 | 66 ±8 | 9.7 | 3:3 | 385:225 | 78:119 | 5:4 |
| Everything by eye but the pip | **66.9 ±3.0** | 900 | 63 ±6 | 68 ±5 | 65 ±8 | 75 ±7 | 10.8 | 2:3 | 446:171 | 72:111 | 5:5 |
| Stick 4 half throws/s, buttons held 0.2 s | **50.4 ±3.1** | 900 | 50 ±6 | 44 ±6 | 47 ±8 | 67 ±8 | 4.0 | 2:4 | 348:293 | 83:134 | 5:5 |
| Missile bars misread by up to 25% | **49.6 ±2.6** | 900 | 50 ±6 | 47 ±6 | 36 ±8 | 67 ±8 | 2.8 | 5:5 | 329:327 | 99:109 | 5:5 |
| Plans every 0.3 s | **49.8 ±3.1** | 900 | 50 ±6 | 46 ±6 | 35 ±8 | 72 ±7 | 2.2 | 3:3 | 332:339 | 99:103 | 4:5 |
| 0.25 s delay, not carried on | **46.2 ±3.2** | 900 | 42 ±6 | 44 ±6 | 55 ±8 | 49 ±8 | 14.6 | 4:5 | 210:327 | 111:109 | 6:4 |
| Missile reach not known (alone) | **50.9 ±1.7** | 900 | 52 ±6 | 50 ±6 | 38 ±8 | 62 ±8 | 3.0 | 2:8 | 331:319 | 105:106 | 5:5 |
| Dodge inside the limiter | **48.0 ±2.5** | 900 | 48 ±6 | 48 ±6 | 34 ±8 | 63 ±8 | 3.2 | 3:3 | 303:342 | 107:112 | 5:5 |

## Collisions against itself

The campaign's limit is 5 of 100 fights. 900 fights each, seeds 6,400,000.

| Version | Wins of 100 | Fights | RR | XX | RX | XR | Collisions per 100 | Ground | Gun kills | Missile kills | Off:def % |
|---|---|---|---|---|---|---|---|---|---|---|---|
| G15 | **50.0 ±0.0** | 900 | 50 ±6 | 50 ±6 | 33 ±8 | 67 ±8 | 4.2 | 4:4 | 314:314 | 112:112 | 5:5 |
| 0.25 s delay | **50.0 ±0.0** | 900 | 50 ±6 | 50 ±6 | 44 ±8 | 56 ±8 | 31.6 | 1:1 | 223:223 | 84:84 | 5:5 |
| 0.25 s delay, dodge exact | **50.0 ±0.0** | 900 | 50 ±6 | 50 ±6 | 37 ±8 | 63 ±8 | 4.4 | 2:2 | 328:328 | 97:97 | 5:5 |
| All fair | **50.0 ±0.0** | 900 | 50 ±6 | 50 ±6 | 55 ±8 | 45 ±8 | 32.4 | 5:5 | 226:226 | 72:72 | 5:5 |
| All fair, dodge exact | **50.0 ±0.0** | 900 | 50 ±6 | 50 ±6 | 43 ±8 | 57 ±8 | 10.4 | 6:6 | 310:310 | 88:88 | 4:4 |
| All fair, dodges for 22 m and 0.1 s early | **50.0 ±0.0** | 900 | 50 ±6 | 50 ±6 | 43 ±8 | 57 ±8 | 10.0 | 6:6 | 325:325 | 71:71 | 4:4 |
| All fair, dodges 0.25 s early | **50.0 ±0.0** | 900 | 50 ±6 | 50 ±6 | 47 ±8 | 53 ±8 | 14.4 | 3:3 | 295:295 | 90:90 | 5:5 |
| Stick limit | **50.0 ±0.0** | 900 | 50 ±6 | 50 ±6 | 43 ±8 | 57 ±8 | 7.8 | 5:5 | 301:301 | 110:110 | 4:4 |
| All but the delay | **50.0 ±0.0** | 900 | 50 ±6 | 50 ±6 | 53 ±8 | 47 ±8 | 5.1 | 4:4 | 334:334 | 91:91 | 4:4 |
| All but the delay and the stick limit | **50.0 ±0.0** | 900 | 50 ±6 | 50 ±6 | 42 ±8 | 58 ±8 | 2.4 | 4:4 | 341:341 | 97:97 | 5:5 |

Two that dodge earlier or wider, and the sets without the delay (the first of them 1,800 fights, seeds 6,800,000 and 6,900,000), against the unchanged G15 (900 fights, seeds 6,500,000 and 6,800,000):

| Version | Wins of 100 | Fights | RR | XX | RX | XR | Collisions per 100 | Ground | Gun kills | Missile kills | Off:def % |
|---|---|---|---|---|---|---|---|---|---|---|---|
| All fair, dodges for 22 m and 0.1 s early | **41.0 ±3.4** | 900 | 52 ±6 | 44 ±6 | 19 ±6 | 34 ±8 | 3.4 | 6:7 | 242:446 | 100:66 | 5:5 |
| All fair, dodges 0.25 s early | **42.9 ±3.2** | 900 | 51 ±6 | 49 ±6 | 25 ±7 | 33 ±8 | 3.7 | 7:3 | 247:419 | 114:76 | 5:5 |
| All but the delay | **49.7 ±3.2** | 900 | 56 ±6 | 43 ±6 | 47 ±8 | 55 ±8 | 4.1 | 5:4 | 337:315 | 82:121 | 5:4 |
| All but the delay and the stick limit | **48.1 ±2.2** | 1800 | 53 ±4 | 50 ±4 | 32 ±5 | 52 ±6 | 3.1 | 10:14 | 622:641 | 201:257 | 5:4 |

## Teams

Seeds 6,700,000, 6,710,000 and 6,720,000. All fair in teams gains by the same game of chicken: 15 collisions per 100 fights.

| Version | Wins of 100 | Fights | RR | XX | RX | XR | Collisions per 100 | Ground | Gun kills | Missile kills | Off:def % |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 2v2, enemy health not known | **50.3 ±2.8** | 600 | - | - | - | - | 1.5 | 1:4 | 586:598 | 102:101 | 9:8 |
| 4v4, enemy health not known | **50.5 ±5.3** | 200 | - | - | - | - | 3.5 | 3:2 | 458:477 | 57:53 | 15:14 |
| 2v2, all fair | **54.8 ±3.9** | 600 | - | - | - | - | 15.0 | 2:3 | 593:514 | 98:81 | 7:8 |

## The game of chicken (found on G13)

Judging speed and course by eye *won* 77.7 of 100 against the unchanged G13. It is real, but it is no fairness result.

- Nothing leaks: `Arena leak` flies the unchanged bot against the changed one, then against the changed one's recorded stick with no thinking behind it. The unchanged bot's stick was the same on all 696,899 ticks of 150 fights. For all fair rules together on G15: the same on all 849,621 ticks of 150 fights.
- With no error the picture flies like the jet itself, fight for fight.
- The gain is in the collision dodge: with the error only there it stays, with the error everywhere else it is gone.
- It gives way later: first or alone in 27% of the passes where either does, against 55% for the unchanged bot. The other breaks off and gives up its shot.
- It pays in collisions against itself, and gains nothing against Gen1, which does not dodge this way.

| Version | Wins of 100 | Fights | RR | XX | RX | XR | Collisions per 100 | Ground | Gun kills | Missile kills | Off:def % |
|---|---|---|---|---|---|---|---|---|---|---|---|
| By eye, 600 new fights | **78.5 ±3.2** | 600 | 84 ±5 | 89 ±4 | 80 ±8 | 45 ±10 | 3.7 | 0:0 | 448:108 | 9:15 | 4:5 |
| Error in the dodge only | **75.8 ±3.2** | 600 | 76 ±6 | 81 ±6 | 82 ±8 | 60 ±10 | 4.2 | 1:1 | 430:111 | 14:23 | 4:4 |
| Error everywhere but the dodge | **47.5 ±3.8** | 600 | 50 ±7 | 49 ±7 | 58 ±10 | 29 ±9 | 0.8 | 3:2 | 259:281 | 21:27 | 4:4 |
| By eye v G12 | **82.3 ±3.0** | 600 | 86 ±5 | 88 ±4 | 80 ±8 | 65 ±9 | 3.3 | 0:0 | 472:88 | 11:10 | 9:3 |
| G13 v G12 | **58.2 ±4.0** | 600 | 66 ±7 | 45 ±7 | 74 ±9 | 53 ±10 | 1.0 | 6:0 | 305:207 | 43:36 | 8:3 |
| By eye v S9 | **87.0 ±2.6** | 600 | 92 ±4 | 90 ±4 | 97 ±3 | 59 ±10 | 7.0 | 0:1 | 465:49 | 27:17 | 15:3 |
| G13 v S9 | **76.7 ±3.4** | 600 | 78 ±6 | 78 ±6 | 94 ±5 | 55 ±10 | 1.2 | 1:0 | 416:98 | 40:37 | 16:2 |
| By eye v Gen1 | **97.8 ±1.2** | 600 | 100 ±0 | 100 ±0 | 91 ±6 | 96 ±4 | 0.5 | 1:0 | 540:4 | 43:8 | 22:0 |
| G13 v Gen1 | **97.7 ±1.2** | 600 | 98 ±2 | 98 ±2 | 99 ±2 | 95 ±4 | 0.0 | 4:1 | 543:2 | 42:8 | 21:0 |
| By eye v itself | **50.0 ±0.0** | 600 | 50 ±7 | 50 ±7 | 63 ±10 | 37 ±10 | 10.7 | 0:0 | 266:266 | 9:9 | 2:2 |
| Delay v itself | **50.0 ±0.0** | 600 | 50 ±7 | 50 ±7 | 57 ±10 | 43 ±10 | 21.7 | 4:4 | 190:190 | 41:41 | 5:5 |
| Stick limit v itself | **50.0 ±0.0** | 600 | 50 ±7 | 50 ±7 | 60 ±10 | 40 ±10 | 3.7 | 1:1 | 245:245 | 44:44 | 5:5 |
| G13 v itself | **50.0 ±0.0** | 600 | 50 ±7 | 50 ±7 | 74 ±9 | 26 ±9 | 1.7 | 2:2 | 247:247 | 48:48 | 5:5 |

Seeds 5,400,000, 600 fights each. Any change that makes a bot dodge later looks better than it is against its own family.

## How to check it

```bash
export DOTNET_ROLL_FORWARD=Major
dotnet build tools/Arena -c Release -o bin-fair
G=P12@tools/Arena/tuned/G15.txt
dotnet bin-fair/Arena.dll vs $G:EyesDelay=0.25 $G --seeds 150 --from 5800000 --threads 3   # one row of the main table
dotnet bin-fair/Arena.dll fair $G Gen1 --seeds 50 --from 5820000 --threads 3               # what a person could not do, counted
dotnet bin-fair/Arena.dll advantage $G Gen1 --seeds 75 --jets RR --from 5810000            # where gun kills come from (uses every core)
dotnet bin-fair/Arena.dll leak $G:EyesNoise=1 $G --seeds 25 --from 5400000 --threads 3
```

- Lead by eye: `EyesNoise=1, EyesPip=0, EyesDodge=0`. Errors are normal with these standard deviations, each lasting about 0.7 s: range and speed 5%, course 4 deg, nose 3 deg, pull 20% and 10 deg.
- Early missiles: `ShotHidden=1, ShotLate=0.25, ShotBlur=0.25`.
- All fair (with the missile bars and plans, which passed, but without `TeamHurt=1`): `ShotHidden=1, ShotLate=0.25, ShotBlur=0.25, EyesContact=1, EyesDelay=0.25, StoresSecret=1, HandSpeed=8, HandHold=0.1, DarkPays=1, GroundHidden=1, BarBlur=0.25, RR.PlanEvery=0.3, RX.PlanEvery=0.3, XR.PlanEvery=0.3, XX.PlanEvery=0.3`.
- All but the delay: that without `EyesDelay=0.25`; all but the delay and the stick limit: also without `HandSpeed=8, HandHold=0.1`.
- Never past the limiter: `Level.LimiterOff=0`, and for each pairing `Level.LimiterOff=0, DarkMost=-1, DodgeOver=0`; `XR.DeepCone=0`.
- Off is off: `Arena same` against a copy of the campaign's own P12 without the switches: identical in 180 fights with none set, 180 with `EyesOn=1` (the picture used, nothing taken from it) and 10 of 2v2.

The delay (0.25 s), the stick (8 half throws a second) and the errors by eye are my estimates of a good player. Nobody was measured.

## Not checked

- Attack and defend: the switches for sight do nothing there. Free-for-all: not flown.
- Throttle speed is not limited.
- The bot was not evolved again with the switches on; it might win back what they cost.
- `ShotLate` alone on G15.

# History

## Generation 14 (gun by distance, auto aim)

`P12@tools/Arena/tuned/G14.txt` against itself unchanged, one pass of 900 fights each, seeds 5,500,000. `all` here also has the missile switches.

| Version | Wins of 100 | Fights | RR | XX | RX | XR | Collisions per 100 | Ground | Gun kills | Missile kills | Off:def % |
|---|---|---|---|---|---|---|---|---|---|---|---|
| delay | **49.2 ±2.7** | 900 | 49 ±6 | 51 ±6 | 63 ±8 | 32 ±8 | 5.9 | 5:0 | 361:378 | 61:57 | 5:6 |
| delay5 | **48.4 ±2.9** | 900 | 43 ±6 | 53 ±6 | 70 ±7 | 28 ±7 | 7.8 | 2:2 | 328:384 | 65:59 | 5:6 |
| delayraw | **47.6 ±3.2** | 900 | 46 ±6 | 52 ±6 | 63 ±8 | 26 ±7 | 5.4 | 5:6 | 335:390 | 58:59 | 5:4 |
| hand | **53.4 ±2.8** | 900 | 57 ±6 | 54 ±6 | 65 ±8 | 35 ±8 | 2.1 | 1:3 | 414:358 | 58:55 | 5:5 |
| hand4 | **57.6 ±2.8** | 900 | 58 ±6 | 59 ±6 | 65 ±8 | 46 ±8 | 2.0 | 0:3 | 457:320 | 57:58 | 5:5 |
| shot | **52.2 ±2.6** | 900 | 56 ±6 | 50 ±6 | 62 ±8 | 39 ±8 | 2.2 | 5:5 | 424:368 | 41:48 | 6:5 |
| shothid | **51.4 ±1.8** | 900 | 52 ±6 | 50 ±6 | 67 ±8 | 39 ±8 | 2.7 | 3:2 | 402:371 | 50:55 | 5:5 |
| shotlate | **50.1 ±1.7** | 900 | 50 ±6 | 50 ±6 | 63 ±8 | 37 ±8 | 2.8 | 4:3 | 391:382 | 52:52 | 5:5 |
| contact | **49.6 ±1.2** | 900 | 50 ±6 | 50 ±6 | 61 ±8 | 37 ±8 | 2.7 | 3:3 | 383:389 | 52:54 | 5:5 |
| stores | **49.6 ±0.4** | 900 | 50 ±6 | 50 ±6 | 60 ±8 | 38 ±8 | 2.7 | 3:3 | 383:390 | 52:53 | 5:4 |
| dark | **48.1 ±1.7** | 900 | 50 ±6 | 48 ±6 | 58 ±8 | 35 ±8 | 2.6 | 4:4 | 368:403 | 53:52 | 5:4 |
| noover | **40.1 ±2.6** | 900 | 41 ±6 | 42 ±6 | 51 ±8 | 25 ±7 | 2.4 | 2:5 | 303:458 | 49:68 | 5:6 |
| plan | **49.0 ±2.7** | 900 | 49 ±6 | 50 ±6 | 57 ±8 | 39 ±8 | 2.1 | 3:2 | 379:399 | 57:50 | 5:5 |
| ground | **48.2 ±2.4** | 900 | 49 ±6 | 49 ±6 | 58 ±8 | 37 ±8 | 2.1 | 2:2 | 365:405 | 58:58 | 5:5 |
| bars | **50.6 ±2.5** | 900 | 54 ±6 | 48 ±6 | 62 ±8 | 38 ±8 | 2.3 | 2:3 | 388:384 | 53:53 | 4:5 |
| noise | **61.3 ±3.2** | 900 | 58 ±6 | 66 ±5 | 71 ±7 | 49 ±8 | 3.6 | 0:3 | 495:293 | 45:43 | 6:6 |
| noisepip | **32.4 ±3.1** | 900 | 41 ±6 | 25 ±5 | 39 ±8 | 23 ±7 | 5.9 | 2:4 | 224:503 | 48:67 | 5:5 |
| lead | **27.9 ±3.0** | 900 | 32 ±5 | 25 ±5 | 33 ±8 | 19 ±6 | 1.4 | 0:6 | 186:571 | 54:71 | 5:6 |
| aimoff | **49.6 ±0.4** | 900 | 49 ±6 | 50 ±6 | 62 ±8 | 37 ±8 | 2.7 | 3:3 | 379:388 | 56:55 | 5:5 |
| all | **54.2 ±3.1** | 900 | 62 ±6 | 53 ±6 | 63 ±8 | 31 ±7 | 4.9 | 2:4 | 421:340 | 41:52 | 5:5 |
| allnoise | **58.7 ±3.3** | 900 | 53 ±6 | 63 ±6 | 69 ±7 | 51 ±8 | 5.0 | 2:3 | 471:314 | 33:41 | 6:5 |
| allnopip | **31.6 ±3.2** | 900 | 45 ±6 | 19 ±4 | 35 ±8 | 25 ±7 | 7.3 | 1:2 | 208:514 | 51:57 | 5:5 |
| alllead | **25.7 ±3.0** | 900 | 41 ±6 | 16 ±4 | 24 ±7 | 16 ±6 | 2.4 | 2:2 | 172:596 | 47:59 | 5:5 |

## Generation 13 (gun by distance, before the auto aim)

`P12@tools/Arena/tuned/G13.txt`, 900 fights each, seeds 5,300,000. *contact* and the *all* rows used an earlier form of the 2 NM rule, with line of sight. *n...*: one kind of error only.

| Version | Wins of 100 | Fights | RR | XX | RX | XR | Collisions per 100 | Ground | Gun kills | Missile kills | Off:def % |
|---|---|---|---|---|---|---|---|---|---|---|---|
| delay | **53.1 ±3.0** | 900 | 52 ±6 | 60 ±6 | 61 ±8 | 35 ±8 | 5.4 | 1:3 | 392:348 | 58:55 | 4:4 |
| delayraw | **43.3 ±3.1** | 900 | 35 ±5 | 52 ±6 | 67 ±8 | 19 ±6 | 5.4 | 2:4 | 276:415 | 77:77 | 5:3 |
| hand | **54.3 ±3.1** | 900 | 53 ±6 | 53 ±6 | 69 ±7 | 45 ±8 | 1.2 | 2:2 | 423:344 | 58:68 | 4:6 |
| hand4 | **58.2 ±3.0** | 900 | 55 ±6 | 61 ±6 | 67 ±8 | 52 ±8 | 1.3 | 3:1 | 467:310 | 54:60 | 4:6 |
| contact | **49.2 ±2.2** | 900 | 49 ±6 | 48 ±6 | 66 ±8 | 35 ±8 | 2.4 | 2:1 | 370:376 | 70:69 | 5:5 |
| stores | **50.1 ±0.5** | 900 | 50 ±6 | 50 ±6 | 59 ±8 | 41 ±8 | 1.8 | 1:3 | 373:372 | 68:69 | 4:4 |
| dark | **48.6 ±2.0** | 900 | 52 ±6 | 49 ±6 | 54 ±8 | 35 ±8 | 1.4 | 1:1 | 359:393 | 72:69 | 5:5 |
| noover | **35.2 ±2.7** | 900 | 27 ±5 | 32 ±5 | 58 ±8 | 36 ±8 | 1.3 | 3:2 | 249:495 | 66:81 | 5:11 |
| plan | **46.3 ±3.0** | 900 | 46 ±6 | 47 ±6 | 59 ±8 | 34 ±8 | 1.9 | 2:4 | 353:405 | 54:71 | 4:5 |
| ground | **48.8 ±2.6** | 900 | 49 ±6 | 48 ±6 | 63 ±8 | 36 ±8 | 1.7 | 0:1 | 365:385 | 71:73 | 5:5 |
| bars | **51.2 ±1.3** | 900 | 50 ±6 | 53 ±6 | 61 ±8 | 40 ±8 | 2.1 | 1:1 | 390:366 | 63:63 | 4:4 |
| dodge | **16.0 ±2.4** | 900 | 16 ±4 | 9 ±3 | 35 ±8 | 11 ±5 | 0.3 | 1:0 | 74:734 | 69:17 | 4:6 |
| noise | **77.7 ±2.7** | 900 | 84 ±4 | 85 ±4 | 79 ±6 | 47 ±8 | 3.4 | 0:1 | 672:169 | 14:21 | 3:4 |
| noisepip | **35.0 ±3.2** | 900 | 36 ±6 | 48 ±6 | 33 ±8 | 9 ±4 | 8.2 | 3:5 | 265:469 | 29:48 | 6:4 |
| nrange | **51.1 ±3.1** | 900 | 50 ±6 | 54 ±6 | 59 ±8 | 40 ±8 | 1.1 | 2:3 | 382:367 | 75:70 | 5:5 |
| ncourse | **80.3 ±2.5** | 900 | 82 ±4 | 93 ±3 | 83 ±6 | 50 ±8 | 3.0 | 2:0 | 695:154 | 13:15 | 4:3 |
| npull | **49.4 ±2.9** | 900 | 49 ±6 | 52 ±6 | 60 ±8 | 35 ±8 | 1.8 | 3:1 | 369:367 | 67:78 | 4:4 |
| nnose | **50.0 ±2.3** | 900 | 50 ±6 | 49 ±6 | 59 ±8 | 44 ±8 | 2.7 | 1:2 | 371:373 | 64:67 | 4:4 |
| none | **50.0 ±0.0** | 900 | 50 ±6 | 50 ±6 | 59 ±8 | 41 ±8 | 2.0 | 1:1 | 372:372 | 69:69 | 4:4 |
| all | **66.8 ±3.0** | 900 | 67 ±5 | 73 ±5 | 71 ±7 | 49 ±8 | 3.9 | 2:0 | 563:248 | 18:41 | 3:5 |
| allfull | **70.9 ±2.9** | 900 | 73 ±5 | 76 ±5 | 74 ±7 | 53 ±8 | 3.6 | 0:1 | 596:220 | 24:33 | 4:4 |
| allnopip | **31.4 ±3.0** | 900 | 34 ±5 | 42 ±6 | 29 ±7 | 7 ±4 | 6.7 | 3:1 | 234:507 | 29:63 | 5:5 |
| allfullnopip | **29.6 ±2.9** | 900 | 32 ±5 | 37 ±6 | 34 ±8 | 5 ±4 | 6.7 | 4:2 | 210:536 | 32:53 | 5:5 |
| allhard | **18.3 ±2.4** | 900 | 16 ±4 | 22 ±5 | 29 ±7 | 5 ±4 | 4.1 | 3:4 | 115:645 | 36:59 | 5:10 |

## Generation 11, old guns (kept for the record)

Each version of P12@tuned/G11.txt against the unchanged one, seeds 5,100,000 to 5,100,149, 900 fights each, seats swapped, code of commit 07938bc.
RR and XX same jets, RX its rate jet v a radius jet, XR the other way. *contact*, *all* and *allhard* used the first 2 NM rule (aware inside 2 NM even through a mountain).
mid: fights in 100 that ended in a collision. ground, sam, gun, msl: jets it lost, then the other lost, for ground and SAM; its kills, then the other's, for gun and missile.
pos: % of the time within 3 km it was offensive:defensive.

```
all         52.3 ±3.2 of 900 | RR 64±5 XX 48±6 RX 35±8 XR 55±8 | mid 7.2/100 ground 2:2 sam 1:0 gun 392:358 msl 44:41 pos ['9:9']
allhard     15.6 ±2.4 of 900 | RR 19±4 XX 20±5 RX 13±5 XR 3±3 | mid 4.3/100 ground 1:6 sam 5:4 gun 67:659 msl 53:66 pos ['7:13']
contact     49.7 ±1.1 of 900 | RR 50±6 XX 50±6 RX 44±8 XR 54±8 | mid 1.0/100 ground 0:1 sam 3:3 gun 412:414 msl 29:32 pos ['7:7']
dark        48.8 ±2.1 of 900 | RR 50±6 XX 48±6 RX 45±8 XR 51±8 | mid 2.1/100 ground 7:3 sam 2:3 gun 388:407 msl 36:37 pos ['7:8']
delay       46.7 ±2.8 of 900 | RR 47±6 XX 53±6 RX 26±7 XR 55±8 | mid 4.3/100 ground 7:3 sam 2:4 gun 367:424 msl 31:29 pos ['7:8']
delay5      48.0 ±3.0 of 900 | RR 51±6 XX 49±6 RX 31±7 XR 57±8 | mid 9.3/100 ground 3:4 sam 2:2 gun 331:397 msl 47:33 pos ['7:7']
delayraw    47.2 ±3.1 of 900 | RR 61±6 XX 47±6 RX 29±7 XR 37±8 | mid 5.1/100 ground 1:3 sam 8:7 gun 342:392 msl 56:49 pos ['9:6']
hand        53.8 ±2.7 of 900 | RR 54±6 XX 52±6 RX 45±8 XR 65±8 | mid 1.9/100 ground 1:1 sam 1:4 gun 420:363 msl 51:43 pos ['6:7']
hand4       54.7 ±2.7 of 900 | RR 51±6 XX 52±6 RX 51±8 XR 71±7 | mid 0.7/100 ground 1:0 sam 3:2 gun 444:368 msl 44:38 pos ['6:8']
noise       60.2 ±3.2 of 900 | RR 71±5 XX 54±6 RX 53±8 XR 59±8 | mid 6.3/100 ground 4:5 sam 2:1 gun 473:295 msl 33:32 pos ['8:7']
noise2pip   18.7 ±2.7 of 900 | RR 17±4 XX 35±5 RX 6±4 XR 2±2 | mid 8.8/100 ground 4:4 sam 6:4 gun 112:613 msl 35:43 pos ['10:6']
noisepip    27.7 ±3.0 of 900 | RR 32±5 XX 37±6 RX 15±6 XR 14±6 | mid 12.4/100 ground 3:7 sam 2:2 gun 168:513 msl 51:43 pos ['11:7']
noover      41.7 ±2.4 of 900 | RR 42±6 XX 37±6 RX 38±8 XR 55±8 | mid 0.9/100 ground 0:2 sam 8:7 gun 328:466 msl 35:50 pos ['4:12']
plan        49.1 ±2.6 of 900 | RR 49±6 XX 47±6 RX 46±8 XR 55±8 | mid 1.3/100 ground 1:2 sam 3:4 gun 386:418 msl 43:35 pos ['7:7']
stores      50.2 ±0.5 of 900 | RR 51±6 XX 50±6 RX 43±8 XR 57±8 | mid 1.0/100 ground 0:0 sam 1:3 gun 417:414 msl 29:29 pos ['8:7']
```


