// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/_common/antag_spawner.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/_common/antag_spawner.dm:17
public partial class obj_item_antag_spawner_contract : obj_item_antag_spawner
{
    // tg: code/modules/antagonists/_common/antag_spawner.dm:24
    public override async DmTask<object> can_interact(mob user = null, float? require_adjacent_turf = null)
    {
        var result = await base.can_interact(user, require_adjacent_turf);
        if (!Dm.truthy(result))
            return FALSE;
        if (!Dm.truthy(polling))
            return result;
        balloon_alert(user, I18n.T("already calling an apprentice!"));
        return FALSE;
    }

    // tg: code/modules/antagonists/_common/antag_spawner.dm:32
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
            await Dm.@new<datum_tgui>(user, this, "ApprenticeContract", name).open();
        return null;
    }

    // tg: code/modules/antagonists/_common/antag_spawner.dm:38
    public override object ui_state(mob user = null) => Dm.truthy(used) ? GLOB.never_state : GLOB.default_state;

    // tg: code/modules/antagonists/_common/antag_spawner.dm:43
    public override async DmTask<object> ui_assets(mob user = null)
    {
        await base.ui_assets(user);
        // list(get_asset_datum(/datum/asset/simple/contracts)): the asset transport is the client's (DV44)
        return Dm.list();
    }

    // tg: code/modules/antagonists/_common/antag_spawner.dm:49
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        var result = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(result) || !Dm.eq(action, "buy") || Dm.truthy(used) || Dm.truthy(polling) || ui?.user is not mob_living_carbon_human teacher)
            return result;
        var school = @params?["school"];
        if (!Dm.@in(school, Dm.list(APPRENTICE_DESTRUCTION, APPRENTICE_BLUESPACE, APPRENTICE_ROBELESS, APPRENTICE_HEALING)))
            return result;
        Waiting.Detach(poll_for_student(teacher, school));
        SStgui.close_uis(this);
        return result;
    }

    // tg: code/modules/antagonists/_common/antag_spawner.dm:63
    public virtual async DmTask poll_for_student(mob_living_carbon_human teacher, object school)
    {
        balloon_alert(teacher, I18n.T("contacting apprentice..."));
        polling = TRUE;
        var chosen = await SSpolling.poll_ghosts_for_target(I18n.T("Do you want to play as []'s [] apprentice?", teacher, school),
            check_jobban: ROLE_WIZARD_MIDROUND, role: ROLE_WIZARD_MIDROUND, poll_time: 150, checked_target: this,
            alert_pic: typeof(obj_item_clothing_head_wizard_red), jump_target: this, role_name_text: "wizard apprentice",
            chat_text_border_icon: typeof(obj_item_clothing_head_wizard_red)) as mob;
        polling = FALSE;
        if (chosen == null)
        {
            to_chat(teacher, span_warning(I18n.T("Unable to reach your apprentice! You can either attack the spellbook with the contract to refund your points, or wait and try again later.")));
            return;
        }
        if (QDELETED(this) || Dm.truthy(used))
            return;
        used = TRUE;
        await spawn_antag(chosen.client, get_turf(this) as turf, school, teacher.mind);
    }

    // tg: code/modules/antagonists/_common/antag_spawner.dm:76
    public override async DmTask spawn_antag(client C = null, turf T = null, object kind = null, datum_mind user = null)
    {
        Dm.@new<obj_effect_particle_effect_fluid_smoke>(T);
        var body = Dm.@new<mob_living_carbon_human>(T);
        C.prefs.safe_transfer_prefs_to(body, is_antag: TRUE);
        body.PossessByPlayer(C.key);
        var apprentice = Dm.@new<datum_antagonist_wizard_apprentice>();
        apprentice.master = user;
        apprentice.school = Dm.str(kind);
        if (user.has_antag_datum(typeof(datum_antagonist_wizard)) is datum_antagonist_wizard master)
        {
            if (master.wiz_team == null)
                master.create_wiz_team();
            apprentice.wiz_team = master.wiz_team;
            await master.wiz_team.add_member(body.mind);
        }
        await body.mind.add_antag_datum(apprentice);
        body.mind.set_assigned_role(SSjob.get_job_type(typeof(datum_job_wizard_apprentice)) as datum_job);
        Dm.output_to(body, sound(Dm.resource("sound/effects/magic.ogg")));
    }
}

// tg: code/modules/antagonists/_common/antag_spawner.dm:256
public partial class obj_item_antag_spawner_slaughter_demon : obj_item_antag_spawner
{
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        if (!Dm.truthy(is_station_level(user.z)))
        {
            to_chat(user, span_warning(I18n.T("You should probably wait until you reach the station.")));
            return null;
        }
        if (Dm.truthy(used))
            return null;
        var demon_name = Dm.initial(demon_type, (mob m) => m.name);
        var chosen = await SSpolling.poll_ghosts_for_target(check_jobban: ROLE_SENTIENCE, role: ROLE_SENTIENCE,
            poll_time: 50, checked_target: this, alert_pic: demon_type, jump_target: this, role_name_text: demon_name) as mob;
        if (chosen == null)
        {
            to_chat(user, span_warning(I18n.T("The bottle's contents usually pop and boil constantly, but right now they're eerily still and calm. Perhaps you should try again later.")));
            return null;
        }
        if (Dm.truthy(used) || QDELETED(this))
            return null;
        used = TRUE;
        user.log_message(Dm.text("has summoned forth the [] (played by []) using a [].", demon_name, key_name(chosen), name), LOG_GAME);
        await spawn_antag(chosen.client, get_turf(this) as turf, demon_name, user.mind);
        to_chat(user, shatter_msg);
        to_chat(user, veil_msg);
        playsound(user.loc, Dm.resource("sound/effects/glass/glassbr1.ogg"), 100, TRUE);
        qdel(this);
        return null;
    }

    // tg: code/modules/antagonists/_common/antag_spawner.dm:286
    public override DmTask spawn_antag(client C = null, turf T = null, object kind = null, datum_mind user = null)
    {
        var spawned = (mob_living_basic_demon)Dm.@new(demon_type, T);
        Dm.@new<obj_effect_dummy_phased_mob_blood>(T, spawned);
        spawned.PossessByPlayer(C.key);
        return DmTask.CompletedTask;
    }
}
