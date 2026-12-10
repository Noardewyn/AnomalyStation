// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/neutral_quirks/thanatorenasia.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/neutral_quirks/thanatorenasia.dm:1
public partial class datum_quirk_death_dnr_poll : datum_quirk
{
    // tg: code/datums/quirks/neutral_quirks/thanatorenasia.dm:23
    public override async DmTask add_unique(client client_source = null)
    {
        await base.add_unique(client_source);
        RegisterSignal(quirk_holder, COMSIG_LIVING_DNR, nameof(mob_died));
    }

    // tg: code/datums/quirks/neutral_quirks/thanatorenasia.dm:27
    public override async DmTask remove(params object[] __extra)
    {
        await base.remove(__extra);
        UnregisterSignal(quirk_holder, COMSIG_LIVING_DNR);
    }

    // tg: code/datums/quirks/neutral_quirks/thanatorenasia.dm:31
    [SignalHandler]
    public virtual void mob_died(mob_living source = null, mob_dead_observer dnring = null)
    {
        string whomst = Dm.str(source.real_name);
        bool workable_job = source.mind != null && !is_unassigned_job(source.mind.assigned_role);
        if (workable_job)
            whomst += I18n.T("? Job: []", span_notice(Dm.str(source.mind.assigned_role.title)));
        if (Dm.truthy(length(source.mind?.get_special_roles())))
            whomst += I18n.T("[] Status: []", workable_job ? "," : "?", span_boldnotice(Dm.str(english_list(source.mind?.get_special_roles() as DmList))));

        Waiting.NoSleep(source.AddComponent(typeof(datum_component_ghostrole_on_revive),
            Dm.named("refuse_revival_if_failed", TRUE),
            Dm.named("on_successful_revive", Dm.@new<datum_callback>(this, nameof(on_successful_revive))),
            Dm.named("revive_title", whomst),
            Dm.named("spawn_text", "Deceased Crew"),
            Dm.named("you_are_text", this.you_are_text),
            Dm.named("flavor_text", this.flavor_text),
            Dm.named("important_text", this.important_text)));
        source.log_message(Dm.text("was made ghostrole pollable by [] quirk.", name), LOG_GAME, color: COLOR_PURPLE);
    }

    // tg: code/datums/quirks/neutral_quirks/thanatorenasia.dm:52
    public virtual void on_successful_revive()
    {
        quirk_holder.log_message(Dm.text("has had their body taken over by a ghost due to the [] quirk.", name), LOG_GAME, color: COLOR_PURPLE);
        string welcome_msg = boxed_message(span_notice(I18n.T("<b>[]</b> has <i>[]</i> - you are [] new owner.<br>If you choose to <b>\"Do Not Resuscitate\"</b> upon death, another ghost will take over the body once again.", quirk_holder.real_name, name, quirk_holder.p_their())));
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.to_chat), quirk_holder, welcome_msg), 2 * SECONDS, file: "code/datums/quirks/neutral_quirks/thanatorenasia.dm", line: 56);
    }
}
