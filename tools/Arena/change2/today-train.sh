cd /home/user/gates
export BOT_GATES=1 ARENA_GAIN=0.6 ARENA_GAIN_KIND=-1 ARENA_CLEAN=1 ARENA_CRASH=0.5 ARENA_MIDAIR=0.5
dotnet /tmp/btr2/Arena.dll tune tools/Arena/change2/today1.spec > /tmp/w/today1.log 2>&1
