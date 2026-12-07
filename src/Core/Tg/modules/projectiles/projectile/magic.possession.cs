// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/projectile/magic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/projectile/magic.dm:367
public partial class obj_projectile_magic_wipe : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:371
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is not mob_living_carbon victim)
            return result;
        if (get_area(target) is area_deathmatch)
        {
            await victim.adjust_organ_loss(ORGAN_SLOT_BRAIN, 25);
            victim.visible_message(span_warning(I18n.T("[] grips their head in pain!", victim)));
            return BULLET_ACT_HIT;
        }
        if (Dm.locate_type(typeof(datum_brain_trauma_special_imaginary_friend_trapped_owner), victim.get_traumas()) != null)
        {
            victim.visible_message(span_warning(I18n.T("[] vanishes on contact with []!", this, victim)));
            return BULLET_ACT_BLOCK;
        }
        to_chat(victim, span_warning(I18n.T("Your mind has been opened to possession!")));
        await possession_test(victim);
        return result;
    }

    // tg: code/modules/projectiles/projectile/magic.dm:386
    public virtual async DmTask possession_test(mob_living_carbon target)
    {
        var trauma = await target.gain_trauma(typeof(datum_brain_trauma_special_imaginary_friend_trapped_owner)) as datum_brain_trauma_special_imaginary_friend_trapped_owner;
        var whom = span_danger(Dm.str(target.real_name));
        if (!is_unassigned_job(target.mind?.assigned_role) && target.mind?.assigned_role != null)
            whom += I18n.T("Job: [].", span_notice(target.mind.assigned_role.title));
        var roles = target.mind?.get_special_roles() as DmList;
        if (roles?.len > 0)
            whom += I18n.T("Status: [].", span_boldnotice(Dm.str(english_list(roles))));
        var chosen = await SSpolling.poll_ghosts_for_target(I18n.T("Do you want to play as []?", whom), check_jobban: ROLE_PAI,
            poll_time: 100, checked_target: target, alert_pic: target, role_name_text: "bolt of possession") as mob;
        if (Dm.eq(target.stat, DEAD))
            return;
        if (chosen != null)
        {
            to_chat(target, span_boldnotice(I18n.T("You have been noticed by a ghost and it has possessed you!")));
            var original = target.ghostize(FALSE) as mob_dead_observer;
            target.PossessByPlayer(chosen.key);
            await trauma.add_friend(original);
        }
        else
        {
            to_chat(target, span_notice(I18n.T("Your mind has managed to go unnoticed in the spirit world.")));
            qdel(trauma);
        }
    }
}
