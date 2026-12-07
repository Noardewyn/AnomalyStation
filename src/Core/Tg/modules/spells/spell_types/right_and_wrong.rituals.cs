// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/right_and_wrong.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class datum_controller_global_vars
{
    // tg: code/modules/spells/spell_types/right_and_wrong.dm:5,7
    public datum_summon_things_controller_item summon_guns, summon_magic;
    // tg: code/modules/spells/spell_types/right_and_wrong.dm:9
    public datum_summon_things_controller_spellbook_entry mass_teaching;
}

public static partial class GlobalProcs
{
    // tg: code/modules/spells/spell_types/right_and_wrong.dm:11
    private const float SPECIALIST_MAGIC_PROB = 2;

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:145
    public static async DmTask give_guns(mob_living_carbon_human to_equip = null)
    {
        if (GLOB.summon_guns == null)
            throw Dm.CRASH("give_guns() was called without a summon guns global datum!", "code/modules/spells/spell_types/right_and_wrong.dm", 147);
        if (Dm.eq(to_equip.stat, DEAD) || to_equip.client == null || to_equip.mind == null)
            return;
        if (to_equip.mind.has_antag_datum(typeof(datum_antagonist_wizard)) != null || to_equip.mind.has_antag_datum(typeof(datum_antagonist_survivalist_guns)) != null)
            return;

        if (!Dm.truthy(length(to_equip.mind.antag_datums)) && prob(GLOB.summon_guns.survivor_probability))
        {
            await to_equip.mind.add_antag_datum(typeof(datum_antagonist_survivalist_guns));
            to_equip.log_message("was made into a survivalist by summon guns, and trusts no one!", LOG_ATTACK, color: "red");
        }

        var gun_type = (Type)pick(GLOB.summoned_guns);
        var spawned_gun = await Dm.new_async(gun_type, get_turf(to_equip));
        if (spawned_gun is obj_item_gun gun)
            await gun.unlock();
        playsound(get_turf(to_equip), Dm.resource("sound/effects/magic/summon_guns.ogg"), 50, TRUE);

        var in_hand = await to_equip.put_in_hands((obj_item)spawned_gun);

        to_chat(to_equip, span_warning(I18n.T("\\A [] appears []!", spawned_gun, Dm.truthy(in_hand) ? I18n.T("in your hand") : I18n.T("at your feet"))));
    }

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:170
    public static async DmTask give_magic(mob_living_carbon_human to_equip = null)
    {
        if (GLOB.summon_magic == null)
            throw Dm.CRASH("give_magic() was called without a summon magic global datum!", "code/modules/spells/spell_types/right_and_wrong.dm", 172);
        if (Dm.eq(to_equip.stat, DEAD) || to_equip.client == null || to_equip.mind == null)
            return;
        if (to_equip.mind.has_antag_datum(typeof(datum_antagonist_wizard)) != null || to_equip.mind.has_antag_datum(typeof(datum_antagonist_survivalist_magic)) != null)
            return;

        if (!Dm.truthy(length(to_equip.mind.antag_datums)) && prob(GLOB.summon_magic.survivor_probability))
        {
            await to_equip.mind.add_antag_datum(typeof(datum_antagonist_survivalist_magic));
            to_equip.log_message("was made into a survivalist by summon magic, and trusts no one!", LOG_ATTACK, color: "red");
        }

        var magic_type = (Type)(prob(SPECIALIST_MAGIC_PROB) ? pick(GLOB.summoned_special_magic) : pick(GLOB.summoned_magic));

        var spawned_magic = (obj_item)await Dm.new_async(magic_type, get_turf(to_equip));
        playsound(get_turf(to_equip), Dm.resource("sound/effects/magic/summon_magic.ogg"), 50, TRUE);

        var in_hand = await to_equip.put_in_hands(spawned_magic);

        to_chat(to_equip, span_warning(I18n.T("\\A [] appears []!", spawned_magic, Dm.truthy(in_hand) ? I18n.T("in your hand") : I18n.T("at your feet"))));
        if (Dm.@in(magic_type, GLOB.summoned_special_magic))
            to_chat(to_equip, span_notice(I18n.T("You feel incredibly lucky.")));
    }

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:196
    public static async DmTask summon_ghosts(mob user = null)
    {
        if (Dm.locate_type(typeof(datum_round_event_control_wizard_ghost), SSevents.control) is datum_round_event_control_wizard_ghost ghost_event)
        {
            if (user != null)
            {
                to_chat(user, span_warning(I18n.T("You summoned ghosts!")));
                message_admins(Dm.text("[] summoned ghosts!", ADMIN_LOOKUPFLW(user)));
                user.log_message("summoned ghosts!", LOG_GAME);
            }
            else
            {
                message_admins("Summon Ghosts was triggered!");
                log_game("Summon Ghosts was triggered!");
            }
            await ghost_event.run_event(event_cause: "a wizard's incantation");
        }
        else
        {
            stack_trace("Unable to run summon ghosts, due to being unable to locate the associated event.",
                "code/modules/spells/spell_types/right_and_wrong.dm", 209);
            if (user != null)
                to_chat(user, span_warning(I18n.T("You... try to summon ghosts, but nothing seems to happen. Shame.")));
        }
    }

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:218
    public static void summon_magic(mob user = null, float survivor_probability = 0)
    {
        if (user != null)
        {
            to_chat(user, span_warning(I18n.T("You summoned magic!")));
            message_admins(Dm.text("[] summoned magic!", key_name(user)));
            user.log_message("summoned magic!", LOG_GAME);
        }
        else
        {
            message_admins("Summon Magic was triggered!");
            log_game("Summon Magic was triggered!");
        }

        if (GLOB.summon_magic != null)
            GLOB.summon_magic.survivor_probability = survivor_probability;
        else
            GLOB.summon_magic = Dm.@new<datum_summon_things_controller_item>(survivor_probability, "/proc/" + nameof(give_magic));
        GLOB.summon_magic.equip_all_affected();
    }

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:238
    public static void summon_guns(mob user = null, float survivor_probability = 0)
    {
        if (user != null)
        {
            to_chat(user, span_warning(I18n.T("You summoned guns!")));
            message_admins(Dm.text("[] summoned guns!", key_name(user)));
            user.log_message("summoned guns!", LOG_GAME);
        }
        else
        {
            message_admins("Summon Guns was triggered!");
            log_game("Summon Guns was triggered!");
        }

        if (GLOB.summon_guns != null)
            GLOB.summon_guns.survivor_probability = survivor_probability;
        else
            GLOB.summon_guns = Dm.@new<datum_summon_things_controller_item>(survivor_probability, "/proc/" + nameof(give_guns));
        GLOB.summon_guns.equip_all_affected();
    }
}

public partial class datum_summon_things_controller
{
    // tg: code/modules/spells/spell_types/right_and_wrong.dm:304
    public override DmTask New(params object[] __extra)
    {
        RegisterSignal(SSdcs, COMSIG_GLOB_CREWMEMBER_JOINED, nameof(on_latejoin));
        return DmTask.CompletedTask;
    }

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:307
    public override object Destroy(float? force = null)
    {
        object dot = base.Destroy(force);
        UnregisterSignal(SSdcs, COMSIG_GLOB_CREWMEMBER_JOINED);
        return dot;
    }

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:312
    public virtual bool can_give_to(mob who = null) => who is mob_living_carbon_human;

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:316
    public virtual DmList get_affected_minds()
    {
        var affected = Dm.list();
        foreach (var maybe_affected in Dm.each<datum_mind>(Dm.bitor(get_crewmember_minds(), get_antag_minds())))
        {
            if (!can_give_to(maybe_affected.current))
                continue;
            var affected_turf = get_turf(maybe_affected.current);
            if (!Dm.truthy(is_station_level(affected_turf?.z)) && !Dm.truthy(is_mining_level(affected_turf?.z)))
                continue;
            affected.Add(maybe_affected);
        }
        return affected;
    }

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:330
    [SignalHandler]
    public void on_latejoin(datum source, mob_living new_crewmember, object rank)
    {
        if (!can_give_to(new_crewmember))
            return;

        equip_latejoiner(new_crewmember);
    }

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:339
    public virtual void equip_all_affected() =>
        throw Dm.CRASH(Dm.text("[] did not implement equip_all_affected()!", type), "code/modules/spells/spell_types/right_and_wrong.dm", 340);

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:343
    // (new_crewmember is mob, not tg's declared human: the spellbook controller hands it any living mob, rules 3.3)
    public virtual void equip_latejoiner(mob new_crewmember = null) =>
        throw Dm.CRASH(Dm.text("[] did not implement equip_latejoiner()!", type), "code/modules/spells/spell_types/right_and_wrong.dm", 344);
}

public partial class datum_summon_things_controller_item
{
    // tg: code/modules/spells/spell_types/right_and_wrong.dm:352
    [DmParams("survivor_probability", "give_proc_path")]
    public override async DmTask New(params object[] __extra)
    {
        object survivor_probability = Dm.arg(__extra, 0) ?? 0f;
        object give_proc_path = Dm.arg(__extra, 1);
        await base.New(__extra);
        if (give_proc_path == null)
            throw Dm.CRASH(Dm.text("[] was created without a give_proc_path (the proc that gives people stuff)!", type), "code/modules/spells/spell_types/right_and_wrong.dm", 355);

        this.survivor_probability = Dm.num(survivor_probability);
        this.give_proc_path = give_proc_path;
    }

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:360
    public override void equip_all_affected()
    {
        num_to_give_to_latejoiners += 1;
        foreach (var crewmember_mind in Dm.each<datum_mind>(get_affected_minds()))
            Waiting.Detach(Dm.Call(GLOBAL_PROC, (string)give_proc_path, crewmember_mind.current));
    }

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:365
    public override void equip_latejoiner(mob new_crewmember = null)
    {
        for (int i = 1; i <= num_to_give_to_latejoiners; i++)
            Waiting.Detach(Dm.Call(GLOBAL_PROC, (string)give_proc_path, new_crewmember));
    }
}

public partial class datum_summon_things_controller_spellbook_entry
{
    // tg: code/modules/spells/spell_types/right_and_wrong.dm:380
    [DmParams("entry_type")]
    public override async DmTask New(params object[] __extra)
    {
        object entry_type = Dm.arg(__extra, 0);
        await base.New(__extra);
        if (!ispath(entry_type, typeof(datum_spellbook_entry)))
            throw Dm.CRASH(Dm.text("[] was created with an invalid entry type (must be a spellbook entry typepath)!", type),
                "code/modules/spells/spell_types/right_and_wrong.dm", 383);
        used_entry = (datum_spellbook_entry)Dm.@new((Type)entry_type);
    }

    private readonly HashSet<datum_mind> gambleStudents = new();

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:373
    public override bool can_give_to(mob who = null) => used_entry is datum_spellbook_entry_item ? who is mob_living_carbon_human : who is mob_living;

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:376
    public override DmList get_affected_minds() =>
        (DmList)Dm.bitor(base.get_affected_minds(), get_antag_minds(typeof(datum_antagonist_wizard)));

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:387
    public override void equip_all_affected()
    {
        foreach (var crewmember_mind in Dm.each<datum_mind>(get_affected_minds()))
            Waiting.Detach(grant_entry(crewmember_mind.current));
    }

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:391
    public override void equip_latejoiner(mob new_crewmember = null) => Waiting.Detach(grant_entry(new_crewmember));

    // tg: code/modules/spells/spell_types/right_and_wrong.dm:394
    public async DmTask grant_entry(mob to_who = null)
    {
        // DEVIATION(DV1009): Each eligible mind receives one independent Gamble draw, and only humans draw.
        if (used_entry is datum_spellbook_entry_perks_gamble && (to_who is not mob_living_carbon_human || to_who.mind == null || !gambleStudents.Add(to_who.mind)))
            return;
        // buy_spell's slot types its user as human; tg also passes the other living mobs can_give_to admits, which
        // here learn the entry's spell without the perk's own buy_spell.
        object gained = to_who is mob_living_carbon_human human
            ? await used_entry.buy_spell(human, null, FALSE)
            : await used_entry.grant_learned_spell((mob_living)to_who);
        if (used_entry is datum_spellbook_entry_perks_gamble && !Dm.truthy(gained))
            return;
        if (gained is datum_action_cooldown_spell given_out)
            given_out.spell_requirements = Dm.num(Dm.bitand(given_out.spell_requirements, ~SPELL_REQUIRES_WIZARD_GARB));
    }
}
