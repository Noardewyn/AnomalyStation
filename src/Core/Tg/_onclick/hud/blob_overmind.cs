// Translated from tgstation (snapshot 1d99bd7f): code/_onclick/hud/blob_overmind.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the blob B3): the overmind's HUD, its core's health and its power as maptext and its eight buttons. The var block
// is generated (D111).

// tg: code/_onclick/hud/blob_overmind.dm:1
public partial class datum_hud_blob_overmind : datum_hud
{
    // tg: code/_onclick/hud/blob_overmind.dm:1
    public override async DmTask initialize_screen_objects()
    {
        await base.initialize_screen_objects();
        await add_screen_object(typeof(atom_movable_screen_healths_blob), HUD_MOB_HEALTH, HUD_GROUP_INFO);
        await add_screen_object(typeof(atom_movable_screen_blob_blob_power), HUD_BLOB_POWER_DISPLAY, HUD_GROUP_INFO);
        await add_screen_object(typeof(atom_movable_screen_blob_jump_to_node), HUD_BLOB_JUMP_TO_NODE);
        await add_screen_object(typeof(atom_movable_screen_blob_jump_to_core), HUD_BLOB_JUMP_TO_CORE);
        await add_screen_object(typeof(atom_movable_screen_blob_blobbernaut), HUD_BLOB_BLOBBERNAUT);
        await add_screen_object(typeof(atom_movable_screen_blob_resource_blob), HUD_BLOB_RESOURCES);
        await add_screen_object(typeof(atom_movable_screen_blob_node_blob), HUD_BLOB_NODE, ui_loc: ui_hand_position(RIGHT_HANDS));
        await add_screen_object(typeof(atom_movable_screen_blob_factory_blob), HUD_BLOB_FACTORY, ui_loc: ui_hand_position(LEFT_HANDS));
        await add_screen_object(typeof(atom_movable_screen_blob_readapt_strain), HUD_BLOB_READAPT);
        await add_screen_object(typeof(atom_movable_screen_blob_relocate_core), HUD_BLOB_RELOCATE);
    }
}
