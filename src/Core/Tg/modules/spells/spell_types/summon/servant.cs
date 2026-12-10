// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/summon/servant.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The servant summon: granting it polls the ghosts for a servant, who appears in a butler's outfit next to the caster with the
// magic servant's objective; casting it teleports the servant to the caster. The Die of Fate grants its dice kind. The butler's
// outfit (:100) is translated with the outfits.

// tg: code/modules/spells/spell_types/summon/servant.dm:1
public partial class datum_action_cooldown_spell_summon_mob : datum_action_cooldown_spell
{
    // tg: code/modules/spells/spell_types/summon/servant.dm:28
    public override async DmTask<object> Grant(mob grant_to = null, params object[] __extra)
    {
        object dot = await base.Grant(grant_to, __extra);
        owner?.balloon_alert(owner, I18n.T("conjuring a new []...", servant_title));
        // tg sleeps here for the whole poll. Nothing after a grant waits on the servant, and the grant that follows a mind
        // transfer runs from a signal handler that may not sleep, so the poll runs on detached; the order of events is tg's.
        Waiting.Detach(find_servant());
        return dot;
    }

    // tg: code/modules/spells/spell_types/summon/servant.dm:33
    public override async DmTask<object> before_cast(atom cast_on = null)
    {
        object dot = await base.before_cast(cast_on);
        if (!Dm.truthy(selected_summon))
        {
            if (Dm.truthy(summoning_servant))
            {
                owner.balloon_alert(owner, I18n.T("still conjuring!"));
                return SPELL_CANCEL_CAST;
            }
            owner.balloon_alert(owner, I18n.T("conjuring []...", servant_title));
            await find_servant();
            return SPELL_CANCEL_CAST;
        }

        var to_summon = summon_weakref?.resolve() as mob_living;

        if (QDELETED(to_summon))
        {
            to_chat(owner, span_warning(I18n.T("You can't seem to summon your [] - it seems they've vanished from reality, or never existed in the first place...", servant_title)));
            return SPELL_CANCEL_CAST;
        }
        return dot;
    }

    // tg: code/modules/spells/spell_types/summon/servant.dm:49
    public override async DmTask<object> cast(atom cast_on = null)
    {
        object dot = await base.cast(cast_on);

        var to_summon = summon_weakref?.resolve() as mob_living;

        to_summon.visible_message(span_alert(I18n.T("[] suddenly vanishes into thin air!", to_summon)), span_alert(I18n.T("You have been summoned to serve!")), span_hear(I18n.T("You hear something teleport away from nearby, off to serve...")));

        await do_teleport(
            to_summon,
            get_turf(owner) as atom,
            precision: 1,
            asoundin: Dm.resource("sound/effects/magic/wand_teleport.ogg"),
            asoundout: Dm.resource("sound/effects/magic/wand_teleport.ogg"),
            channel: TELEPORT_CHANNEL_MAGIC);
        return dot;
    }

    // tg: code/modules/spells/spell_types/summon/servant.dm:65
    public virtual async DmTask find_servant()
    {
        summoning_servant = TRUE; //If we find a candidate, this stays true and locks in the summoned servant.
        var candidate_list = await SSpolling.poll_ghost_candidates(
            I18n.T("Do you want to play as []?", Dm.text("[] []", span_danger(I18n.T("[]'s", owner.real_name)), span_notice(servant_title))),
            check_jobban: ROLE_WIZARD, role: ROLE_WIZARD, poll_time: 15 * SECONDS, alert_pic: owner, role_name_text: servant_title) as DmList;
        if (candidate_list == null || candidate_list.len == 0)
        {
            summoning_servant = FALSE;
            return;
        }

        var chosen_one = pick(candidate_list) as mob;
        if (chosen_one == null) //Just in case!
        {
            summoning_servant = FALSE;
            return;
        }

        message_admins(Dm.text("[] was spawned as a Magical Servant ([])", ADMIN_LOOKUPFLW(chosen_one), servant_title));
        var spawn_location = get_turf(owner) as turf;
        spawn_location.visible_message(span_userdanger(I18n.T("A Magical [] appears in a cloud of smoke!", servant_title)));
        var human_servant = Dm.@new<mob_living_carbon_human>(spawn_location);
        await human_servant.equipOutfit(typeof(datum_outfit_butler));
        await do_smoke(0, null, spawn_location); // tg's holder is the spell, not an atom; the smoke takes the location given
        human_servant.PossessByPlayer(chosen_one.key);
        summon_weakref = WEAKREF(human_servant) as datum_weakref;

        var servant_mind = Dm.@new<datum_mind>();
        var servant_antagonist = Dm.@new<datum_antagonist_magic_servant>();

        await servant_mind.transfer_to(human_servant);
        servant_antagonist.setup_master(owner);
        await servant_mind.add_antag_datum(servant_antagonist);
        selected_summon = TRUE;
    }
}
