cd /home/user/all-the-circles; export BOT_BEST_TURN=3
f() { echo "TRX-a1 v txr-e2$3 | $1 | $(TRIAL="$2" dotnet /tmp/bin3/Arena.dll style P12@tools/Arena/tuned/TRX-a1.txt "P12@tools/Arena/circle/txr-e2.txt$3" --size 2 --seeds 150 --from 720001 | sed -n '1p;2p;6p' | sed 's/.*wins//;s/position gained by the rate jet//' | tr '\n' ' ')" | tee -a /mnt/project-files/balance-changes/trained.txt; }
f today "" ""
f "xMissiles 6" "radius.Missiles=6" ""
f "Heat xMissiles 6" "Lock.MaxHeat=5,Lock.HeatBuild=0.2,Lock.HeatFeed=5,radius.Missiles=6" ""
f "Heat xMissiles 6" "Lock.MaxHeat=5,Lock.HeatBuild=0.2,Lock.HeatFeed=5,radius.Missiles=6" ":TXR.Radius.Reserve=0"
