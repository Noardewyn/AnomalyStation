using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Tg;

/// <summary>Pet Day's pet designer (pet_designer.dm): the finished pet comes in its carrier, in the player's hands.</summary>
public class PetDesignerTests
{
    [Fact]
    public void The_customized_pet_comes_named_in_a_carrier_in_the_players_hands()
    {
        var r = new AudioRoom(9, 9, seed: 19140);
        r.Step(20); // a second of ticks
        var bob = r.Join(4, 4, "Bob");
        r.In(() =>
        {
            var customization = Dm.@new<datum_pet_customization>(bob.client);
            Assert.Same(customization, GLOB.customized_pets[REF(bob.client)]);
            customization.selected_path = typeof(mob_living_basic_pet_cat);
            customization.custom_name = "Whiskers";
            customization.pet_carrier = "Red";
            customization.pet_gender = "female";

            Waiting.NoSleep(customization.create_pet(bob, bob.client));

            var carrier = Dm.each<object>(bob.held_items).OfType<obj_item_pet_carrier>().Single();
            var pet = Assert.IsType<mob_living_basic_pet_cat>(Assert.Single(Dm.each<object>(carrier.occupants)));
            Assert.Equal("Whiskers", pet.name);
            Assert.Equal("female", pet.gender);
            Assert.Null(GLOB.customized_pets[REF(bob.client)]); // used up
        });
    }
}
