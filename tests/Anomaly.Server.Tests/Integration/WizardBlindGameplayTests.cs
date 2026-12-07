using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Integration;

public class WizardBlindGameplayTests
{
    [Fact]
    public void Wizarditis_Blind_accepts_a_nonhuman_living_target_through_direct_activation()
    {
        using var world = new RealHeadlessWorld(strict: false);
        var player = world.Join("Alice");
        var human = world.MobOf(player);
        using (world.World.Enter())
        {
            var disease = Dm.@new<datum_disease_wizarditis>();
            Waiting.NoSleep(disease.after_add());
            var spell = Assert.Single(Dm.each<datum_action_cooldown_spell_pointed_blind>(disease.random_targeted_spells));
            var dog = Dm.@new<mob_living_basic_pet_dog_corgi>(Builtins.get_step(human, Dm.EAST));
            Assert.False(Dm.truthy(Waiting.NoSleep(spell.is_valid_target(dog))));
            Assert.True(Dm.truthy(Waiting.NoSleep(spell.Activate(dog))));
            Assert.False(Dm.truthy(dog.is_blind())); // The pinned temporary-blindness status excludes basic mobs.
            Assert.NotNull(dog.has_status_effect(typeof(datum_status_effect_eye_blur)));
        }
        Assert.Equal(0, world.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_book_owner_aims_Blind_at_a_human_and_only_the_target_loses_sight()
    {
        using var world = new RealHeadlessWorld(strict: false);
        var caster = world.Join("Alice");
        var victim = world.Join("Bob");
        var alice = (mob_living_carbon_human)world.MobOf(caster);
        var bob = (mob_living_carbon_human)world.MobOf(victim);
        obj_item_spellbook book;
        using (world.World.Enter())
        {
            if (alice.get_active_held_item() is obj_item held)
                Waiting.NoSleep(alice.dropItemToGround(held));
            book = Dm.@new<obj_item_spellbook>(alice.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(alice.put_in_active_hand(book))));
            Waiting.NoSleep(bob.forceMove(Builtins.get_step(alice, Dm.EAST)));
        }
        world.Run(10);
        caster.Session.Keybinding(KeybindingCode.ActivateInhand);
        world.Run(10);
        Assert.Same(alice.mind, book.owner);
        caster.Session.Keybinding(KeybindingCode.ActivateInhand);
        world.Run(10);
        var windows = new TguiWindows { SendAct = (id, act, args) => caster.Session.UiAct(id, act, args) };
        windows.Sync(caster.Session.Replica.UiWindows, 1280, 720, 1);
        var shop = windows.Open.Single(window => window.Interface == "Spellbook");
        shop.Content.Walk().Single(n => n.Text == "Learn Blind (1)").OnClick();
        world.Run(10);
        Assert.Equal(9f, book.uses);
        caster.Session.UiClose(shop.Index);
        long button;
        using (world.World.Enter())
        {
            var spell = Assert.Single(Dm.each<datum_action_cooldown_spell_pointed_blind>(alice.actions));
            button = Dm.each<atom_movable_screen_movable_action_button>(alice.client.screen).Single(b => b.linked_action == spell).dm_id;
        }
        var casterText = new List<string>();
        var victimText = new List<string>();
        caster.Client.ServerTextReceived += message => casterText.Add(message.Html);
        victim.Client.ServerTextReceived += message => victimText.Add(message.Html);
        Assert.True(caster.Session.Click(new ClickTarget(TargetKind.Screen, button, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        world.Run(10);
        Assert.Contains(casterText, s => s.Contains("You prepare to blind a target"));
        Assert.False(SeesBlindOverlay(victim));
        Assert.True(caster.Session.Replica.TryGet(bob.dm_id, out _));
        Assert.True(caster.Session.Click(new ClickTarget(TargetKind.Entity, bob.dm_id, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        world.Run(10);
        Assert.Contains(victimText, s => s.Contains("Your eyes cry out in pain!"));
        Assert.DoesNotContain(casterText, s => s.Contains("Your eyes cry out in pain!"));
        Assert.True(SeesBlindOverlay(victim));
        Assert.False(SeesBlindOverlay(caster));
        using (world.World.Enter())
        {
            Assert.True(Dm.truthy(bob.is_blind()));
            Assert.NotNull(bob.has_status_effect(typeof(datum_status_effect_eye_blur)));
            Assert.False(Dm.truthy(alice.is_blind()));
        }

        world.Run(22 * 20);
        Assert.False(SeesBlindOverlay(victim));
        using (world.World.Enter())
        {
            Assert.False(Dm.truthy(bob.is_blind()));
            Assert.NotNull(bob.has_status_effect(typeof(datum_status_effect_eye_blur)));
        }
        world.Run(20 * 20);
        using (world.World.Enter())
            Assert.Null(bob.has_status_effect(typeof(datum_status_effect_eye_blur)));
    }

    private static bool SeesBlindOverlay(RealHeadlessWorld.Player player) =>
        player.Session.Replica.Screen.Values.SelectMany(e => CrewOutfitTests.Icons(player.Session.Replica, e.Appearance))
            .Any(icon => icon.State?.StartsWith("blackimageoverlay", StringComparison.Ordinal) == true);
}
