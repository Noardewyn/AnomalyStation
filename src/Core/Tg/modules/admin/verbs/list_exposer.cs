// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/list_exposer.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the lists admins read instead of View Variables (bombers, signalers, law changes, DNA, fingerprints), Show Manifest and
// Check AI Laws, with their verbs.

// tg: code/modules/admin/admin_verbs.dm:128  ADMIN_VERB(list_bombers, R_ADMIN, "List Bombers", "Look at all bombs and their likely culprit.", ADMIN_CATEGORY_GAME)
public partial class datum_admin_verb_list_bombers : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.holder.list_bombers(user.mob);
        // BLACKBOX_LOG_ADMIN_VERB("List Bombers"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/admin_verbs.dm:132  ADMIN_VERB(list_signalers, R_ADMIN, "List Signalers", "View all signalers.", ADMIN_CATEGORY_GAME)
public partial class datum_admin_verb_list_signalers : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.holder.list_signalers(user.mob);
        // BLACKBOX_LOG_ADMIN_VERB("List Signalers"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/admin_verbs.dm:144  ADMIN_VERB(list_dna, R_ADMIN, "List DNA", "View DNA.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_list_dna : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        user.holder.list_dna(user.mob);
        // BLACKBOX_LOG_ADMIN_VERB("List DNA"): the blackbox (not translated)
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/admin_verbs.dm:148  ADMIN_VERB(list_fingerprints, R_ADMIN, "List Fingerprints", "View fingerprints.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_list_fingerprints : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        user.holder.list_fingerprints(user.mob);
        // BLACKBOX_LOG_ADMIN_VERB("List Fingerprints"): the blackbox (not translated)
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/admin_verbs.dm:140  ADMIN_VERB(show_manifest, R_ADMIN, "Show Manifest", "View the shift's Manifest.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_show_manifest : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.holder.show_manifest(user.mob);
        // BLACKBOX_LOG_ADMIN_VERB("Show Manifest"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/admin_verbs.dm:136  ADMIN_VERB(list_law_changes, R_ADMIN, "List Law Changes", ...)
public partial class datum_admin_verb_list_law_changes : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.holder.list_law_changes(user.mob);
        // BLACKBOX_LOG_ADMIN_VERB("List Law Changes"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/admin_verbs.dm:513  ADMIN_VERB(check_ai_laws, R_ADMIN, "Check AI Laws", ...)
public partial class datum_admin_verb_check_ai_laws : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        user.holder.output_ai_laws(user.mob);
        await DmTask.CompletedTask;
    }
}

public partial class datum_admins
{
    // tg: code/modules/admin/verbs/list_exposer.dm:3  (the admin to show it to is passed: tg's usr)
    public virtual async DmTask list_bombers(mob user = null)
    {
        user ??= usr;
        if (!Dm.truthy(SSticker.HasRoundStarted()))
        {
            await tgui_alert(user, "The game hasn't started yet!");
            return;
        }
        string data = "<b>Bombing List</b><hr>";
        foreach (object entry in Dm.each(GLOB.bombers))
            data += Dm.text("[]<br>", entry);
        ClientSeam.Browse(user, data, "window=bombers;size=800x500"); // usr << browse(data, "window=bombers;size=800x500")
    }

    // tg: code/modules/admin/verbs/list_exposer.dm:12
    public virtual async DmTask list_signalers(mob user = null)
    {
        user ??= usr;
        if (!Dm.truthy(SSticker.HasRoundStarted()))
        {
            await tgui_alert(user, "The game hasn't started yet!");
            return;
        }
        string data = Dm.text("<b>Showing last [] signalers.</b><hr>", length(GLOB.investigate_signaler));
        foreach (object entry in Dm.each(GLOB.investigate_signaler))
            data += Dm.text("[]<BR>", entry);
        ClientSeam.Browse(user, data, "window=lastsignalers;size=800x500");
    }

    // tg: code/modules/admin/verbs/list_exposer.dm:36
    public virtual void list_dna(mob user = null)
    {
        user ??= usr;
        string data = "<b>Showing DNA from blood.</b><hr>";
        data += "<table cellspacing=5 border=1><tr><th>Name</th><th>DNA</th><th>Blood Type</th></tr>";
        foreach (mob_living_carbon_human subject in Dm.each_cast<mob_living_carbon_human>(GLOB.human_list))
        {
            if (Dm.truthy(subject.ckey))
                data += Dm.text("<tr><td>[]</td><td>[]</td><td>[]</td></tr>", subject, subject.dna?.unique_enzymes, (subject.get_bloodtype() as datum_blood_type)?.name);
        }
        data += "</table>";

        var browser = Dm.@new<datum_browser>(user, "DNA", "DNA Log", 440, 410);
        browser.set_content(data);
        browser.open();
    }

    // tg: code/modules/admin/verbs/list_exposer.dm:49  //kid named fingerprints
    public virtual void list_fingerprints(mob user = null)
    {
        user ??= usr;
        string data = "<b>Showing Fingerprints.</b><hr>";
        data += "<table cellspacing=5 border=1><tr><th>Name</th><th>Fingerprints</th></tr>";
        foreach (mob_living_carbon_human subject in Dm.each_cast<mob_living_carbon_human>(GLOB.human_list))
        {
            if (Dm.truthy(subject.ckey))
                data += Dm.text("<tr><td>[]</td><td>[]</td></tr>", subject, md5(subject.dna?.unique_identity));
        }
        data += "</table>";

        var browser = Dm.@new<datum_browser>(user, "fingerprints", "Fingerprint Log", 440, 410);
        browser.set_content(data);
        browser.open();
    }

    // tg: code/modules/admin/verbs/list_exposer.dm:21  (the admin to show it to is passed: tg's usr)
    public virtual async DmTask list_law_changes(mob user = null)
    {
        user ??= usr;
        if (!Dm.truthy(SSticker.HasRoundStarted()))
        {
            await tgui_alert(user, "The game hasn't started yet!");
            return;
        }
        string data = Dm.text("<b>Showing last [] law changes.</b><hr>", length(GLOB.lawchanges));
        foreach (object entry in Dm.each(GLOB.lawchanges))
            data += Dm.text("[]<BR>", entry);

        var browser = Dm.@new<datum_browser>(user, "lawchanges", "Law Changes", 800, 500);
        browser.set_content(data);
        browser.open();
    }

    // tg: code/modules/admin/verbs/list_exposer.dm:59
    public virtual async DmTask show_manifest(mob user = null)
    {
        user ??= usr;
        if (!Dm.truthy(SSticker.HasRoundStarted()))
        {
            await tgui_alert(user, "The game hasn't started yet!");
            return;
        }
        await GLOB.manifest.ui_interact(user);
    }

    // tg: code/modules/admin/verbs/list_exposer.dm:65
    public virtual void output_ai_laws(mob user = null)
    {
        user ??= usr;
        int law_bound_entities = 0;
        foreach (mob_living_silicon subject in Dm.each_cast<mob_living_silicon>(GLOB.silicon_mobs))
        {
            law_bound_entities++;

            string message = "";

            if (isAI(subject))
                message += Dm.text("<b>AI []'s laws:</b>", key_name(subject, user));
            else if (subject is mob_living_silicon_robot borg)
                message += Dm.text("<b>CYBORG [] []: laws:</b>", key_name(subject, user), borg.connected_ai != null ? Dm.text("(Slaved to: [])", key_name(borg.connected_ai)) : "(Independent)");
            else if (ispAI(subject))
                message += Dm.text("<b>pAI []'s laws:</b>", key_name(subject, user));
            else
                message += Dm.text("<b>SOMETHING SILICON []'s laws:</b>", key_name(subject, user));

            message += "<br>";

            if (subject.laws == null)
                message += Dm.text("[]'s laws are null?? Contact a coder.", key_name(subject, user));
            else
                message += jointext(subject.laws.get_law_list(include_zeroth: TRUE) as DmList, "<br>");

            to_chat(user, message, confidential: TRUE);
        }

        if (law_bound_entities == 0)
            to_chat(user, "<b>No law bound entities located</b>", confidential: TRUE);
    }
}
