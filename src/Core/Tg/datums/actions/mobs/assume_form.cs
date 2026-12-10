// Translated from tgstation (snapshot 1d99bd7f): code/datums/actions/mobs/assume_form.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the morph's Assume Form (it copies the look of a clicked object or mob, and clicking itself resets it). The var
// block is generated (D111).

/// Allows a mob to assume the form of another item or mob.
/// Warning, this will likely shit the bricks if you add this action to anything more sophisticated than a basic mob- this isn't built
/// for anything carbon-wise.
// tg: code/datums/actions/mobs/assume_form.dm:4
public partial class datum_action_cooldown_mob_cooldown_assume_form : datum_action_cooldown_mob_cooldown
{
    /// Stuff that we can not disguise as.
    // tg: code/datums/actions/mobs/assume_form.dm:15  var/static/list/blacklist_typecache (rules 10.6: a TgState field)
    private static ref DmList blacklist_typecache => ref TgState.Current.datum_action_cooldown_mob_cooldown_assume_form__blacklist_typecache;

    // tg: code/datums/actions/mobs/assume_form.dm:23
    [DmParams("grant_to")]
    public override async DmTask<object> Grant(mob grant_to = null, params object[] __extra)
    {
        object dot = await base.Grant(grant_to, __extra);
        RegisterSignal(owner, COMSIG_LIVING_DEATH, nameof(reset_appearances));
        return dot;
    }

    // tg: code/datums/actions/mobs/assume_form.dm:27
    [DmParams("remove_from")]
    public override async DmTask Remove(mob remove_from = null)
    {
        reset_appearances();
        UnregisterSignal(owner, COMSIG_LIVING_DEATH);
        await base.Remove(remove_from);
    }

    // tg: code/datums/actions/mobs/assume_form.dm:32
    [DmParams("target_atom")]
    public override async DmTask<object> Activate(atom target_atom = null)
    {
        disable_cooldown_actions();
        determine_intent(target_atom);
        StartCooldown();
        enable_cooldown_actions();
        return TRUE;
    }

    /// Rapid proc to test if we can assume the form of a given atom. Returns TRUE if we can, FALSE if we can't. Done like this so we
    /// can be nice and explicit.
    // tg: code/datums/actions/mobs/assume_form.dm:40
    public virtual object can_assume_form(atom target_atom = null)
    {
        if (Dm.truthy(is_type_in_typecache(target_atom, blacklist_typecache)) || (!isobj(target_atom) && !ismob(target_atom)))
            return FALSE;

        return TRUE;
    }

    /// Determines what our user meant by their action. If they clicked on themselves, we reset our appearance. Otherwise, we assume
    /// the appearance of the clicked-on item.
    // tg: code/datums/actions/mobs/assume_form.dm:47
    public virtual void determine_intent(atom target_atom = null)
    {
        if (!Dm.truthy(can_assume_form(target_atom)))
            return;

        if (target_atom == owner)
        {
            reset_appearances();
            return;
        }

        assume_appearances(target_atom as atom_movable);
    }

    /// Assumes the appearance of a desired movable and applies it to our mob. Target is the movable in question.
    // tg: code/datums/actions/mobs/assume_form.dm:58
    public virtual void assume_appearances(atom_movable target_atom = null)
    {
        owner.appearance = target_atom.appearance;
        owner.copy_overlays(target_atom);
        owner.alpha = Dm.max(target_atom.alpha, 150); //fucking chameleons
        owner.transform = Dm.initial(target_atom, (atom p) => p.transform);
        owner.pixel_x = target_atom.base_pixel_x;
        owner.pixel_y = target_atom.base_pixel_y;

        // important: do this at the very end because we might have SIGNAL_ADDTRAIT for this on the mob that's dependent on the above
        // logic
        owner.SEND_SIGNAL(COMSIG_ACTION_DISGUISED_APPEARANCE, Dm.list(owner, target_atom));
        ADD_TRAIT(owner, TRAIT_DISGUISED, ACTION_TRAIT);
    }

    /// Resets the appearances of the mob to the default.
    // tg: code/datums/actions/mobs/assume_form.dm:72
    [SignalHandler]
    public virtual void reset_appearances()
    {
        if (!HAS_TRAIT(owner, TRAIT_DISGUISED))
            return; // in case we're being invoked on death and we aren't disguised (or we just click on ourselves randomly), no need to do this additional work.

        owner.animate_movement = SLIDE_STEPS;
        owner.maptext = null;
        owner.alpha = Dm.initial(owner, (atom p) => p.alpha);
        owner.color = Dm.initial(owner, (atom p) => p.color);
        owner.desc = Dm.initial(owner, (atom p) => p.desc);

        owner.name = Dm.initial(owner, (atom p) => p.name);
        owner.icon = Dm.initial(owner, (atom p) => p.icon);
        owner.icon_state = Dm.initial(owner, (atom p) => p.icon_state);
        owner.cut_overlays();

        // important: do this very end because we might have SIGNAL_REMOVETRAIT for this on the mob that's dependent on the above
        // logic
        REMOVE_TRAIT(owner, TRAIT_DISGUISED, ACTION_TRAIT);
    }
}

public sealed partial class TgState
{
    // tg: code/datums/actions/mobs/assume_form.dm:15  var/static/list/blacklist_typecache
    internal DmList datum_action_cooldown_mob_cooldown_assume_form__blacklist_typecache = (DmList)typecacheof(Dm.list(
        typeof(atom_movable_screen),
        typeof(obj_effect),
        typeof(obj_energy_ball),
        typeof(obj_narsie),
        typeof(obj_singularity)));
}
