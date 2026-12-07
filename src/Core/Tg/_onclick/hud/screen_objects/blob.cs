// Translated from tgstation (snapshot 1d99bd7f): code/_onclick/hud/screen_objects/blob.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the blob B3): the overmind's HUD buttons, with their tooltips in tg's blob theme. The blobbernaut button calls
// create_blobbernaut, which waits for the blob's minions (B5, a row of docs/ai/specs/live-partial.txt). The var blocks are
// generated (D111).

// tg: code/_onclick/hud/screen_objects/blob.dm:1
public partial class atom_movable_screen_blob : atom_movable_screen
{
    // tg: code/_onclick/hud/screen_objects/blob.dm:5
    public override async DmTask MouseEntered(object location = null, object control = null, object @params = null)
    {
        await base.MouseEntered(location, control, @params);
        openToolTip(usr, this, @params, title: name, content: desc, theme: "blob");
    }

    // tg: code/_onclick/hud/screen_objects/blob.dm:9
    public override void MouseExited(object location = null, object control = null, object @params = null)
    {
        closeToolTip(usr);
    }
}

// tg: code/_onclick/hud/screen_objects/blob.dm:12
public partial class atom_movable_screen_blob_jump_to_node : atom_movable_screen_blob
{
    // tg: code/_onclick/hud/screen_objects/blob.dm:18
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (!isovermind(usr))
            return FALSE;
        mob_eye_blob blob = usr as mob_eye_blob;
        await blob.jump_to_node();
        return null;
    }
}

// tg: code/_onclick/hud/screen_objects/blob.dm:24
public partial class atom_movable_screen_blob_jump_to_core : atom_movable_screen_blob
{
    // tg: code/_onclick/hud/screen_objects/blob.dm:30
    public override async DmTask MouseEntered(object location = null, object control = null, object @params = null)
    {
        if (hud?.mymob != null && isovermind(hud.mymob))
        {
            mob_eye_blob B = hud.mymob as mob_eye_blob;
            if (!Dm.truthy(B.placed))
            {
                name = I18n.T("Place Blob Core");
                desc = I18n.T("Attempt to place your blob core at this location.");
            }
            else
            {
                name = Dm.initial(this, (atom_movable_screen_blob_jump_to_core p) => p.name);
                desc = Dm.initial(this, (atom_movable_screen_blob_jump_to_core p) => p.desc);
            }
        }
        await base.MouseEntered(location, control, @params);
    }

    // tg: code/_onclick/hud/screen_objects/blob.dm:41
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (!isovermind(usr))
            return FALSE;
        mob_eye_blob blob = usr as mob_eye_blob;
        if (!Dm.truthy(blob.placed))
            await blob.place_blob_core(BLOB_NORMAL_PLACEMENT);
        await blob.transport_core();
        return null;
    }
}

// tg: code/_onclick/hud/screen_objects/blob.dm:49
public partial class atom_movable_screen_blob_blobbernaut : atom_movable_screen_blob
{
    // tg: code/_onclick/hud/screen_objects/blob.dm:56
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        name = I18n.T("Produce Blobbernaut ([])", BLOBMOB_BLOBBERNAUT_RESOURCE_COST);
        desc = I18n.T("Produces a strong, smart blobbernaut from a factory blob for [] resources.<br>The factory blob used will become fragile and unable to produce spores.", BLOBMOB_BLOBBERNAUT_RESOURCE_COST);
        return dot;
    }

    // tg: code/_onclick/hud/screen_objects/blob.dm:61
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (!isovermind(usr))
            return FALSE;
        mob_eye_blob blob = usr as mob_eye_blob;
        await blob.create_blobbernaut();
        return null;
    }
}

// tg: code/_onclick/hud/screen_objects/blob.dm:67
public partial class atom_movable_screen_blob_resource_blob : atom_movable_screen_blob
{
    // tg: code/_onclick/hud/screen_objects/blob.dm:74
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        name = I18n.T("Produce Resource Blob ([])", BLOB_STRUCTURE_RESOURCE_COST);
        desc = I18n.T("Produces a resource blob for [] resources.<br>Resource blobs will give you resources every few seconds.", BLOB_STRUCTURE_RESOURCE_COST);
        return dot;
    }

    // tg: code/_onclick/hud/screen_objects/blob.dm:79
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (!isovermind(usr))
            return FALSE;
        mob_eye_blob blob = usr as mob_eye_blob;
        blob.create_special(BLOB_STRUCTURE_RESOURCE_COST, typeof(obj_structure_blob_special_resource), BLOB_RESOURCE_MIN_DISTANCE, TRUE);
        return null;
    }
}

// tg: code/_onclick/hud/screen_objects/blob.dm:85
public partial class atom_movable_screen_blob_node_blob : atom_movable_screen_blob
{
    // tg: code/_onclick/hud/screen_objects/blob.dm:91
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        name = I18n.T("Produce Node Blob ([])", BLOB_STRUCTURE_NODE_COST);
        desc = I18n.T("Produces a node blob for [] resources.<br>Node blobs will expand and activate nearby resource and factory blobs.", BLOB_STRUCTURE_NODE_COST);
        return dot;
    }

    // tg: code/_onclick/hud/screen_objects/blob.dm:96
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (!isovermind(usr))
            return FALSE;
        mob_eye_blob blob = usr as mob_eye_blob;
        blob.create_special(BLOB_STRUCTURE_NODE_COST, typeof(obj_structure_blob_special_node), BLOB_NODE_MIN_DISTANCE, FALSE);
        return null;
    }
}

// tg: code/_onclick/hud/screen_objects/blob.dm:102
public partial class atom_movable_screen_blob_factory_blob : atom_movable_screen_blob
{
    // tg: code/_onclick/hud/screen_objects/blob.dm:108
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        name = I18n.T("Produce Factory Blob ([])", BLOB_STRUCTURE_FACTORY_COST);
        desc = I18n.T("Produces a factory blob for [] resources.<br>Factory blobs will produce spores every few seconds.", BLOB_STRUCTURE_FACTORY_COST);
        return dot;
    }

    // tg: code/_onclick/hud/screen_objects/blob.dm:113
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (!isovermind(usr))
            return FALSE;
        mob_eye_blob blob = usr as mob_eye_blob;
        blob.create_special(BLOB_STRUCTURE_FACTORY_COST, typeof(obj_structure_blob_special_factory), BLOB_FACTORY_MIN_DISTANCE, TRUE);
        return null;
    }
}

// tg: code/_onclick/hud/screen_objects/blob.dm:119
public partial class atom_movable_screen_blob_readapt_strain : atom_movable_screen_blob
{
    // tg: code/_onclick/hud/screen_objects/blob.dm:126
    public override async DmTask MouseEntered(object location = null, object control = null, object @params = null)
    {
        if (hud?.mymob != null && isovermind(hud.mymob))
        {
            mob_eye_blob B = hud.mymob as mob_eye_blob;
            if (Dm.truthy(B.free_strain_rerolls))
            {
                name = I18n.T("[] (FREE)", Dm.initial(this, (atom_movable_screen_blob_readapt_strain p) => p.name));
                desc = I18n.T("Randomly rerolls your strain for free.");
            }
            else
            {
                name = I18n.T("[] ([])", Dm.initial(this, (atom_movable_screen_blob_readapt_strain p) => p.name), BLOB_POWER_REROLL_COST);
                desc = I18n.T("Allows you to choose a new strain from [] random choices for [] resources.", BLOB_POWER_REROLL_CHOICES, BLOB_POWER_REROLL_COST);
            }
        }
        await base.MouseEntered(location, control, @params);
    }

    // tg: code/_onclick/hud/screen_objects/blob.dm:137
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (isovermind(usr))
        {
            mob_eye_blob B = usr as mob_eye_blob;
            await B.strain_reroll();
        }
        return null;
    }
}

// tg: code/_onclick/hud/screen_objects/blob.dm:142
public partial class atom_movable_screen_blob_relocate_core : atom_movable_screen_blob
{
    // tg: code/_onclick/hud/screen_objects/blob.dm:149
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        name = I18n.T("Relocate Core ([])", BLOB_POWER_RELOCATE_COST);
        desc = I18n.T("Swaps a node and your core for [] resources.", BLOB_POWER_RELOCATE_COST);
        return dot;
    }

    // tg: code/_onclick/hud/screen_objects/blob.dm:154
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (isovermind(usr))
        {
            mob_eye_blob B = usr as mob_eye_blob;
            await B.relocate_core();
        }
        return null;
    }
}
