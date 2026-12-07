using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

public sealed partial class WizardRoundTests
{
    private static void CheckRepulse(RealHeadlessWorld world, RealHeadlessWorld.Player wizard,
        mob_living_carbon_human caster, Action<datum_action_cooldown_spell> cast)
    {
        mob_living_carbon_human target;
        datum_action_cooldown_spell_aoe_repulse_wizard repulse;
        using (world.World.Enter())
        {
            // The target starts one tile east of the marked bed, with clear floor behind it.
            target = Dm.@new<mob_living_carbon_human>(Builtins.get_step(caster, Dm.EAST));
            repulse = Assert.Single(Dm.each<datum_action_cooldown_spell_aoe_repulse_wizard>(caster.actions));
        }
        world.Run(10);
        Assert.True(wizard.Session.Replica.TryGet(target.dm_id, out var before));
        int startX = before.State.X;
        cast(repulse);
        world.Run(20);
        using (world.World.Enter())
        {
            Assert.True(target.x > startX);
            Assert.True(Dm.truthy(target.IsParalyzed()));
        }
        Assert.True(wizard.Session.Replica.TryGet(target.dm_id, out var after));
        Assert.True(after.State.X > startX);
        Assert.True(PostureBits.IsLying(after.State.Posture));
    }

    private static void CheckLesserSummonBees(RealHeadlessWorld world, RealHeadlessWorld.Player wizard,
        mob_living_carbon_human caster, Action<datum_action_cooldown_spell> cast)
    {
        HashSet<long> before;
        datum_action_cooldown_spell_conjure_bee spell;
        using (world.World.Enter())
        {
            before = Dm.each<mob_living_basic_bee_toxin>(GLOB.mob_living_list).Select(bee => bee.dm_id).ToHashSet();
            spell = Assert.Single(Dm.each<datum_action_cooldown_spell_conjure_bee>(caster.actions));
        }
        cast(spell);
        world.Run(10);
        using (world.World.Enter())
        {
            var bees = Dm.each<mob_living_basic_bee_toxin>(GLOB.mob_living_list).Where(bee => !before.Contains(bee.dm_id)).ToArray();
            Assert.Equal(9, bees.Length);
            Assert.All(bees, bee => Assert.Equal(caster.z, bee.z));
            Assert.Contains(bees, bee => wizard.Session.Replica.TryGet(bee.dm_id, out _));
        }
    }
}
