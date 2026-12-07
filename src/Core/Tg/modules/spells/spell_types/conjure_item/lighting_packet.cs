// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/conjure_item/lighting_packet.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/conjure_item/lighting_packet.dm:2
public partial class datum_action_cooldown_spell_conjure_item_spellpacket : datum_action_cooldown_spell_conjure_item
{
    // tg: code/modules/spells/spell_types/conjure_item/lighting_packet.dm:14
    public override async DmTask<object> cast(atom cast_on = null)
    {
        var result = await base.cast(cast_on);
        (cast_on as mob_living)?.throw_mode_on(THROW_MODE_TOGGLE);
        return result;
    }
}

// tg: code/modules/spells/spell_types/conjure_item/lighting_packet.dm:18
public partial class obj_item_spellpacket_lightningbolt : obj_item_spellpacket
{
    // tg: code/modules/spells/spell_types/conjure_item/lighting_packet.dm:25
    public override object throw_impact(atom hit_atom = null, datum_thrownthing throwingdatum = null, params object[] __extra)
    {
        var result = base.throw_impact(hit_atom, throwingdatum, __extra);
        if (Dm.truthy(result))
            return result;
        if (hit_atom is mob_living hit_living && !Dm.truthy(hit_living.can_block_magic()))
            Waiting.NoSleep(hit_living.electrocute_act(80, this, flags: Dm.num(Dm.bitor(SHOCK_ILLUSION, SHOCK_NOGLOVES))));
        qdel(this);
        return result;
    }

    // tg: code/modules/spells/spell_types/conjure_item/lighting_packet.dm:36
    [DmParams("target", "range", "speed", "thrower", "spin", "diagonals_first", "callback", "force", "gentle", "quickstart", "throw_type_path")]
    public override async DmTask<object> throw_at(atom target = null, object range = null, object speed = null, atom thrower = null,
        float? spin = null, float? diagonals_first = null, datum_callback callback = null, float? force = null, float? gentle = null,
        object quickstart = null, Type throw_datum_typepath = null, params object[] __extra)
    {
        var result = await base.throw_at(target, range, speed, thrower, spin, diagonals_first, callback, force, gentle, quickstart, throw_datum_typepath, __extra);
        if (thrower is mob_living_carbon_human human_thrower)
            await human_thrower.say(I18n.T("LIGHTNINGBOLT!!"), forced: "spell");
        return result;
    }
}
