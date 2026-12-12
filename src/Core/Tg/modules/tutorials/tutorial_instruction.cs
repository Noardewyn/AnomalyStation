// Translated from tgstation (snapshot 1d99bd7f): code/modules/tutorials/tutorial_instruction.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated.

// tg: code/modules/tutorials/tutorial_instruction.dm:1
public partial class atom_movable_screen_tutorial_instruction : atom_movable_screen
{
    // tg: code/modules/tutorials/tutorial_instruction.dm:12
    [DmParams("mapload", "hud_owner", "message", "client")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object message = Dm.arg<object>(__extra, 1);
        client client = Dm.arg<client>(__extra, 2);
        object dot = base.Initialize(mapload, __extra);

        transform = Dm.matrix(transform).Scale(36, 2.5f);

        animate(this, Dm.named("alpha", 245), Dm.named("time", 0.8f * SECONDS), Dm.named("easing", SINE_EASING));

        instruction_text = Dm.@new<atom_movable_screen_tutorial_instruction_text>(this, null, message, client);
        Dm.append(vis_contents, instruction_text);
        return dot;
    }

    // tg: code/modules/tutorials/tutorial_instruction.dm:22
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref instruction_text);

        return base.Destroy(force);
    }

    // tg: code/modules/tutorials/tutorial_instruction.dm:27
    public virtual void change_message(object message = null)
    {
        instruction_text.change_message(message);
    }
}

// tg: code/modules/tutorials/tutorial_instruction.dm:30
public partial class atom_movable_screen_tutorial_instruction_text : atom_movable_screen
{
    // tg: code/modules/tutorials/tutorial_instruction.dm:37
    [DmParams("mapload", "hud_owner", "message", "client")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object message = Dm.arg<object>(__extra, 1);
        client client = Dm.arg<client>(__extra, 2);
        object dot = base.Initialize(mapload, __extra);

        // client?.view_size.getView(): the view's size datum is not made (client/New, client_procs.dm:591), so the client's view itself
        object view = client?.view;
        maptext_width = Dm.truthy(view) ? Dm.num(view_to_pixels(view)[1]) : 480;
        pixel_x = (maptext_width - ICON_SIZE_X) * -0.5f;

        change_message(message);
        return dot;
    }

    // tg: code/modules/tutorials/tutorial_instruction.dm:46
    public virtual void change_message(object message = null)
    {
        message = MAPTEXT_VCR_OSD_MONO(Dm.text("<span style='font-size: 22px; text-align: center'>[]</span>", message));

        animate(this, Dm.named("alpha", 0), Dm.named("time", Dm.truthy(maptext) ? 0.5f * SECONDS : 0), Dm.named("easing", SINE_EASING));
        animate(Dm.named("alpha", 255), Dm.named("time", 0.5f * SECONDS), Dm.named("maptext", message));
    }
}
