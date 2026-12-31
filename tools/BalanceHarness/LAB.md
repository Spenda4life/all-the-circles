# Balance lab (branch balance-lab, not for main)

Common test for the "hit all three balance goals" effort, 2026-12-31. The game is main d0dfcd6, the new map; `sim/Trial.cs` changes numbers for one run.

    dotnet build -c Release tools/BalanceHarness -o /tmp/lab
    export TRIAL_DIR=$PWD/tools/BalanceHarness/bots
    TRIAL="rate.BurnerThrust*1.05,radius.MaxG=7" TRIAL_BOTS=G17 dotnet /tmp/lab/BalanceHarness.dll lab 300 seed=500001 name=x out=/mnt/project-files/balance-lab/rate.tsv

Names: rate. / radius. (airframe, computer), Gun. Lock. Missile. Sam. Flare. SimConfig.; `*` times, `=` set to. 100 2v2s take about 20 s on 4 cores.

- Score: rate pair v radius pair, wins 50 / two-circle gains 70 / one-circle gains 30. `miss` is the root mean square distance from the three; `split` is two minus one (goal 40).
- Bots: always BOTH `G20` (main's) and `G17` (older, trained on more thrust, another style). A change counts when it helps with both. `Y22` is generation 21's base and `G19` the one before main's: for finalists.
- Seeds: 500001 to screen (300 fights a bot; same seeds as the baseline, so compare in pairs), 600001 to confirm (1,000 a bot). 900001 is kept for the final combination: don't look at it.
- `sim/` and `tools/BalanceHarness/` here are the same for everybody: put code changes behind a new number, off by default, in a branch of your own.

## Circles without bots (branch balance-lab-rules, CircleRun.cs)

    TRIAL="..." dotnet /tmp/lab/BalanceHarness.dll circles game n=30 h=1500   # 30 s: each jet picks the speed it holds and whether to start limiter off; the value of that game in each circle
    TRIAL="..." dotnet /tmp/lab/BalanceHarness.dll circles steady             # each jet's level turn rate and radius at every held speed

Level turns, no weapons, position gained as in PositionGains. It says what the jets and rules allow, not what bots do with it.
`Rule.*` in TRIAL are rule switches (sim/RuleProbe.cs), `Blackout.*` the blackout's times.

## Over many pilots (use this from 16:30 UTC on)

One bot's habits hide the jets, so a change is scored over 36 pilot pairs (rate jet of G15, G17, G18, G19, G20, Y22 v radius jet of each), one core a process, about 2 minutes for 360 fights:

    python3 tools/BalanceHarness/pilots.py /tmp/lab/BalanceHarness.dll LINES.txt /mnt/project-files/balance-lab/pilots.tsv 10

LINES.txt: `name|trial` a line. Seeds from 500001 to screen, 600001 to confirm; 900001 is kept. ± about 5 wins, 2.5 on the circles at 360 fights; halve it with 40 a pair.
The base to beat is KB: `radius.InducedDrag*1.15,rate.MaxG=9.5,rate.DryThrust*0.85,rate.BurnerThrust*0.85,radius.DryThrust*0.85,radius.BurnerThrust*0.85,rate.SuctionLost=0.3,rate.RollRate*0.6,rate.Cndr*0.6`

## Branch balance-lab3: the gap between the jets (2026-12-31)

Base: main with Rate 21 and Radius 21 (the default bots here) and today's jets; `FastTurnDrag` is there but 0. Rows go to one file with `out=`, which now also holds each jet's best held turn (deg/s) and tightest circle at a full normal pull (ft), at 13,000 ft.

- `-- feel` starts with the GAP line: held turn, tightest circle, tightest held circle, rate v radius jet.
- `-- levers`: every number up and down 20% from the shared jet, and what it does to those three. Rate only: BurnerThrust, InducedDrag (CD0 a little). Radius only: PullShare, Lift. Both: EmptyMass, WingArea. The rest: neither.
- `TRIAL="common"`: one shared jet in both seats, halfway between the two in every number. What follows pulls it apart: `TRIAL="common,rate.BurnerThrust*1.1,radius.Lift*1.1"`.

## A jet version as a picture: circle fights (branch circle-gif)

One command, about 10 s, draws the two jets passing head on and flying a one-circle and a two-circle fight, as a GIF. No bots, no chance: the same jets give the same fight. One version, or two side by side with the first one's paths dashed under the second:

    python3 tools/BalanceHarness/circles_gif.py OUT.gif "Today"
    python3 tools/BalanceHarness/circles_gif.py OUT.gif "Today" "Rate jet 9 g|rate.MaxG=9,rate.BurnerThrust*1.1"

After | come the TRIAL settings, `REAL_JETS=1` too on a branch that has it, or a fight saved on another branch with `-- circlefight FILE.json`. Numbers only: `TRIAL=... -- circlefight`.

- The start: level at 13,000 ft (the height of the held turn and circle numbers), burner lit, and each jet at its own preferred speed (Michael's ask, 2026-12-31), the same in both fights and shown in each panel. The rate jet's is the speed of its best held turn, the radius jet's its corner, where its circle is tightest. Both are worked out from the version's own numbers, so a changed jet gets a new one: changing a jet also changes how it comes in.
- `kt=450` passes both at one speed instead; `ft=` and `over=4` (override held for the first 4 s) are for a second look.
- One rule for both jets, on the normal pull. One circle: full pull at the corner speed or as near as the engine keeps it. Two circles: the pull and speed that take this jet through 360 degrees soonest.
- The fight stops when one nose comes within 10 degrees of the other jet, seen from above; the result is how many degrees further off the other one's nose is then.
- Entry speeds matter a lot. Today's jets, degrees ahead in one circle / two circles: own speeds (556 v 295 kt) radius 44 / rate 62; both at 400 kt radius 42 / rate 4, 450 kt radius 20 / rate 13, 500 kt rate 23 / rate 1. So compare versions, and don't read one picture as the balance.
- It shows level turns only: no climbs, no aiming, no weapons. The override doesn't show without `over=`.

### The fights flown three ways

`fly=all` draws both fights with both jets doing the same thing, three ways (Michael's ask, 2026-12-31): the full normal pull held all the way without burner, the same with burner, and max: burner and override, the stick eased only to stay at `MaxAlpha`, short of the stall. One version a picture; a .png name gives just the final paths.

    python3 tools/BalanceHarness/circles_gif.py OUT.gif "Step 1|rate.EmptyMass*1.1,radius.EmptyMass*1.15,rate.MaxG=9.5" fly=all

`fly=dry`, `fly=burner` or `fly=max` flies one of the three, also with two versions side by side. The cross is where a jet that went on turning would stall. Nose on is judged from above: at max the slow radius jet's nose can point about 10 degrees over the other jet.
