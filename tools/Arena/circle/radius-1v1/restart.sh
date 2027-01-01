# restart.sh OUT: the lists for the first scans on the new main (gates, heavier radius jet); run from the repository's root, then scanf.sh. Needs /tmp/w for scanf.sh's @ files.
O=${1:-/tmp/w}; mkdir -p $O; S=tools/Arena/circle/start.txt
# slow for the shot only: the attack numbers are the Fast ones but slower, and only close behind
for r in 700 1000; do for s in 0.6 0.8; do (cat $S; grep '^XR\.Fast\.' $S | grep -v 'Fast\.SpeedWant=' | sed 's/XR\.Fast\./XR.Ahead./'; echo XR.Ahead.SpeedWant=$s; echo XR.AheadRange=$r; echo XR.AheadAt=0.55) > $O/shot-$r-$s.txt; done; done
cat > $O/pass.list <<'L'
-
XR.ArriveSpeed=1.2
XR.ArriveSpeed=1
XR.ArriveSpeed=0.85
XR.ArriveSpeed=0.7
XR.ArriveSpeed=1,XR.PassAngle=0
XR.ArriveSpeed=0.85,XR.PassAngle=0,XR.ArriveFrom=3000
@shot-700-0.6
@shot-700-0.8
@shot-1000-0.6
@shot-1000-0.8
L
cat > $O/energy.list <<'L'
-
XR.Fast.WEnergy=10,XR.Fast.WZone=3
XR.Fast.WEnergy=10,XR.Fast.WZone=3,XR.PassAngle=0
XR.Fast.SpeedWant=0.95
XR.Fast.SpeedWant=1.3
XR.Fast.OutSlow=0
XR.Fast.OutNose=60
L
