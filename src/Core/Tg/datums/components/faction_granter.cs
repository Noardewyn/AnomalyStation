// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/faction_granter.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the carp-sie plushie's blessing. The var block is generated.

/**
 * ## faction granter component!
 *
 * component attached to items, lets them be used in hand once to add yourself to a certain faction
 * one good example is the chaplain plushie that grants you the carp faction, making you friendly with them.
 */
// tg: code/datums/components/faction_granter.dm:8
public partial class datum_component_faction_granter : datum_component
{
    // tg: code/datums/components/faction_granter.dm:19
    [DmParams("faction_to_grant", "holy_role_required", "grant_message")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object faction_to_grant = Dm.arg(__extra, 0);
        object holy_role_required = Dm.arg(__extra, 1) ?? NONE;
        object grant_message = Dm.arg(__extra, 2);
        object dot = await base.Initialize(Dm.forward(__extra, faction_to_grant, holy_role_required, grant_message));
        if (!isitem(parent))
            return COMPONENT_INCOMPATIBLE;
        if (!Dm.truthy(grant_message)) //Yes we could do this in the init call with default args, but it scares people
            grant_message = I18n.T("You have become friends with []", faction_to_grant);
        this.faction_to_grant = faction_to_grant;
        this.holy_role_required = holy_role_required;
        this.grant_message = grant_message;
        return dot;
    }

    // tg: code/datums/components/faction_granter.dm:28
    public override async DmTask RegisterWithParent()
    {
        RegisterSignal(parent, COMSIG_ITEM_ATTACK_SELF, nameof(on_self_attack));
        RegisterSignal(parent, COMSIG_ATOM_EXAMINE, nameof(on_examine));
    }

    // tg: code/datums/components/faction_granter.dm:32
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, Dm.list(COMSIG_ITEM_ATTACK_SELF, COMSIG_ATOM_EXAMINE));
    }

    ///signal called on parent being examined
    // tg: code/datums/components/faction_granter.dm:36
    [SignalHandler]
    public virtual void on_examine(datum source = null, mob user = null, DmList examine_list = null)
    {
        if (Dm.truthy(used))
            Dm.append(ref examine_list, span_notice(I18n.T("[]'s favor granting power has been used up.", parent)));
        else
            Dm.append(ref examine_list, span_notice(I18n.T("Using [] in your hand will grant you favor with []\\s", parent, faction_to_grant)));
    }

    ///signal called on parent being interacted with in hand
    // tg: code/datums/components/faction_granter.dm:44
    [SignalHandler]
    public virtual void on_self_attack(atom source = null, mob user = null)
    {
        if (Dm.truthy(used))
        {
            to_chat(user, span_warning(I18n.T("The power of [] has been used up!", parent)));
            return;
        }
        if (Dm.num(user.mind?.holy_role) < Dm.num(holy_role_required))
        {
            to_chat(user, span_warning(I18n.T("You are not holy enough to invoke the power of []!", parent)));
            return;
        }

        to_chat(user, grant_message);
        user.add_faction(faction_to_grant);
        used = TRUE;
    }
}
