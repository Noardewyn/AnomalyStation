// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/manipulate_organs.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/admin/verbs/manipulate_organs.dm:3  ADMIN_VERB(manipulate_organs, R_DEBUG, "Manipulate Organs", ...)
// DEVIATION(DV1075): the type lists leave out the types whose system is not translated (inert types).
public partial class datum_admin_verb_manipulate_organs : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_manipulate_organs), "/datum/admin_verb/manipulate_organs/proc/__avd_do_verb", "carbon_victim", VERB_ARG_TYPE_MOB, typeof(mob_living_carbon), VERB_ARG_SOURCE_WORLD);
    }

    // the sorted subtypes of a root as an assoc list: the name with the root's prefix cut to ":" to the type
    private static DmList types_by_name(Type root, string prefix)
    {
        DmList organs = Dm.list();
        // BYOND actually cares about order of addition in assoc lists, as long as its not an alist
        foreach (object path in Dm.each<Type>(sort_list(subtypesof(root), "/proc/" + nameof(cmp_typepaths_asc)) as DmList))
        {
            if (InertSeam.IsInertType((Type)path))
                continue;
            string dat = replacetext(Dm.text("[]", path), prefix, ":");
            organs[dat] = path;
        }
        return organs;
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var carbon_victim = structured_args["carbon_victim"] as mob_living_carbon;
        object operation = await tgui_input_list(user, "Select organ operation", "Organ Manipulation", Dm.list("Add organ", "Add implant", "Drop organ/implant", "Remove organ/implant"));
        if (operation == null)
            return;

        DmList organs = Dm.list();
        switch (Dm.str(operation))
        {
            case "Add organ":
            {
                organs = types_by_name(typeof(obj_item_organ), "/obj/item/organ/");

                object organ_to_grant = await tgui_input_list(user, "Select organ type", "Organ Manipulation", organs);
                if (organ_to_grant == null)
                    return;
                if (organs[organ_to_grant] == null)
                    return;
                var organ = await Dm.new_async((Type)organs[organ_to_grant]) as obj_item_organ;
                await organ.Insert(carbon_victim);
                log_admin(Dm.text("[] has added organ [] to []", key_name(user), organ.type, key_name(carbon_victim)));
                message_admins(Dm.text("[] has added organ [] to []", key_name_admin(user), organ.type, ADMIN_LOOKUPFLW(carbon_victim)));
                break;
            }

            case "Add implant":
            {
                organs = types_by_name(typeof(obj_item_implant), "/obj/item/implant/");

                object implant_to_grant = await tgui_input_list(user, "Select implant type", "Organ Manipulation", organs);
                if (implant_to_grant == null)
                    return;
                if (organs[implant_to_grant] == null)
                    return;
                var implant = await Dm.new_async((Type)organs[implant_to_grant]) as obj_item_implant;
                if (!Dm.truthy(await implant.implant(carbon_victim)))
                {
                    to_chat(user, span_notice(Dm.text("[] is unable to hold this implant!", carbon_victim)));
                    qdel(implant);
                    return;
                }
                log_admin(Dm.text("[] has added implant [] to []", key_name(user), implant.type, key_name(carbon_victim)));
                message_admins(Dm.text("[] has added implant [] to []", key_name_admin(user), implant.type, ADMIN_LOOKUPFLW(carbon_victim)));
                break;
            }

            case "Drop organ/implant":
            case "Remove organ/implant":
            {
                foreach (obj_item_organ user_organs in Dm.each<obj_item_organ>(carbon_victim.organs))
                    organs[Dm.text("[] ([])", user_organs.name, user_organs.type)] = user_organs;

                foreach (obj_item_implant user_implants in Dm.each<obj_item_implant>(carbon_victim.implants))
                    organs[Dm.text("[] ([])", user_implants.name, user_implants.type)] = user_implants;

                object picked = await tgui_input_list(user, "Select organ/implant", "Organ Manipulation", organs);
                if (picked == null)
                    return;
                if (organs[picked] == null)
                    return;
                var organ_to_modify = organs[picked] as obj_item;

                log_admin(Dm.text("[] has removed [] from []", key_name(user), organ_to_modify.type, key_name(carbon_victim)));
                message_admins(Dm.text("[] has removed [] from []", key_name_admin(user), organ_to_modify.type, ADMIN_LOOKUPFLW(carbon_victim)));

                obj_item_organ organ_holder = null;
                obj_item_implant implant_holder = null;

                if (isorgan(organ_to_modify))
                {
                    organ_holder = (obj_item_organ)organ_to_modify;
                    await organ_holder.Remove(carbon_victim);
                }
                else
                {
                    implant_holder = (obj_item_implant)organ_to_modify;
                    await implant_holder.removed(carbon_victim, special: TRUE);
                }

                await organ_to_modify.forceMove(get_turf(carbon_victim));

                if (Dm.eq(operation, "Remove organ/implant"))
                    qdel(organ_to_modify);
                else if (implant_holder != null) // Put the implant in case.
                {
                    var @case = await Dm.new_async<obj_item_implantcase>(get_turf(carbon_victim));
                    @case.imp = implant_holder;
                    await implant_holder.forceMove(@case);
                    @case.update_appearance();
                }
                break;
            }
        }
    }
}
