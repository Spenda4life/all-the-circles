# Why the rate pair wins 2v2 (2027-01-01)

Hard bots on PR 335's jets and pulls (`BOT_BEST_TURN=2`), benchmark seeds, rate jet's share of wins. Research branch, not for main.
`BOT_BEST_TURN=2 dotnet run -c Release --project tools/BalanceHarness -- why 2 200`, probes by environment (sim/BotBrain.cs, sim/World.cs).

| File | Setup | Wins |
|---|---|---|
| base | 2v2 | 92% |
| pair | `PAIRED=1`: each jet fights, and is hurt by, only its own enemy until that one is down | 93% |
| xduel | radius jets on their 1v1 numbers, `RADIUS_NUMBERS=duel` | 87% |
| bduel | both on their 1v1 numbers | 84% |
| pairduel | both, and `PAIRED=1` | 70% |
| oldfl | `OLD_FLARES=1`, before PR 332 | 83% |
| low | `LOW_WAY=1`, radius jets not coming in high | 88% |
| one | 1v1 (250) | 58% |
| solo | 1v1, both on team numbers (150) | 91% |
| oneXteam | 1v1, radius jet on its team numbers | 87% |
| oneRteam | 1v1, rate jet on its team numbers | 69% |
