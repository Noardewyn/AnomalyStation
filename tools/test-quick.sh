#!/usr/bin/env bash
# The quick test run (docs/testing.md): the whole solution but the tests that boot the converted MetaStation (Category=Meta), a few
# minutes. The full run, Meta included, is for the end of a stage. Extra arguments go to dotnet test (another --filter is ANDed in
# by hand: tools/test-quick.sh --filter "Category!=Meta&FullyQualifiedName~Admin").
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet build AnomalyStation.sln
# the game's own client, built as its export is, with no map editor and no server (AnomalyEditor, docs/ai/specs/map-editor.md 5.13): GameScene.NoEditor.cs
# must keep up with what the game's code reads of the editor. (ExportDebug: Godot's Debug output, which its editor runs, keeps the map editor.)
dotnet build godot/Anomaly.Client.csproj -c ExportDebug -nologo -v q
# The test processes fit themselves to the machine (tests/Shared/TestHostLimits.cs, docs/testing.md: Memory); -m:1 only
# keeps the projects' output apart, the test processes wait for each other anyway.
if [[ " $* " == *" --filter "* ]]; then
    dotnet test AnomalyStation.sln --no-build -m:1 "$@"
else
    dotnet test AnomalyStation.sln --no-build -m:1 --filter "Category!=Meta" "$@"
fi
