// Translated from tgstation (snapshot 1d99bd7f): code/modules/vending/subtype.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the admins' subtype vendor, free, stocking fifty of every sane subtype of its type; a right click by an admin with
// the server or debug rights sets the type. The var block is generated.

// tg: code/modules/vending/subtype.dm:1
public partial class obj_machinery_vending_subtype_vendor : obj_machinery_vending
{
    // tg: code/modules/vending/subtype.dm:17
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object type_to_vend = Dm.arg(__extra, 0);
        if (Dm.truthy(type_to_vend))
            this.type_to_vend = type_to_vend as Type;
        return base.Initialize(mapload, __extra);
    }

    ///Adds the subtype to the product list
    // tg: code/modules/vending/subtype.dm:23
    public override async DmTask<object> RefreshParts()
    {
        products.Cut();
        foreach (object type in Dm.each(get_sane_item_types(type_to_vend)))
            LAZYADDASSOC(ref products, type, 50);

        //no refill canister so we fill the records with their max amounts directly
        build_inventories(start_empty: FALSE);
        await DmTask.CompletedTask;
        return null;
    }

    // tg: code/modules/vending/subtype.dm:31
    public override async DmTask<object> attack_hand_secondary(mob user = null, DmList modifiers = null)
    {
        object dot = await base.attack_hand_secondary(user, modifiers);
        if (Dm.eq(dot, SECONDARY_ATTACK_CANCEL_ATTACK_CHAIN))
            return dot;

        if (!Dm.truthy(await can_interact(user)) || !Dm.truthy(await user.can_perform_action(this, Dm.bitor(ALLOW_SILICON_REACH, FORBID_TELEKINESIS_REACH))))
            return dot;

        if (!Dm.truthy(user.client?.holder?.check_for_rights(Dm.bitor(R_SERVER, R_DEBUG))))
        {
            await speak(I18n.T("Hey! You can't use this! Get outta here!"));
            return SECONDARY_ATTACK_CANCEL_ATTACK_CHAIN;
        }

        object type_to_vend_now = await tgui_input_text(user, I18n.T("What type to set it to?"), I18n.T("Set type to vend"), "/obj/item/toy/plush");
        Type path_to_vend = text2path(Dm.str(type_to_vend_now));
        if (!ispath(path_to_vend))
        {
            await speak(I18n.T("That's not a real path, dumbass! Try again!"));
            return SECONDARY_ATTACK_CANCEL_ATTACK_CHAIN;
        }

        type_to_vend = path_to_vend;
        await RefreshParts();
        return SECONDARY_ATTACK_CANCEL_ATTACK_CHAIN;
    }
}
