// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/debug.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: only Rejuvenate, Check Contents and the quick dress shop (robust_dress_shop, which build mode's outfit submode asks); the rest of the debug verbs come with the debug slice.
// BLACKBOX_LOG_ADMIN_VERB at the end of each verb below: the blackbox (not translated).

// tg: code/modules/admin/verbs/debug.dm:419
public partial class client
{
    /// The quick dress shop: the outfit to dress someone in, as "Naked", an outfit type or a custom outfit (null when cancelled).
    // tg: code/modules/admin/verbs/debug.dm:419
    public virtual async DmTask<object> robust_dress_shop()
    {
        DmList baseoutfits = Dm.list("Naked", "Custom", "As Job...", "As Plasmaman...");
        DmList outfits = Dm.list();
        DmList paths = Dm.sub(Dm.sub(subtypesof(typeof(datum_outfit)), typesof(typeof(datum_outfit_job))), typesof(typeof(datum_outfit_plasmaman))) as DmList;

        foreach (Type path in Dm.each<Type>(paths))
        {
            if (Attribute.IsDefined(path, typeof(DmGeneratedOnlyAttribute), inherit: false))
                continue; // a stand-in type has no translated equip procs
            outfits[Dm.str(Dm.initial(path, (datum_outfit O) => O.name))] = path; //not much to initalize here but whatever
        }

        object dresscode = await tgui_input_list(usr, "Select outfit", "Robust quick dress shop", Dm.add(baseoutfits, sort_list(outfits, "/proc/" + nameof(cmp_typepaths_asc))) as DmList);
        if (dresscode == null)
            return null;

        if (outfits[dresscode] != null)
            dresscode = outfits[dresscode];

        if (Dm.eq(dresscode, "As Job..."))
        {
            DmList job_paths = subtypesof(typeof(datum_outfit_job));
            DmList job_outfits = Dm.list();
            foreach (Type path in Dm.each<Type>(job_paths))
            {
                if (Attribute.IsDefined(path, typeof(DmGeneratedOnlyAttribute), inherit: false))
                    continue; // a stand-in type has no translated equip procs
                job_outfits[Dm.str(Dm.initial(path, (datum_outfit O) => O.name))] = path;
            }

            dresscode = await tgui_input_list(usr, "Select job equipment", "Robust quick dress shop", sort_list(job_outfits, "/proc/" + nameof(cmp_typepaths_asc)) as DmList);
            dresscode = job_outfits[dresscode];
            if (dresscode == null)
                return null;
        }

        if (Dm.eq(dresscode, "As Plasmaman..."))
        {
            DmList plasmaman_paths = typesof(typeof(datum_outfit_plasmaman));
            DmList plasmaman_outfits = Dm.list();
            foreach (Type path in Dm.each<Type>(plasmaman_paths))
            {
                if (Attribute.IsDefined(path, typeof(DmGeneratedOnlyAttribute), inherit: false))
                    continue; // a stand-in type has no translated equip procs
                plasmaman_outfits[Dm.str(Dm.initial(path, (datum_outfit O) => O.name))] = path;
            }

            dresscode = await tgui_input_list(usr, "Select plasmeme equipment", "Robust quick dress shop", sort_list(plasmaman_outfits, "/proc/" + nameof(cmp_typepaths_asc)) as DmList);
            dresscode = plasmaman_outfits[dresscode];
            if (dresscode == null)
                return null;
        }

        if (Dm.eq(dresscode, "Custom"))
        {
            DmList custom_names = Dm.list();
            foreach (datum_outfit D in Dm.each_cast<datum_outfit>(GLOB.custom_outfits))
                custom_names[D.name] = D;
            object selected_name = await tgui_input_list(usr, "Select outfit", "Robust quick dress shop", sort_list(custom_names, "/proc/" + nameof(cmp_typepaths_asc)) as DmList);
            dresscode = custom_names[selected_name];
            if (dresscode == null)
                return null;
        }

        return dresscode;
    }
}

// tg: code/modules/admin/verbs/debug.dm:470  ADMIN_VERB_ONLY_CONTEXT_MENU(cmd_admin_rejuvenate, R_ADMIN, "Rejuvenate", /mob/living)
public partial class datum_admin_verb_cmd_admin_rejuvenate : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_admin_rejuvenate), "/datum/admin_verb/cmd_admin_rejuvenate/proc/__avd_do_verb", "M", VERB_ARG_TYPE_MOB, typeof(mob_living), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var M = structured_args["M"] as mob_living;
        if (M == null)
        {
            await tgui_alert(user, "Cannot revive a ghost");
            return;
        }
        await M.revive(ADMIN_HEAL_ALL);

        log_admin(Dm.text("[] healed / revived []", key_name(user), key_name(M)));
        string msg = span_danger(Dm.text("Admin [] healed / revived []!", key_name_admin(user), ADMIN_LOOKUPFLW(M)));
        message_admins(msg);
        admin_ticket_log(M, msg);
    }
}

// tg: code/modules/admin/verbs/debug.dm:491  ADMIN_VERB_ONLY_CONTEXT_MENU(cmd_check_contents, R_ADMIN, "Check Contents", /mob/living)
public partial class datum_admin_verb_cmd_check_contents : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_check_contents), "/datum/admin_verb/cmd_check_contents/proc/__avd_do_verb", "mob", VERB_ARG_TYPE_MOB, typeof(mob_living), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var @mob = structured_args["mob"] as mob_living;
        DmList mob_contents = @mob.get_contents() as DmList;
        foreach (object content in Dm.each(mob_contents))
            to_chat(user, Dm.text("[] [] []", content, ADMIN_VV(content), ADMIN_TAG(this, content)), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}
