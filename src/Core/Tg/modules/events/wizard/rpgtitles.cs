// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/rpgtitles.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/rpgtitles.dm:11
public partial class datum_round_event_wizard_rpgtitles : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/rpgtitles.dm:11
    public override async DmTask<object> start()
    {
        GLOB.rpgtitle_controller = Dm.@new<datum_rpgtitle_controller>();
        return null;
    }
}

// tg: code/modules/events/wizard/rpgtitles.dm:15
public partial class datum_controller_global_vars : datum_controller
{
    public datum_rpgtitle_controller rpgtitle_controller;
}

// tg: code/modules/events/wizard/rpgtitles.dm:21
public partial class datum_rpgtitle_controller : datum
{
    // tg: code/modules/events/wizard/rpgtitles.dm:19
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        RegisterSignal(SSdcs, COMSIG_GLOB_CREWMEMBER_JOINED, nameof(on_crewmember_join));
        RegisterSignal(SSdcs, COMSIG_GLOB_MOB_LOGGED_IN, nameof(on_mob_login));
        handle_current_jobs();
    }

    // tg: code/modules/events/wizard/rpgtitles.dm:25
    public override object Destroy(float? force = null)
    {
        UnregisterSignal(SSdcs, Dm.list(COMSIG_GLOB_CREWMEMBER_JOINED, COMSIG_GLOB_MOB_LOGGED_IN));
        return base.Destroy(force);
    }

    // tg: code/modules/events/wizard/rpgtitles.dm:30
    [SignalHandler]
    public void on_mob_login(datum source, mob new_login)
    {
        if (new_login is mob_living living && living.stat != DEAD && !Dm.truthy(living.maptext))
            on_crewmember_join(source, living, living.mind?.assigned_role?.title);
    }

    // tg: code/modules/events/wizard/rpgtitles.dm:38
    [SignalHandler]
    public void on_crewmember_join(datum source, mob_living new_crewmember, object rank)
    {
        var job = SSjob.get_job(rank) as datum_job;
        new_crewmember.maptext_height = max(new_crewmember.maptext_height, 32);
        new_crewmember.maptext_width = max(new_crewmember.maptext_width, 112);
        new_crewmember.maptext_x = -38 - new_crewmember.base_pixel_x;
        new_crewmember.maptext_y = -32;
        var biotype_titles = Dm.list(null, null, Dm.list("Mechanical", "Robot"), Dm.list("Reanimated", "Undead"),
            Dm.list("Bipedal", "Humanoid"), Dm.list("Insectile", "Bug"), Dm.list("Beastly", "Beast"), Dm.list("Monstrous", "Megafauna"),
            Dm.list("Reptilian", "Lizard"), Dm.list("Paranormal", "Spirit"), Dm.list("Flowering", "Plant"));
        string title = "";
        if (!isanimal_or_basicmob(new_crewmember))
            title = Dm.str(Dm.truthy(job?.rpg_title) ? job.rpg_title : job?.title);
        else
        {
            var applicable = Dm.list();
            for (int position = 0; position <= 10; position++)
                if (Dm.truthy(Dm.bitand(new_crewmember.mob_biotypes, 1 << position)) && biotype_titles[position + 1] is DmList pair)
                    applicable.Add(Dm.list(pair));
            if (applicable.len == 0)
                applicable.Add(null, "Anomaly");
            applicable = (DmList)shuffle(applicable);
            for (int i = 1; i <= applicable.len; i++)
                title += Dm.str((applicable[i] as DmList)?[i == applicable.len ? 2 : 1]) + (i == applicable.len ? "" : " ");
        }
        var color = Dm.truthy(new_crewmember.chat_color) ? new_crewmember.chat_color : rgb(rand(100,255), rand(100,255), rand(100,255));
        new_crewmember.maptext = MAPTEXT_TINY_UNICODE(Dm.text("<span style='text-align: center; vertical-align: top; -dm-text-outline: 1px #0005'><span style='color: []'>Level [] []</span></span>", color, rand(1,100), title));
        if (!Dm.truthy(Dm.bitand(job?.job_flags, JOB_CREW_MEMBER)) || new_crewmember.get_idcard() is not obj_item_card_id card)
            return;
        card.name = I18n.T("adventuring license");
        card.desc = I18n.T("A written license from the adventuring guild. You're good to go!");
        card.icon_state = "card_rpg";
        card.assignment = job.rpg_title;
        if (card is obj_item_card_id_advanced advanced)
            advanced.assigned_icon_state = "rpg_assigned";
        card.update_label();
        Waiting.NoSleep(card.update_icon());
    }

    // tg: code/modules/events/wizard/rpgtitles.dm:117
    public void handle_current_jobs()
    {
        foreach (var player in Dm.each<mob_living>(GLOB.alive_player_list))
            on_crewmember_join(SSdcs, player, player.mind?.assigned_role?.title);
    }
}
