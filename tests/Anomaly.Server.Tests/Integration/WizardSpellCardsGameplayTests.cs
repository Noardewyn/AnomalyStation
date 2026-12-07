using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

public class WizardSpellCardsGameplayTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Disarmed_cards_require_a_new_lock_before_they_home(bool reacquire)
    {
        using var world = new RealHeadlessWorld(strict: false);
        var player = world.Join("WizardCards");
        var caster = Assert.IsType<mob_living_carbon_human>(world.MobOf(player));
        datum_action_cooldown_spell_pointed_projectile_spell_cards spell;
        mob_living_carbon_human oldTarget, replacement;
        turf replacementTile;
        long actionButton;
        using (world.World.Enter())
        {
            turf tile = get_turf(caster);
            oldTarget = Dm.@new<mob_living_carbon_human>(locate(tile.x - 3, tile.y, tile.z));
            replacementTile = (turf)locate(tile.x + 4, tile.y, tile.z);
            replacement = Dm.@new<mob_living_carbon_human>(replacementTile);
            spell = Dm.@new<datum_action_cooldown_spell_pointed_projectile_spell_cards>();
            Waiting.NoSleep(spell.Grant(caster));
            actionButton = Dm.each<atom_movable_screen_movable_action_button>(caster.client.screen)
                .Single(button => button.linked_action == spell).dm_id;
        }

        void ClickHud()
        {
            Assert.True(player.Session.Click(new ClickTarget(TargetKind.Screen, actionButton, 0, 0, 0, 16, 16),
                ClickButton.Left, ClickModifiers.None));
            world.Run(8);
        }

        void Hover(mob_living target)
        {
            player.Session.Hover(new ClickTarget(TargetKind.Entity, target.dm_id, 0, 0, 0, 16, 16), world.Now);
            world.Run(12);
        }

        world.Run(8);
        ClickHud();
        Hover(oldTarget);
        using (world.World.Enter())
        {
            Assert.Same(spell, caster.click_intercept);
            Assert.Same(oldTarget, spell.current_target_weakref?.resolve());
        }
        ClickHud();
        using (world.World.Enter())
        {
            Assert.Null(spell.lockon_component);
            Assert.Null(spell.current_target_weakref);
            ClientSeam.Unhover(caster.client);
        }
        ClickHud();
        using (world.World.Enter())
        {
            Assert.Same(spell, caster.click_intercept);
            Assert.NotNull(spell.lockon_component);
            Assert.Null(spell.current_target_weakref);
        }
        if (reacquire)
            Hover(replacement);

        Assert.True(player.Session.Click(new ClickTarget(TargetKind.Turf, 0, (int)replacementTile.x,
            (int)replacementTile.y, (int)replacementTile.z, 16, 16), ClickButton.Left, ClickModifiers.None));
        bool fired = false;
        world.Run(8, _ =>
        {
            using (world.World.Enter())
                world.World.Objects.ForEachLiveInIdOrder((_, value) =>
                {
                    if (value is not obj_projectile_magic_spellcard card || card.firer != caster)
                        return;
                    fired = true;
                    Assert.Same(reacquire ? replacement : null, card.homing_target);
                });
        });
        Assert.True(fired, "No card launched through the ordinary aimed click.");
        Assert.Equal(0, world.World.RuntimeErrorCount);
    }
}
