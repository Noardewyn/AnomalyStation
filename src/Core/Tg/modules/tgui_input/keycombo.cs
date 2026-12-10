// Translated from tgstation (snapshot 1d99bd7f): code/modules/tgui_input/keycombo.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The proc waits like tgui_input_number (number.cs): the window is a tgui window (KeyComboModal, which the client draws
// and which takes the next key pressed with its modifiers in tg's form, "ShiftF") and the client's submit or cancel ends the wait. The
// large and swapped buttons preferences keep their defaults as in the other inputs (GAP, DV161). The var block is generated.

public static partial class GlobalProcs
{
    /**
     * Creates a TGUI window with a key input. Returns the user's response as a full key with modifiers, eg ShiftK.
     *
     * This proc should be used to create windows for key entry that the caller will wait for a response from.
     * If tgui fancy chat is turned off: Will return a normal input.
     *
     * Arguments:
     * * user - The user to show the number input to.
     * * message - The content of the number input, shown in the body of the TGUI window.
     * * title - The title of the number input modal, shown on the top of the TGUI window.
     * * default - The default (or current) key, shown as a placeholder.
     * * timeout - The timeout of the number input, after which the modal will close and qdel itself. Set to zero for no timeout.
     * * ui_state - The TGUI UI state that will be returned in ui_state(). Default: always_state
     */
    // tg: code/modules/tgui_input/keycombo.dm:13
    public static async DmTask<object> tgui_input_keycombo(object user = null, object message = null, object title = null, object @default = null, object timeout = null, datum_ui_state ui_state = null)
    {
        title ??= "Key Input";
        @default ??= 0;
        timeout ??= 0;
        ui_state ??= GLOB.always_state;
        object dot = null;
        if (!Dm.truthy(user))
            user = World.Current.usr;
        if (!istype(user, typeof(mob)))
        {
            if (istype(user, typeof(client)))
            {
                client client = (client)user;
                user = client.mob;
            }
            else
                return null;
        }
        mob user__mob = (mob)user;
        if (user__mob.client == null)
            return null;
        // Client does NOT have tgui_input on: Returns regular input
        // if(!user.client.prefs.read_preference(/datum/preference/toggle/tgui_input)) tg asks with BYOND's input(): DEVIATION(DV1323), the port has no input box, so the tgui window opens either way.
        datum_tgui_input_keycombo key_input = Dm.@new<datum_tgui_input_keycombo>(user__mob, message, title, @default, timeout, ui_state);
        await key_input.ui_interact(user__mob);
        await key_input.wait();
        if (Dm.truthy(key_input))
        {
            dot = key_input.entry;
            qdel(key_input);
        }
        return dot;
    }
}

/**
 * # tgui_input_keycombo
 *
 * Datum used for instantiating and using a TGUI-controlled key input that prompts the user with
 * a message and listens for key presses.
 */
// tg: code/modules/tgui_input/keycombo.dm:41
public partial class datum_tgui_input_keycombo : datum
{
    // tg: code/modules/tgui_input/keycombo.dm:59
    [DmParams("user", "message", "title", "default", "timeout", "ui_state")]
    public override async DmTask New(params object[] __extra)
    {
        object message = Dm.arg(__extra, 1);
        object title = Dm.arg(__extra, 2);
        object @default = Dm.arg(__extra, 3);
        object timeout = Dm.arg(__extra, 4);
        object ui_state = Dm.arg(__extra, 5);
        this.@default = @default;
        this.message = message;
        this.title = title;
        this.state = ui_state as datum_ui_state;
        if (Dm.truthy(timeout))
        {
            this.timeout = timeout;
            start_time = world.time;
            // QDEL_IN(src, timeout) (__DEFINES/qdel.dm:59), inline (rules 11.1 (f))
            _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.qdel), this), Dm.num(timeout), file: "code/modules/tgui_input/keycombo.dm", line: 67);
        }
    }

    // tg: code/modules/tgui_input/keycombo.dm:69
    public override object Destroy(float? force = null)
    {
        SStgui.close_uis(this);
        state = null;
        return base.Destroy(force);
    }

    /**
     * Waits for a user's response to the tgui_input_keycombo's prompt before returning. Returns early if
     * the window was closed by the user.
     */
    // tg: code/modules/tgui_input/keycombo.dm:78
    public virtual async DmTask wait()
    {
        while (!Dm.truthy(entry) && !Dm.truthy(closed) && !QDELETED(this))
            await stoplag(1);
    }

    // tg: code/modules/tgui_input/keycombo.dm:82
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "KeyComboModal");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/tgui_input/keycombo.dm:88
    public override void ui_close(mob user = null)
    {
        base.ui_close(user);
        closed = TRUE;
    }

    // tg: code/modules/tgui_input/keycombo.dm:92
    public override object ui_state(mob user = null)
    {
        return state;
    }

    // tg: code/modules/tgui_input/keycombo.dm:95
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        DmList data = Dm.list();
        data["init_value"] = @default; // Default is a reserved keyword
        data["large_buttons"] = FALSE; // user.client.prefs.read_preference(/datum/preference/toggle/tgui_input_large): GAP, the default
        data["message"] = message;
        data["swapped_buttons"] = TRUE; // user.client.prefs.read_preference(/datum/preference/toggle/tgui_input_swapped): GAP, the default
        data["title"] = title;
        return data;
    }

    // tg: code/modules/tgui_input/keycombo.dm:104
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        if (Dm.truthy(timeout))
            data["timeout"] = Math.Clamp((Dm.num(timeout) - (world.time - Dm.num(start_time)) - 1 * SECONDS) / (Dm.num(timeout) - 1 * SECONDS), 0f, 1f); // CLAMP01 (__DEFINES/maths.dm), inline
        return data;
    }

    // tg: code/modules/tgui_input/keycombo.dm:110
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        switch (action)
        {
            case "submit":
                set_entry(@params["entry"]);
                closed = TRUE;
                SStgui.close_uis(this);
                return TRUE;
            case "cancel":
                closed = TRUE;
                SStgui.close_uis(this);
                return TRUE;
        }
        return dot;
    }

    /**
     * Sets the return value for the tgui_input_keycombo.
     * Arguments:
     * * entry - The value to return.
     */
    // tg: code/modules/tgui_input/keycombo.dm:125
    public virtual void set_entry(object entry = null)
    {
        this.entry = entry;
    }
}
