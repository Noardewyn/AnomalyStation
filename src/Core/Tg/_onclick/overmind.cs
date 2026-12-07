// Translated from tgstation (snapshot 1d99bd7f): code/_onclick/overmind.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the blob B3): the overmind's clicks. A left click expands the blob onto the clicked tile or attacks what is on
// it, Ctrl makes a strong blob (a reflective one on a strong blob), Alt removes a blob, a middle click rallies the spores.

// Blob Overmind Controls

// tg: code/_onclick/overmind.dm:4
public partial class mob_eye_blob : mob_eye
{
    // tg: code/_onclick/overmind.dm:4
    public override async DmTask ClickOn(atom A = null, object @params = null) //Expand blob
    {
        DmList modifiers = params2list(@params);
        if (Dm.truthy(LAZYACCESS(modifiers, MIDDLE_CLICK)))
        {
            MiddleClickOn(A, @params);
            return;
        }
        if (Dm.truthy(LAZYACCESS(modifiers, SHIFT_CLICK)))
        {
            await ShiftClickOn(A);
            return;
        }
        if (Dm.truthy(LAZYACCESS(modifiers, ALT_CLICK)))
        {
            blob_click_alt(A);
            return;
        }
        if (Dm.truthy(LAZYACCESS(modifiers, CTRL_CLICK)))
        {
            await CtrlClickOn(A);
            return;
        }
        turf target_turf = get_turf(A) as turf;
        if (target_turf != null)
            await expand_blob(target_turf);
    }

    // tg: code/_onclick/overmind.dm:22
    public override object MiddleClickOn(atom A = null, object @params = null) //Rally spores
    {
        object dot = base.MiddleClickOn(A, @params);
        turf target_turf = get_turf(A) as turf;
        if (target_turf != null)
            rally_spores(target_turf);
        return dot;
    }

    // tg: code/_onclick/overmind.dm:28
    public override async DmTask CtrlClickOn(atom A = null) //Create a shield
    {
        turf target_turf = get_turf(A) as turf;
        if (target_turf != null)
            create_shield(target_turf);
        await DmTask.CompletedTask;
    }

    // tg: code/_onclick/overmind.dm:33
    public virtual void blob_click_alt(atom clicked_on = null) //Remove a blob
    {
        turf target_turf = get_turf(clicked_on) as turf;
        if (target_turf != null)
            remove_blob(target_turf);
    }
}
