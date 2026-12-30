cd /home/user/all-the-circles; T=tools/Arena/tuned; A="dotnet ../b4/ar/Arena.dll"; G=P12@$T/G15.txt
while pgrep -f m4.sh >/dev/null; do sleep 1; done
for t in "" "rate.DryThrust*0.8,rate.BurnerThrust*0.8" "radius.DryThrust*1.2,radius.BurnerThrust*1.2" "rate.MaxG=8" "radius.MaxG=8.5" "rate.WingArea*0.85" "radius.WingArea*0.85" "rate.InducedDrag*1.4" "radius.InducedDrag*0.7" "rate.WingArea*1.15"; do
 echo "== $t"; TRIAL=$t $A balance $G --seeds 400 --from 5900000; TRIAL=$t $A balance $G --size 4 --seeds 100 --from 5910000; done > ../r/jets15.txt 2>&1
