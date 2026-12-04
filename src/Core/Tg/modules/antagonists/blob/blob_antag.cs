// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/blob_antag.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the blob antagonist (its report with the overmind's largest size, greeting, objective, preview picture, info window
// data, antag panel status) and who a blob can attack (/atom, /mob/living and the phased mob's can_blob_attack). Left for the blob
// infection: the Pop action (/datum/action/innate/blobpop, :91-146), the infected host's branch of apply_innate_effects and the
// infection's preview (/datum/antagonist/blob/infection, :156-174), which stay inert. The var blocks are generated (D111).

// tg: code/modules/antagonists/blob/blob_antag.dm:1
public partial class datum_antagonist_blob : datum_antagonist
{
    // tg: code/modules/antagonists/blob/blob_antag.dm:18
    public override object roundend_report()
    {
        object basic_report = base.roundend_report();
        //Display max blobpoints for blebs that lost
        if (isovermind(owner.current)) //embarrasing if not
        {
            mob_eye_blob overmind = owner.current as mob_eye_blob;
            if (!Dm.truthy(overmind.victory_in_progress)) //if it won this doesn't really matter
            {
                string point_report = I18n.T("<br><b>[]</b> took over [] tiles at the height of its growth.", owner.name, overmind.max_count);
                return Dm.add(basic_report, point_report);
            }
        }
        return basic_report;
    }

    // tg: code/modules/antagonists/blob/blob_antag.dm:28
    public override async DmTask greet()
    {
        await base.greet();
        await owner.announce_objectives();
        if (!isovermind(owner.current))
            to_chat(owner.current, span_notice(I18n.T("Use the pop ability to place your blob core! It is recommended you do this away from anyone else, as you'll be taking on the entire crew!")));
        else
            has_already_popped = TRUE;
    }

    // tg: code/modules/antagonists/blob/blob_antag.dm:36
    public override async DmTask on_gain()
    {
        create_objectives();
        await base.on_gain();
    }

    // tg: code/modules/antagonists/blob/blob_antag.dm:40
    public override async DmTask remove_innate_effects(mob_living mob_override = null)
    {
        QDEL_NULL(ref pop_action);
        await base.remove_innate_effects(mob_override);
    }

    // tg: code/modules/antagonists/blob/blob_antag.dm:44
    public override async DmTask<object> get_preview_icon()
    {
        Type reactive_spines = typeof(datum_blobstrain_reagent_reactive_spines);

        icon icon = Dm.icon(Dm.resource("icons/mob/nonhuman-player/blob.dmi"), "blob_core"); // uni_icon: the port's icons are BYOND's
        icon.Blend(Dm.initial(reactive_spines, (datum_blobstrain_reagent_reactive_spines p) => p.color), ICON_MULTIPLY);
        icon.Blend(Dm.icon(Dm.resource("icons/mob/nonhuman-player/blob.dmi"), "blob_core_overlay"), ICON_OVERLAY);
        icon.Scale(ANTAGONIST_PREVIEW_ICON_SIZE, ANTAGONIST_PREVIEW_ICON_SIZE);

        return icon;
    }

    // tg: code/modules/antagonists/blob/blob_antag.dm:55
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();

        data["objectives"] = get_objectives();

        if (!isovermind(user))
            return data;
        mob_eye_blob blob = user as mob_eye_blob;
        datum_blobstrain_reagent blobstrain = blob.blobstrain;

        if (blobstrain == null)
            return data;

        data["color"] = blobstrain.color;
        data["description"] = blobstrain.description;
        data["effects"] = blobstrain.effectdesc;
        data["name"] = blobstrain.name;

        return data;
    }

    // tg: code/modules/antagonists/blob/blob_antag.dm:75
    public virtual void create_objectives()
    {
        datum_objective_blob_takeover main = Dm.@new<datum_objective_blob_takeover>();
        main.owner = owner;
        Dm.append(ref objectives, main);
    }

    // tg: code/modules/antagonists/blob/blob_antag.dm:80
    public override async DmTask<object> apply_innate_effects(mob_living mob_override = null)
    {
        if (isovermind(owner.current) || Dm.truthy(has_already_popped))
            return FALSE;
        // tg: :83-85  if(!pop_action) pop_action = new; pop_action.Grant(owner.current)
        Dm.NotTranslated("code/modules/antagonists/blob/blob_antag.dm:83", "apply_innate_effects: the infected host's Pop action (the blob infection)");
        return null;
    }
}

// tg: code/modules/antagonists/blob/blob_antag.dm:148
public partial class datum_antagonist_blob : datum_antagonist
{
    // tg: code/modules/antagonists/blob/blob_antag.dm:148
    public override object antag_listing_status()
    {
        object dot = base.antag_listing_status();
        if (owner?.current != null)
        {
            mob_eye_blob blob_cam = owner.current as mob_eye_blob;
            if (blob_cam is mob_eye_blob)
                Dm.append(ref dot, Dm.text("(Progress: []/[])", length(blob_cam.blobs_legit), blob_cam.blobwincount));
        }
        return dot;
    }
}

// tg: code/modules/antagonists/blob/blob_antag.dm:176
public partial class atom
{
    // tg: code/modules/antagonists/blob/blob_antag.dm:176
    public virtual object can_blob_attack()
    {
        return Dm.num(!(HAS_TRAIT(this, TRAIT_MAGICALLY_PHASED)));
    }
}

// tg: code/modules/antagonists/blob/blob_antag.dm:179
public partial class mob_living : mob
{
    // tg: code/modules/antagonists/blob/blob_antag.dm:179
    public override object can_blob_attack()
    {
        object dot = base.can_blob_attack();
        if (!Dm.truthy(dot))
            return dot;
        return Dm.not(incorporeal_move);
    }
}

// tg: code/modules/antagonists/blob/blob_antag.dm:185
public partial class obj_effect_dummy_phased_mob : obj_effect_dummy
{
    // tg: code/modules/antagonists/blob/blob_antag.dm:185
    public override object can_blob_attack()
    {
        return FALSE;
    }
}
