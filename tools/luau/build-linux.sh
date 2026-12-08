# Compiles Luau's VM and compiler into libluau.so with an extern "C" API (see build.sh). Usage: build-linux.sh <luau source> <output dir>
set -e
SRC=$1; OUT=$2
mkdir -p "$OUT/obj"
FLAGS=(-std=c++17 -O2 -fPIC -fvisibility=hidden -fno-math-errno
  -I"$SRC/Common/include" -I"$SRC/Ast/include" -I"$SRC/Bytecode/include" -I"$SRC/Compiler/include" -I"$SRC/VM/include" -I"$SRC/VM/src"
  -DLUA_USE_LONGJMP=1
  '-DLUA_API=extern "C" __attribute__((visibility("default")))'
  '-DLUACODE_API=extern "C" __attribute__((visibility("default")))')
n=0
for f in "$SRC"/Common/src/*.cpp "$SRC"/Ast/src/*.cpp "$SRC"/Bytecode/src/*.cpp "$SRC"/Compiler/src/*.cpp "$SRC"/VM/src/*.cpp; do
  [ -f "$f" ] || continue
  g++ "${FLAGS[@]}" -c "$f" -o "$OUT/obj/$(basename "$(dirname "$(dirname "$f")")")_$(basename "$f").o" &
  n=$((n+1)); if [ $((n % 6)) -eq 0 ]; then wait; fi
done
wait
g++ "${FLAGS[@]}" '-DANOMALY_API=extern "C" __attribute__((visibility("default")))' -c "$(dirname "$0")/anomaly_shim.cpp" -o "$OUT/obj/anomaly_shim.o"
g++ -shared -o "$OUT/libluau.so" "$OUT"/obj/*.o -static-libstdc++ -static-libgcc -lm
