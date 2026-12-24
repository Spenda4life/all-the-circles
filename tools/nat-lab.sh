#!/usr/bin/env bash
# Connecting without port forwarding (docs/network.md), through real Linux NAT: each scenario builds a small internet in
# network namespaces (two address servers, a host behind one or two routers, a friend behind one) and plays the real game,
# headless, across it. It can't show how a shop-bought router behaves: only a try between two homes can.
#
#   sudo tools/nat-lab.sh            # Linux, root, iproute2, iptables, python3; downloads Godot once like smoke-online.sh
#   sudo tools/nat-lab.sh 1 3        # only those scenarios
#
# Exit: 0 all pass; 1 a failure (its output printed); 2 could not run.
set -u

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT" || exit 2
say() { printf '[nat] %s\n' "$*"; }
cannot() { say "could not run: $*"; exit 2; }
[ "$(id -u)" = 0 ] || cannot "needs root for network namespaces"
for c in ip iptables python3; do command -v "$c" >/dev/null || cannot "no $c"; done
. "$ROOT/tools/smoke-godot.sh"

TMP="$(mktemp -d)" || cannot "mktemp failed"
ID="n$$"
cleanup() {
    local n
    for n in $(ip netns list | awk '{print $1}' | grep "^$ID-"); do
        ip netns pids "$n" | xargs -r kill -9 2>/dev/null
        ip netns del "$n"
    done
    rm -rf "$TMP"
}
trap cleanup EXIT
trap 'exit 1' INT TERM

say "dotnet build AllTheCircles.csproj"
dotnet build AllTheCircles.csproj -nologo -v q >"$TMP/build.log" 2>&1 || { cat "$TMP/build.log"; say "FAIL: build"; exit 1; }
[ -d .godot ] || timeout 300 "$GODOT" --headless --path "$ROOT" --import >"$TMP/import.log" 2>&1

# A STUN server (binding requests only) on each address given.
cat >"$TMP/stun.py" <<'PY'
import select, socket, struct, sys
socks = []
for a in sys.argv[1:]:
    ip, port = a.split(':')
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    s.bind((ip, int(port)))
    socks.append(s)
while True:
    for s in select.select(socks, [], [])[0]:
        d, (ip, port) = s.recvfrom(2048)
        if len(d) >= 20 and d[:2] == b'\0\1':
            x = struct.pack('!BBHI', 0, 1, port ^ 0x2112, struct.unpack('!I', socket.inet_aton(ip))[0] ^ 0x2112A442)
            s.sendto(b'\1\1' + struct.pack('!H', 12) + d[4:20] + struct.pack('!HH', 0x20, 8) + x, (ip, port))
PY

in_ns() { local n="$1"; shift; ip netns exec "$ID-$n" "$@"; }
new() { ip netns add "$ID-$1"; in_ns "$1" ip link set lo up; }
# join_ns <inner> <its address> <outer> <its address>: a cable; the inner side's default route goes out of it.
CABLE=0
join_ns() {
    local a="a$CABLE" b="b$CABLE"; CABLE=$((CABLE + 1))
    ip link add "$a" netns "$ID-$1" type veth peer name "$b" netns "$ID-$3"
    in_ns "$1" ip addr add "$2" dev "$a"; in_ns "$1" ip link set "$a" up
    in_ns "$3" ip addr add "$4" dev "$b"; in_ns "$3" ip link set "$b" up
    in_ns "$1" ip route add default via "${4%/*}"
    WAN="$a"
}
# router <ns> <wan> <kind>: home NAT that lets in only answers. kind: plain (keeps the port), port (every connection leaves
# from port 60001), varies (a new port for each destination), reject (plain, but it answers strangers with an error).
router() {
    in_ns "$1" sysctl -qw net.ipv4.ip_forward=1
    local nat=(-j MASQUERADE) no=DROP
    case "$3" in
        port) nat=(-p udp -j MASQUERADE --to-ports 60001);;
        varies) nat=(-p udp -j MASQUERADE --random-fully);;
        reject) no=REJECT;;
    esac
    in_ns "$1" iptables -t nat -A POSTROUTING -o "$2" "${nat[@]}"
    in_ns "$1" iptables -A FORWARD -i "$2" -m conntrack --ctstate ESTABLISHED,RELATED -j ACCEPT
    in_ns "$1" iptables -A FORWARD -i "$2" -j DROP
    in_ns "$1" iptables -A INPUT -i "$2" -j "$no"
}
HOME2=198.51.100.10 HOME1=203.0.113.20 STUN=192.0.2.1:3478,192.0.2.2:19302

# world <s> <kind of the two-router home's outer router> <kind of the one-router home's>
world() {
    local s="$1"
    for n in net out in pc2 r1 pc1; do new "$s$n"; done
    in_ns "${s}net" ip addr add 192.0.2.1/32 dev lo; in_ns "${s}net" ip addr add 192.0.2.2/32 dev lo
    in_ns "${s}net" sysctl -qw net.ipv4.ip_forward=1
    join_ns "${s}out" $HOME2/24 "${s}net" 198.51.100.1/24; router "${s}out" "$WAN" "$2"
    join_ns "${s}in" 192.168.0.2/24 "${s}out" 192.168.0.1/24; router "${s}in" "$WAN" plain
    join_ns "${s}pc2" 192.168.68.58/24 "${s}in" 192.168.68.1/24
    join_ns "${s}r1" $HOME1/24 "${s}net" 203.0.113.1/24; router "${s}r1" "$WAN" "$3"
    join_ns "${s}pc1" 192.168.1.5/24 "${s}r1" 192.168.1.1/24
    in_ns "${s}net" python3 -I "$TMP/stun.py" 192.0.2.1:3478 192.0.2.2:19302 &
}

FAILS=0
fail() { say "FAIL $1: $2"; FAILS=$((FAILS + 1)); echo x >>"$TMP/fails"; }
# play <log> <pc> <limit s> <args...>
play() {
    local log="$TMP/$1.log" pc="$2" limit="$3"; shift 3
    in_ns "$pc" env XDG_DATA_HOME="$TMP/$pc" XDG_CONFIG_HOME="$TMP/$pc" timeout -s KILL "$limit" "$GODOT" --headless --path "$ROOT" -- \
        --norecord --noupdatecheck --noportmap --botseat --netstats --stun=$STUN "$@" >"$log" 2>&1
}
has() { grep -qE "$3" "$TMP/$2.log" || { fail "$1" "$2 never printed: $3"; echo "----- $2"; grep -vE '^$' "$TMP/$2.log" | tail -n 25; }; }
hasnt() { if grep -qE "$3" "$TMP/$2.log"; then fail "$1" "$2 printed: $3"; fi; }
flew() { has "$1" "$2" '^\[net\] client: InMatch, round trip [0-9]+ ms'; hasnt "$1" "$2" 'Unhandled exception|ERROR:'; }

s1() { # the owner's home: the host behind two routers. The friend presses Connect 12 s after the host.
    world 1 plain plain
    play 1host 1pc2 70 --host --direct=$HOME1:47800 --autostart=2 --quit=22 & sleep 12
    play 1friend 1pc1 55 --direct=$HOME2:47800 --quit=18; wait $!
    has 1 1host 'lookup Found, port varies False, changed False, friend Reached'; flew 1 1friend
}
s2() { # control: without it, the same routers let nobody in
    world 2 plain plain
    play 2host 2pc2 30 --host --autostart=2 & play 2friend 2pc1 25 --join=$HOME2; wait $!
    hasnt 2 2host 'host: 1 remote'
}
s3() { # the other way round: the friend hosts, and the two-router player joins
    world 3 plain plain
    play 3host 3pc1 60 --host --direct=$HOME2:47800 --autostart=2 --quit=22 & sleep 2
    play 3friend 3pc2 55 --direct=$HOME1:47800 --quit=18; wait $!
    flew 3 3friend
}
s4() { # the friend's router shows another port than the PC's: only the lookup can know it
    world 4 plain port
    play 4host 4pc2 60 --host --direct=$HOME1:60001 --autostart=2 --quit=22 & sleep 2
    play 4friend 4pc1 55 --direct=$HOME2:47800 --quit=18; wait $!
    flew 4 4friend
}
s5() { # the host's router uses a new port each time: it must say so, and the friend must be told in the end
    world 5 varies plain
    play 5host 5pc2 85 --host --direct=$HOME1:47800 & sleep 2
    play 5friend 5pc1 80 --direct=$HOME2:47800; wait $!
    has 5 5host 'port varies True'; has 5 5host 'friend NoAnswer'; has 5 5friend 'lookup Asking, port varies unknown, changed False, friend not tried'
    hasnt 5 5friend 'InMatch|friend Lobby'
}
s6() { # routers that answer strangers with an error instead of silence
    world 6 reject reject
    play 6host 6pc2 70 --host --direct=$HOME1:47800 --autostart=2 --quit=22 & sleep 10
    play 6friend 6pc1 55 --direct=$HOME2:47800 --quit=18; wait $!
    flew 6 6friend
}
s7() { # the friend's internet drops for 12 s in the match: the seat comes back through the same opening
    world 7 plain plain
    play 7host 7pc2 90 --host --direct=$HOME1:47800 --autostart=2 --quit=50 & sleep 2
    play 7friend 7pc1 85 --direct=$HOME2:47800 --quit=45 & 
    for _ in $(seq 60); do grep -q 'client: InMatch' "$TMP/7friend.log" 2>/dev/null && break; sleep 1; done
    in_ns 7r1 iptables -I FORWARD -j DROP; sleep 12; in_ns 7r1 iptables -D FORWARD 1
    sleep 12; has 7 7friend '^\[net\] client: Reconnecting'
    tail -n 3 "$TMP/7friend.log" | grep -q 'client: InMatch' || { fail 7 "the friend didn't get back in"; tail -n 12 "$TMP/7friend.log"; }
}

s8() { # two friends in different homes: the host types one address, then the other
    world 8 plain plain
    new 8r3; new 8pc3
    join_ns 8r3 203.0.114.30/24 8net 203.0.114.1/24; router 8r3 "$WAN" port
    join_ns 8pc3 192.168.1.5/24 8r3 192.168.1.1/24
    play 8host 8pc2 70 --host --direct=$HOME1:47800,203.0.114.30:60001 --autostart=3 --quit=22 & local h=$!; sleep 2
    play 8friend 8pc1 60 --direct=$HOME2:47800 --quit=18 & local f=$!
    play 8other 8pc3 60 --direct=$HOME2:47800 --quit=18; wait $h $f
    has 8 8host 'host: 2 remote'; flew 8 8friend; flew 8 8other
}

[ $# -gt 0 ] || set -- 1 2 3 4 5 6 7 8
PIDS=()
for k in "$@"; do
    # Two at a time: each is two copies of the game.
    while [ "$(jobs -rp | wc -l)" -ge "${JOBS:-2}" ]; do sleep 0.5; done
    say "scenario $k"
    ( "s$k" ) & PIDS+=($!)
done
wait "${PIDS[@]}"
grep -hE '^\[direct\]' "$TMP"/*.log | sort | uniq -c
if [ -s "$TMP/fails" ]; then say "FAIL"; exit 1; fi
say "PASS: scenarios $*"
