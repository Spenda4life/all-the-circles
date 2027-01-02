cd /home/user/all-the-circles; export TRIAL="rate.RollRate=5.24" ARENA_CLEAN=1 DOTNET_ROOT=/usr/lib/dotnet BOT_GATES=1 ARENA_CRASH=0.5 ARENA_MIDAIR=0.5 ARENA_LEFT=0.3
exec dotnet /tmp/bin/Arena.dll tune /tmp/w/$1.spec > /tmp/w/$1.log 2>&1
