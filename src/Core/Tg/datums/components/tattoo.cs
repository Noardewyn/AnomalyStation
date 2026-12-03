// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/tattoo.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a tattooed limb carries its story (a memory written as a tattoo) in its own examine and, while attached and not
// covered by clothing, in its owner's; the limb counts as commoner art. tg draws no tattoo on the body. The var block is generated.

/**
 * ### engraved component!
 *
 * component for walls that applies an engraved overlay and lets you examine it to read a story (+ art element yay)
 * new creations will get a high art value, cross round scrawlings will get a low one.
 * MUST be a component, though it doesn't look like it. SSPersistence demandeth
 */
// tg: code/datums/components/tattoo.dm:8
public partial class datum_component_tattoo : datum_component
{
    // tg: code/datums/components/tattoo.dm:12
    [DmParams("tattoo_description")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object tattoo_description = Dm.arg(__extra, 0);
        if (!isbodypart(parent))
            return COMPONENT_INCOMPATIBLE;
        obj_item_bodypart tatted_limb = (obj_item_bodypart)parent;

        if (!Dm.truthy(tattoo_description))
        {
            ///okay, i need to add some way to saved tattoos
            return COMPONENT_INCOMPATIBLE;
        }
        this.tattoo_description = tattoo_description;
        await tatted_limb.AddElement(typeof(datum_element_art_commoner), 15);

        if (tatted_limb.owner != null)
            setup_tatted_owner(tatted_limb.owner as mob_living_carbon);
        return null;
    }

    // tg: code/datums/components/tattoo.dm:28
    public override object Destroy(float? force = null)
    {
        if (parent == null)
            return base.Destroy(force);
        obj_item_bodypart tatted_limb = (obj_item_bodypart)parent;
        if (tatted_limb.owner != null)
            clear_tatted_owner(tatted_limb.owner as mob_living_carbon);
        parent.RemoveElement(typeof(datum_element_art_commoner));
        return base.Destroy(force);
    }

    // tg: code/datums/components/tattoo.dm:37
    public override async DmTask RegisterWithParent()
    {
        RegisterSignal(parent, COMSIG_ATOM_EXAMINE, nameof(on_examine));
        await DmTask.CompletedTask;
    }

    // tg: code/datums/components/tattoo.dm:40
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, COMSIG_ATOM_EXAMINE);
        await DmTask.CompletedTask;
    }

    // tg: code/datums/components/tattoo.dm:43
    public virtual void on_examine(datum source = null, mob user = null, DmList examine_list = null)
    {
        // SIGNAL_HANDLER
        Dm.append(examine_list, span_boldnotice(Dm.str(tattoo_description)));
    }

    // tg: code/datums/components/tattoo.dm:47
    public virtual void setup_tatted_owner(mob_living_carbon new_owner = null)
    {
        RegisterSignal(new_owner, COMSIG_ATOM_EXAMINE, nameof(on_bodypart_owner_examine));
    }

    // tg: code/datums/components/tattoo.dm:50
    public virtual void clear_tatted_owner(mob_living_carbon old_owner = null)
    {
        UnregisterSignal(old_owner, COMSIG_ATOM_EXAMINE);
    }

    // tg: code/datums/components/tattoo.dm:53
    public virtual void on_bodypart_owner_examine(mob_living_carbon bodypart_owner = null, mob user = null, DmList examine_list = null)
    {
        // SIGNAL_HANDLER

        obj_item_bodypart tatted_limb = (obj_item_bodypart)parent;
        foreach (obj_item_clothing possibly_blocking in Dm.each<obj_item_clothing>(bodypart_owner.get_equipped_items()))
        {
            if (Dm.truthy(Dm.bitand(possibly_blocking.body_parts_covered, tatted_limb.body_part))) //check to see if something is obscuring their tattoo.
                return;
        }

        Dm.append(examine_list, span_notice(I18n.T("[] of [] has a tattoo!", tatted_limb, bodypart_owner)));
        Dm.append(examine_list, span_boldnotice(Dm.str(tattoo_description)));
    }
}
