# spec.sh NAME START SEED0 STEP MINUTES PEOPLE SEEDS "FOES"
T=/home/user/all-the-circles/tools/Arena/tuned
{ echo "gen P12"; echo "start $2"; echo "against $8"; echo "jets X"; echo "people $6"; echo "seeds $7"; echo "seed0 $3"; echo "minutes $5"; echo "step $4"; echo "out /home/user/w/$1.txt"
cat $T/plan.axes $T/hands.axes | sed 's/#.*//' | awk 'NF{print "x XR."$0}' | sort -u -k2,2; } > /home/user/w/$1.spec
