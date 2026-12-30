# spec.sh NAME START SEED0 STEP MINUTES PEOPLE SEEDS "FOES"
T=/home/user/all-the-circles/tools/Arena/tuned
{ echo "gen P12"; echo "start $2"; echo "against $8"; echo "jets X"; echo "people $6"; echo "seeds $7"; echo "seed0 $3"; echo "minutes $5"; echo "step $4"; echo "out /home/user/w/$1.txt"
sed "s/^/x XR./" ${9:-/home/user/w/big.axes}; } > /home/user/w/$1.spec
