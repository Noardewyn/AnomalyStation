// Translated from tgstation (snapshot 1d99bd7f): code/modules/tutorials/tutorial_skip.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated. The button's click is COMSIG_SCREEN_ELEMENT_CLICK, which the tutorial listens to.

// tg: code/modules/tutorials/tutorial_skip.dm:1
public partial class atom_movable_screen_tutorial_skip : atom_movable_screen
{
    // tg: code/modules/tutorials/tutorial_skip.dm:12
    [DmParams("mapload", "hud_owner")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        datum_hud hud_owner = Dm.arg<datum_hud>(__extra, 0);
        object dot = base.Initialize(mapload, __extra);
        transform = Dm.matrix(transform).Scale(9, 1);
        skip_text = Dm.@new<atom_movable_screen_tutorial_skip_text>(null, hud_owner);
        Dm.append(vis_contents, skip_text);
        maptext = MAPTEXT_VCR_OSD_MONO(Dm.text("<span style='font-size: 10px; text-align: left'>[]</span>", I18n.T("Remind me later")));
        animate(this, Dm.named("alpha", 245), Dm.named("time", 0.8f * SECONDS), Dm.named("easing", SINE_EASING));
        return dot;
    }

    // tg: code/modules/tutorials/tutorial_skip.dm:21
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref skip_text);
        return base.Destroy(force);
    }
}

// tg: code/modules/tutorials/tutorial_skip.dm:25
public partial class atom_movable_screen_tutorial_skip_text : atom_movable_screen
{
    // tg: code/modules/tutorials/tutorial_skip.dm:35
    [DmParams("mapload", "hud_owner")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        object newtext = MAPTEXT_VCR_OSD_MONO(Dm.text("<span style='font-size: 10px; text-align: left'>[]</span>", I18n.T("Remind me later")));
        animate(this, Dm.named("alpha", 255), Dm.named("time", 0.5f * SECONDS), Dm.named("maptext", newtext));
        return dot;
    }
}
