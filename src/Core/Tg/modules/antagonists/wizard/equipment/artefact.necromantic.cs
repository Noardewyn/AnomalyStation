// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/artefact.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/equipment/artefact.dm:210
public partial class obj_item_necromantic_stone : obj_item
{
    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:232
    public override async DmTask<object> attack__proc(mob_living target_mob = null, mob_living user = null, DmList modifiers = null,
        object attack_modifiers = null, params object[] __extra)
    {
        if (target_mob is not mob_living_carbon_human target)
            return await base.attack__proc(target_mob, user, modifiers, attack_modifiers, __extra);
        if (user is not mob_living_carbon_human wizard || !Dm.truthy(await wizard.can_perform_action(target)))
            return null;
        if (!Dm.eq(target.stat, DEAD))
        {
            to_chat(user, span_warning(I18n.T("This artifact can only affect the dead!")));
            return null;
        }
        foreach (var ghost in Dm.each<mob_dead_observer>(GLOB.dead_mob_list))
            if (ghost.mind?.current == target && ghost.client != null)
            {
                ghost.reenter_corpse();
                break;
            }
        if (target.mind == null || target.client == null)
        {
            to_chat(user, span_warning(I18n.T("There is no soul connected to this body...")));
            return null;
        }
        await check_spooky();
        if (spooky_scaries.len >= max_thralls && !Dm.truthy(unlimited))
        {
            to_chat(user, span_warning(I18n.T("This artifact can only affect [] thralls at a time!", convert_integer_to_words(max_thralls))));
            return null;
        }
        if (applied_species != null)
            target.set_species(applied_species, icon_update: 0);
        await target.revive(ADMIN_HEAL_ALL);
        Dm.combine(ref spooky_scaries, target);
        to_chat(target, span_userdanger(I18n.T("You have been revived by <B>[]</B>!", user.real_name)));
        to_chat(target, span_userdanger(I18n.T("[] your master now, assist [] even if it costs you your new life!", user.p_Theyre(), user.p_them())));
        if (user.mind?.has_antag_datum(typeof(datum_antagonist_wizard)) is datum_antagonist_wizard role)
        {
            if (role.wiz_team == null)
                role.create_wiz_team();
            await target.mind.add_antag_datum(typeof(datum_antagonist_wizard_minion), role.wiz_team);
        }
        await equip_revived_servant(target);
        return null;
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:270
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        var result = await base.examine(user, __extra);
        if (!Dm.truthy(unlimited))
            Dm.append(ref result, span_notice(I18n.T("[]/[] active thralls.", spooky_scaries.len, max_thralls)));
        return result;
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:275
    public virtual async DmTask check_spooky()
    {
        if (Dm.truthy(unlimited))
            return;
        foreach (var entry in Dm.each<object>(spooky_scaries.Copy()))
        {
            if (entry is not mob_living_carbon_human thrall)
                spooky_scaries.Remove(entry);
            else if (Dm.eq(thrall.stat, DEAD))
            {
                await thrall.dust(just_ash: TRUE);
                spooky_scaries.Remove(thrall);
            }
        }
        list_clear_nulls(spooky_scaries);
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:290
    public virtual async DmTask equip_revived_servant(mob_living_carbon_human human)
    {
        if (applied_outfit == null)
            return;
        foreach (var worn_item in Dm.each<obj_item>(human.contents.Copy()))
            await human.dropItemToGround(worn_item);
        await human.equipOutfit(applied_outfit);
    }
}
