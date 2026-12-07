// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/self/mutate.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/self/mutate.dm:1
public partial class datum_action_cooldown_spell_apply_mutations : datum_action_cooldown_spell
{
    // tg: code/modules/spells/spell_types/self/mutate.dm:13
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        spell_requirements = Dm.num(Dm.bitor(spell_requirements, SPELL_REQUIRES_HUMAN));
    }

    // tg: code/modules/spells/spell_types/self/mutate.dm:17
    public override async DmTask Remove(mob removed_from = null)
    {
        await remove_mutations(removed_from);
        await base.Remove(removed_from);
    }

    // tg: code/modules/spells/spell_types/self/mutate.dm:21
    public override async DmTask<object> is_valid_target(atom cast_on = null)
    {
        return cast_on is mob_living_carbon_human { dna: not null } ? TRUE : FALSE;
    }

    // tg: code/modules/spells/spell_types/self/mutate.dm:25
    public override async DmTask<object> cast(atom cast_on = null)
    {
        object dot = await base.cast(cast_on);
        var human_caster = (mob_living_carbon_human)cast_on;
        foreach (object mutation in Dm.each(mutations_to_add))
            await human_caster.dna.add_mutation(mutation, MUTATION_SOURCE_SPELL);
        _addtimer(Dm.@new<datum_callback>(this, nameof(remove_mutations), cast_on), mutation_duration, TIMER_DELETE_ME,
            file: "code/modules/spells/spell_types/self/mutate.dm", line: 29);
        return dot;
    }

    // tg: code/modules/spells/spell_types/self/mutate.dm:32
    public virtual async DmTask remove_mutations(atom cast_on = null)
    {
        if (QDELETED(cast_on) || !Dm.truthy(await is_valid_target(cast_on)))
            return;
        var human_caster = (mob_living_carbon_human)cast_on;
        foreach (object mutation in Dm.each(mutations_to_add))
            await human_caster.dna.remove_mutation(mutation, MUTATION_SOURCE_SPELL);
    }
}

// tg: code/modules/spells/spell_types/self/mutate.dm:39
public partial class datum_action_cooldown_spell_apply_mutations_mutate : datum_action_cooldown_spell_apply_mutations
{
    // tg: code/modules/spells/spell_types/self/mutate.dm:52
    public override async DmTask<object> cast(atom cast_on = null)
    {
        await base.cast(cast_on);
        if (HAS_TRAIT(cast_on, TRAIT_USES_SKINTONES) || HAS_TRAIT(cast_on, TRAIT_MUTANT_COLORS))
            return null;
        await cast_on.add_atom_colour(COLOR_VIBRANT_LIME, TEMPORARY_COLOUR_PRIORITY);
        return null;
    }

    // tg: code/modules/spells/spell_types/self/mutate.dm:59
    public override async DmTask remove_mutations(atom cast_on = null)
    {
        if (QDELETED(cast_on) || !Dm.truthy(await is_valid_target(cast_on)))
            return;
        await base.remove_mutations(cast_on);
        await cast_on.remove_atom_colour(TEMPORARY_COLOUR_PRIORITY);
    }
}
