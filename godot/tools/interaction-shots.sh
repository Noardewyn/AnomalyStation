#!/bin/sh
# M4a P7: the interaction shots (docs/ai/specs/apps.md 2.12): the hover highlight with its screentip, the radial open, the HUD hands and the
# slots in cursor mode, an open container, a thrown item in flight, the doll with each damage level and a wound, and combat mode on
# (livehud, with an item in each hand: the hand boxes, the bottom slots in the hotbar's gap and the hint strip over them; three alerts as chips by
# the bare vitals at the right edge; tg's combat toggle in the corner); the wheel with 3, 8 and 20 entries (radial3, radial8, radial20: the shot's own
# entries, the second aimed), the inventory's wheel on the held toolbox (invwheel), the "Things here" grid of twelve things and its item's wheel (things,
# thingswheel), and the Tab inventory's Nearby panel with three items and with enough to stop at a backpack's panel and scroll (nearby3,
# nearbyscroll). RESOLUTION (1280x720) sets the window's size; ANOMALY_SHOT_RADIAL_SCALE (50 to 200) the wheels' and the grid's size option.
# ANOMALY_SHOT_THEME=<id> (graphite-ember) takes them in that
# interface theme.
# Each opens a window for a few seconds.
#
#   godot/tools/interaction-shots.sh OUTDIR
#
# ANOMALY_SHOT scripts the scene's own code paths after the start (aim at the toolbox, click, hold the right button, Tab, a screen click on the hand
# box); ANOMALY_FAKE_INVENTORY=1 turns on the fake server's version-4 script; ANOMALY_FAKE_THROW_TICKS slows the thrown item to a tile every N ticks.
# GODOT overrides the Godot 4.7.2 mono binary. The icons must be converted (tools/convert-tg.sh does that).
set -eu
project=$(cd "$(dirname "$0")/.." && pwd)
out=${1:?usage: interaction-shots.sh OUTDIR}
mkdir -p "$out"
. "$project/tools/export-common.sh"
GODOT=$(find_godot)
shot() {
    name=$1
    at=$2
    echo "== $name to $out/$name.png (opens a window)"
    ANOMALY_FAKE_INVENTORY=1 ANOMALY_SHOT=$name ANOMALY_FAKE_THROW_TICKS=${THROW_TICKS:-1} "$GODOT" --path "$project" --resolution "${RESOLUTION:-1280x720}" -- --fake-server --fake-bots=0 --seed=3 \
        --keys=1:F3+,1.1:F3- --screenshot-after="$at","$out/$name.png"
    test -s "$out/$name.png" || { echo "interaction-shots: no screenshot written" >&2; exit 1; }
}
shot hover 2.6
shot radial 3.2
shot radial3 3.4
shot radial8 3.4
shot radial20 3.4
shot invwheel 3.5
shot things 3.0
shot thingswheel 3.4
shot nearby3 3.0
shot nearbyscroll 3.2
shot hud 3.4
shot container 3.8
THROW_TICKS=6 shot throw 4.1
shot livehud 3.6
echo "interaction-shots: OK"
