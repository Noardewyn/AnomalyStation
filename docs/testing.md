# Running the tests

The tests use xunit and live in `tests/`:

| Project | What it tests |
|---|---|
| `Anomaly.Core.Tests` | the simulation core and the code translated from tg, including tg's own unit tests |
| `Anomaly.Server.Tests` | the server, the network protocol, the client's shared code, and gameplay tests that drive a real server |
| `Anomaly.Analyzers.Tests` | the project's Roslyn analyzers |

Always build first and check that the build succeeded: `dotnet test --no-build` after a failed build runs the old binaries.

## Quick and full runs

Most of the test time goes to tests that boot the full MetaStation map. Each such boot takes tens of seconds and about
2-3 GB of memory. These tests carry the trait `Category=Meta` (their attributes are `MetaFact`, `SlowMetaFact`,
`MetaTgFact` in Core and `MetaServerFact`, `MetaServerTheory` in Server), so a run can leave them out.

| Run | Command | When |
|---|---|---|
| quick | `tools/test-quick.sh` (the same as `dotnet test AnomalyStation.sln --filter "Category!=Meta"`) | before every commit or pull request |
| one area | `dotnet test tests/Anomaly.Server.Tests --filter "FullyQualifiedName~Admin"` | while you work |
| full | `dotnet test AnomalyStation.sln` | before a release or after a large change |

On a 32-core machine the quick run takes about 5 minutes for Core and 2 for Server; the full run about 6 for Core and 10
for Server. If your change touches what the Meta tests cover (the map, the server's boot, a mechanic whose gameplay test
runs on MetaStation), run those Meta tests by name too.

`SlowMetaFact` tests (two full boots of MetaStation each) run only with `ANOMALY_SLOW=1`.

## Memory

The tests run in parallel, and the Meta tests need a lot of memory. A test run fits itself to the machine, whatever its
memory and cores, and leaves room for the other programs on it (`tests/Shared/TestHostLimits.cs`, in both test projects):

- **One test process at a time.** A test process waits until no other one of this repository runs (a lock file in the temp
  folder), so two runs, or the two projects of one solution run, never share the memory.
- **A heap cap from the free memory.** When it starts, a test process caps its GC heap at the memory the machine has free,
  less a reserve left to other programs (a quarter of the memory, at least 4 GB), and at most 40% of the memory; with
  little free memory the floor is 2 GB. On a machine you know has room to spare, `ANOMALY_TEST_HEAP_EXTRA_GB` (for
  example `5`) adds that many gigabytes to the cap, past the 40% limit too, but always leaves 4 GB free. `DOTNET_GCHeapHardLimit`
  (bytes, in hex) or `DOTNET_GCHeapHardLimitPercent` set in the environment replace the cap.
- **Tests at once fit the cap.** xUnit runs as many tests at once as the cap holds (about 0.8 GB each over 1 GB), at most one
  per two cores (`maxParallelThreads` in the projects' `xunit.runner.json`, lowered by `FittedTestFramework` in `TestHostLimits.cs`),
  and the test process runs below normal priority, so other programs keep the CPU.
- **The Meta tests** need 3 GB or more for each MetaStation they boot at once (twelve z-levels). The Server tests' helper
  boots as many at once as the cap holds at 5 GB each, at least one (`ANOMALY_META_PARALLEL` sets the count); the Core tests'
  gate does the same, at most four, and starts a boot only while 4 GB stays free under the cap and on the machine. With a cap
  under about 5 GB, run the Meta tests by name, a few at a time, or close other programs first.

This holds for `tools/test-quick.sh`, a plain `dotnet test`, an IDE and a filtered run alike.

## Determinism checks

- `dotnet run --project tools/Anomaly.Tools.ToyWorld -c Release -- --twice` runs the toy world twice and compares the
  state hashes.
- On the server, `--record run.log` records a run and `--replay run.log` replays it and checks the final hash.

## Profiling the client

The client speaks to the [Tracy](https://github.com/wolfpld/tracy) profiler when it is started with the environment variable
`ANOMALY_TRACY` set to Tracy's client library. Its frame probe's sections are Tracy zones (the thing a spawn or a model build
worked on is the zone's text), Godot's physics, process and render passes are zones of their own, and each frame sends the
frame time, the renderer's CPU and GPU time, the draw calls (and those of the shadows), the pipelines compiled, the video
memory, the JIT time and the collections' pauses as plots.

1. Build the client library from a Tracy checkout of the same version as your `tracy-profiler` (the protocol changes between
   versions): `tools/perf/tracy-client.sh /path/to/tracy` (it needs CMake and a C++ compiler; set `CMAKE=` if CMake is not on
   the PATH). It writes `build/tracy/TracyClient.dll` (or `.so`, `.dylib`). The library listens on localhost only.
2. Start the game with `ANOMALY_TRACY=/full/path/to/build/tracy/TracyClient.dll` and connect `tracy-profiler` to localhost.

The streaming hitch test `tools/perf/fly.sh` starts a MetaStation server on port 7791 and a client that flies with noclip at
the normal speed across the map and back, recorded with `tracy-capture`: `GODOT=/path/to/godot-mono TRACY_TOOLS=/path/to/tracy/bin
tools/perf/fly.sh`. Its folder holds `fly.tracy` (open it in `tracy-profiler`) and `summary.txt`: each leg's frame times (the
first leg meets the station for the first time, the way back meets it again) and its longest frames with their zones.
`GODOT_ARGS="--disable-vsync --max-fps 60"` takes the display's refresh out of the frame times, and `--still` stands at the
station's centre instead of flying.

### Inside the engine

What Godot itself does in a frame (culling, the renderer's passes, preparing meshes and materials again) shows only in a Godot built
with Tracy. `tools/perf/godot-tracy.patch` exports Tracy's C API from it (so the game's zones join the engine's in one capture) and
adds zones and counters where the renderer prepares its meshes and materials:

1. `git clone --depth 1 -b 4.7.2-stable https://github.com/godotengine/godot godot-tracy`, then in it
   `git apply /path/to/AnomalyStation/tools/perf/godot-tracy.patch`.
2. Build it with SCons against the same Tracy checkout as the profiler: `scons platform=windows target=editor
   module_mono_enabled=yes profiler=tracy profiler_path=/path/to/tracy debug_symbols=no` (add `accesskit=no d3d12=no` without
   those SDKs); about five minutes, a minute again after a change of the patch.
3. Copy the `GodotSharp` folder of the installed Godot next to the new `bin/godot.windows.editor.x86_64.mono.exe`.
4. `ANOMALY_TRACY=engine GODOT=/path/to/godot-tracy/bin/godot.windows.editor.x86_64.mono.console.exe TRACY_TOOLS=... tools/perf/fly.sh`;
   with `--gpu-profile` in `GODOT_ARGS` the renderer's own step timestamps are sent as messages as well, and `summary.txt` sums
   each step's time in the slow frames against the others.
