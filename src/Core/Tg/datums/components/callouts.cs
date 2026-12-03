// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/callouts.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the callouts (a shift-middle-click shows a radial of markers instead of a point; the marker is a coloured
// point visual over the clicked tile). The var blocks are generated (D111).

/// Component that allows its owner/owner's wearer to use callouts system - their pointing is replaced with a fancy radial which allows them to summon glowing markers
// tg: code/datums/components/callouts.dm:5
public partial class datum_component_callouts : datum_component
{
    // tg: code/datums/components/callouts.dm:1-2  #define CALLOUT_TIME (5 SECONDS), CALLOUT_COOLDOWN 3 SECONDS (file-local)
    public const float CALLOUT_TIME = 5 * SECONDS;
    private const float CALLOUT_COOLDOWN = 3 * SECONDS;

    /// List of all callout options: tg's var/static/list/callout_options = typecacheof(subtypesof(/datum/callout_option)),
    /// the same list every time (rules 10.6: a pure value, made where it is read)
    private static DmList callout_options() => typecacheof(subtypesof(typeof(datum_callout_option))) as DmList;

    // tg: code/datums/components/callouts.dm:23
    [DmParams("item_slot", "voiceline", "radio_prefix", "examine_text", "active")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object item_slot = Dm.arg(__extra, 0);
        object voiceline = Dm.arg(__extra, 1) ?? FALSE;
        object radio_prefix = Dm.arg(__extra, 2);
        object examine_text = Dm.arg(__extra, 3);
        object active = Dm.arg(__extra, 4) ?? TRUE;
        if (!isitem(parent) && !ismob(parent))
            return COMPONENT_INCOMPATIBLE;
        this.item_slot = item_slot;
        this.voiceline = Dm.num(voiceline);
        this.radio_prefix = radio_prefix;
        this.examine_text = examine_text;
        this.active = Dm.num(active);

        if (ismob(parent))
        {
            cur_user = (mob)parent;
            return null;
        }

        atom atom_parent = (atom)parent;

        if (!ismob(atom_parent.loc))
            return null;

        mob user = (mob)atom_parent.loc;
        if (item_slot != null && !Dm.eq(user.get_item_by_slot(item_slot), parent))
            return null;

        RegisterSignal(atom_parent.loc, COMSIG_MOB_CLICKON, nameof(on_click));
        cur_user = (mob)atom_parent.loc;
        return null;
    }

    // tg: code/datums/components/callouts.dm:48
    public override object Destroy(float? force = null)
    {
        cur_user = null;
        return base.Destroy(force);
    }

    // tg: code/datums/components/callouts.dm:52
    public override async DmTask RegisterWithParent()
    {
        RegisterSignal(parent, COMSIG_MOB_CLICKON, nameof(on_click));
        RegisterSignal(parent, COMSIG_ITEM_EQUIPPED, nameof(on_equipped));
        RegisterSignal(parent, COMSIG_ITEM_DROPPED, nameof(on_dropped));
        RegisterSignal(parent, COMSIG_ATOM_EXAMINE, nameof(on_examines));
        RegisterSignal(parent, COMSIG_CLICK_CTRL, nameof(on_ctrl_click));
    }

    // tg: code/datums/components/callouts.dm:59
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, Dm.list(COMSIG_MOB_CLICKON, COMSIG_ITEM_EQUIPPED, COMSIG_ITEM_DROPPED, COMSIG_ATOM_EXAMINE, COMSIG_CLICK_CTRL));
    }

    // tg: code/datums/components/callouts.dm:62
    [SignalHandler]
    public virtual void on_ctrl_click(datum source = null, mob_living user = null)
    {
        if (!isitem(parent))
            return;

        if (Dm.truthy(user.incapacitated))
            return;

        obj_item item_parent = (obj_item)parent;
        active = Dm.num(!Dm.truthy(active));
        item_parent.balloon_alert(user, Dm.truthy(active) ? I18n.T("callouts enabled") : I18n.T("callouts disabled"));
    }

    // tg: code/datums/components/callouts.dm:75
    [SignalHandler]
    public virtual void on_equipped(datum source = null, mob equipper = null, object slot = null)
    {
        if (Dm.truthy(Dm.bitand(item_slot, slot)))
        {
            RegisterSignal(equipper, COMSIG_MOB_CLICKON, nameof(on_click));
            cur_user = equipper;
        }
        else if (cur_user == equipper)
        {
            UnregisterSignal(cur_user, COMSIG_MOB_CLICKON);
            cur_user = null;
        }
    }

    // tg: code/datums/components/callouts.dm:85
    [SignalHandler]
    public virtual void on_dropped(datum source = null, mob user = null)
    {
        if (cur_user == user)
        {
            UnregisterSignal(cur_user, COMSIG_MOB_CLICKON);
            cur_user = null;
        }
    }

    // tg: code/datums/components/callouts.dm:92
    [SignalHandler]
    public virtual void on_examines(mob source = null, mob user = null, DmList examine_list = null)
    {
        if (examine_text != null)
            Dm.append(ref examine_list, examine_text);
    }

    // tg: code/datums/components/callouts.dm:97
    [SignalHandler]
    public virtual object on_click(mob user = null, atom clicked_atom = null, DmList modifiers = null)
    {
        if (!Dm.truthy(LAZYACCESS(modifiers, SHIFT_CLICK)) || !Dm.truthy(LAZYACCESS(modifiers, MIDDLE_CLICK)))
            return null;

        if (Dm.truthy(user.incapacitated))
            return null;

        if (!Dm.truthy(active))
            return null;

        if (!(callout_cooldown <= world.time)) // COOLDOWN_FINISHED (__DEFINES/cooldowns.dm:113), inline
        {
            clicked_atom.balloon_alert(user, I18n.T("callout is on cooldown!"));
            return COMSIG_MOB_CANCEL_CLICKON;
        }

        Waiting.Detach(callout_picker(user, clicked_atom)); // INVOKE_ASYNC(src, PROC_REF(callout_picker), user, clicked_atom)
        return COMSIG_MOB_CANCEL_CLICKON;
    }

    // tg: code/datums/components/callouts.dm:115
    public virtual async DmTask callout_picker(mob user = null, atom clicked_atom = null)
    {
        DmList callout_items = Dm.list();
        foreach (object callout_option in Dm.each(callout_options()))
            callout_items[callout_option] = image(icon: Dm.resource("icons/hud/radial.dmi"), icon_state: Dm.initial(callout_option as Type, (datum_callout_option o) => o.icon_state));

        Type selection = await show_radial_menu(user, get_turf(clicked_atom) as atom, callout_items, button_animation_flags: NONE, click_on_hover: TRUE, user_space: TRUE) as Type;
        if (selection == null)
            return;

        callout_cooldown = world.time + CALLOUT_COOLDOWN; // COOLDOWN_START (__DEFINES/cooldowns.dm:111), inline
        obj_effect_temp_visual_point_callout callout = await user.point_at(clicked_atom, TRUE, typeof(obj_effect_temp_visual_point_callout)) as obj_effect_temp_visual_point_callout;
        callout?.set_callout(user, selection);
        user.SEND_SIGNAL(COMSIG_MOB_CREATED_CALLOUT, Dm.list(user, selection, clicked_atom));
        if (Dm.truthy(voiceline))
            await user.say(Dm.str(radio_prefix != null ? radio_prefix : "") + Dm.str(Dm.initial(selection, (datum_callout_option o) => o.voiceline)), forced: this);
    }
}

// tg: code/datums/components/callouts.dm:133
public partial class obj_effect_temp_visual_point_callout : obj_effect_temp_visual_point
{
    // tg: code/datums/components/callouts.dm:139
    public virtual void set_callout(mob creator = null, Type callout = null)
    {
        if (creator == null)
            return;
        icon_state = Dm.initial(callout, (datum_callout_option o) => o.icon_state);
        color = colorize_string(creator.get_voice(), 2, 0.9f);
        update_appearance();
    }
}
