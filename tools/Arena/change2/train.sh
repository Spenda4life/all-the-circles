cd /home/user/gates
export BOT_GATES=1 ARENA_GAIN=0.6 ARENA_CRASH=0.5 ARENA_MIDAIR=0.5 TRIAL="rate.MaxG=11,radius.FastTurnDrag=1,radius.GateSwitch=1"
ARENA_GAIN_KIND=1 dotnet /tmp/btr/Arena.dll tune tools/Arena/change2/trx1.spec > /tmp/w/trx1.log 2>&1
ARENA_GAIN_KIND=-1 dotnet /tmp/btr/Arena.dll tune tools/Arena/change2/txr1.spec > /tmp/w/txr1.log 2>&1
echo ALL > /tmp/w/train.done
