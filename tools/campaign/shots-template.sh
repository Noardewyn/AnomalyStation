#!/bin/bash
# A template for a package's shot script: the real server on the showroom and macOS clients in first person, each shot with its
# own server (ONLY=<shot> runs one). Copy it to $C/logs/<package>/shots.sh, describe each shot in this header (who stands where,
# what the picture must show, what it showed before the change), and fill in the shots below.
# Rules learned the hard way: every client ends after its last --screenshot-after (never --quit-after); wait on the clients' own
# PIDs, never a bare `wait` (the server runs in the background and never exits); the server waits for a free UDP 7777; clients
# get fresh names every run (the server keeps a name across restarts for the client that took it).
# Set M to the checkout to shoot (a fresh worktree needs `godot-mono --headless --path godot --import` first; the main checkout
# has it). Run through heavy.sh, in the background; the first run builds, NOBUILD=1 skips the builds.
. "$(dirname "${BASH_SOURCE[0]}")/env.sh"
export DOTNET_gcServer=0 DOTNET_GCConserveMemory=5
PKG=${PKG:-example}; TAG=${TAG:-Ex}
M=${M:-$R}
V=$C/logs/$PKG/vis; SH=$C/logs/$PKG/shots; mkdir -p $V $SH
cd $M || exit 1
if [ -z "$NOBUILD" ]; then
dotnet build godot/Anomaly.Client.csproj -p:UseSharedCompilation=false > $V/client-build.log 2>&1; echo "client build exit $?"; grep -aE "Warning\(s\)|Error\(s\)" $V/client-build.log | tail -2
dotnet build src/Server -c Release -p:UseSharedCompilation=false > $V/server-build.log 2>&1; echo "server build exit $?"; grep -aE "Error\(s\)" $V/server-build.log | tail -1
fi

server_start() { # shot name
  RUN=$(( $(date +%s) % 100000 )) # the server keeps a name across restarts for the client that took it: a fresh name per run
  # an earlier shot's server may still hold the port: wait (up to 30 s) until it is gone, so the clients reach the new one
  for i in $(seq 1 30); do lsof -nP -iUDP:7777 >/dev/null 2>&1 || break; pkill -f "src/Server.*--map showroom" 2>/dev/null; sleep 1; done
  dotnet run -c Release --no-build --project src/Server -- --realtime --map showroom --no-interest --no-lobby --no-console > $V/server-$1.log 2>&1 &
  SPID=$!
  local t0=$(date +%s)
  for i in $(seq 1 600); do grep -q "Initializations complete" $V/server-$1.log && break; sleep 2; done
  grep -m1 "Initializations complete" $V/server-$1.log || { echo "server not ready"; tail -20 $V/server-$1.log; pkill -P $SPID; kill $SPID; exit 1; }
  echo "server ready after $(( $(date +%s) - t0 )) s"; sleep 5
}
server_stop() { # shot name
  pkill -P $SPID; kill $SPID 2>/dev/null; sleep 2; pkill -f "src/Server.*--map showroom" 2>/dev/null
  echo "$1 server runtimes: $(grep -ciE "runtime|exception" $V/server-$1.log)"
  grep -aiE "runtime error|exception" $V/server-$1.log | sort | uniq -c | sort -rn | head -10 | cut -c1-250
}
# One client in the background: name, client args... Every client ends after its last --screenshot-after.
client() {
  local name=$1; shift
  godot-mono --path godot --resolution 1280x720 -- --connect=127.0.0.1:7777 --name=$TAG$name$RUN "$@" > $V/client-$name.log 2>&1 &
  CP="$CP $!"
}
report() { wait $CP; CP=; for n in "$@"; do echo "$n: $(grep -c . $V/client-$n.log) log lines"; done; ls -la $SH | awk '{print $5, $9}' | grep png; }

# Clients started a couple of seconds apart keep their own clocks: a --keys time is seconds since that client started.
if [ -z "$ONLY" -o "$ONLY" = example ]; then
  server_start example
  # a subject three tiles ahead of a player on 3 3 facing north, a little down
  client Viewer "--dev-after=5.5,tp me 3 3" "--dev-after=7,spawn /obj/structure/chair 3 6" --keys="8:pitch=-8" \
    --screenshot-after=12,$SH/example.png
  report Viewer
  server_stop example
fi
