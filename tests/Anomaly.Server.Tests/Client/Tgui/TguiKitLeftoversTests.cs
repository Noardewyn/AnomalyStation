using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The tgui kit's pieces that tg's windows use: NumberInput's drag; Pet Day's PetBuilder window.</summary>
public class TguiKitLeftoversTests
{
    [Fact]
    public void A_number_input_drag_steps_a_step_per_step_pixel_size_past_the_threshold_and_clamped()
    {
        var node = new UiNode(UiKind.NumberInput) { Value = 10, MinValue = 0, MaxValue = 20, Step = 2, StepPixelSize = 5 };
        bool dragging = false;
        Assert.Equal(10, TguiFormat.DraggedValue(node, 10, 3, ref dragging)); // within tgui-core's 4 pixel threshold: a click
        Assert.False(dragging);
        Assert.Equal(14, TguiFormat.DraggedValue(node, 10, 12, ref dragging)); // 12 px up: two steps of 2
        Assert.True(dragging);
        Assert.Equal(10, TguiFormat.DraggedValue(node, 10, 2, ref dragging)); // once dragging, back near the start is the start
        Assert.Equal(6, TguiFormat.DraggedValue(node, 10, -10, ref dragging)); // down lowers it
        Assert.Equal(20, TguiFormat.DraggedValue(node, 10, 500, ref dragging)); // clamped to the range
        Assert.Equal(0, TguiFormat.DraggedValue(node, 10, -500, ref dragging));
    }

    [Fact]
    public void The_pet_builder_scrolls_the_species_and_sends_the_finished_pet()
    {
        const string json = """
            {"pet_name":null,"pet_path":"/mob/living/basic/pet/dog/corgi","pet_gender":"male","pet_trick_name":"Trick","pet_specie":"Dog",
             "pet_types":["Dog","Cat"],
             "pet_options":[{"pet_specie":"Dog","pet_name":"Corgi","pet_icon":"icons/mob/simple/pets.dmi","pet_path":"/mob/living/basic/pet/dog/corgi","pet_icon_state":"corgi"},
                            {"pet_specie":"Cat","pet_name":"Cat","pet_icon":"icons/mob/simple/pets.dmi","pet_path":"/mob/living/basic/pet/cat","pet_icon_state":"cat2"}],
             "pet_carrier":"Blue",
             "carrier_options":[{"carrier_color":"Blue","carrier_icon":"gags:/datum/greyscale_config/pet_carrier|#0000ff","carrier_icon_state":"pet_carrier_closed"},
                                {"carrier_color":"Red","carrier_icon":"gags:/datum/greyscale_config/pet_carrier|#ff0000","carrier_icon_state":"pet_carrier_closed"}],
             "pet_possible_emotes":["flip","jump","spin"]}
            """;
        var acts = new List<(string Action, string Params)>();
        var local = new TguiLocalState();
        UiNode Draw() => PetBuilder.Render(new TguiContext(1, "PetBuilder", "PetBuilder", 2, UiValue.FromJson(json), (a, p) => acts.Add((a, p?.ToJson())), local));
        UiNode tree = Draw();
        Assert.Equal("Dog", tree.Walk().Single(n => n.Key == "specie").Text);
        Assert.Equal("corgi", tree.Walk().Single(n => n.Key == "pet-icon").DmIconState);
        tree.Walk().Single(n => n.Key == "specie-next").OnClick(); // tg's ScrollPetSpecies: the next species and its first pet
        tree = Draw();
        Assert.Equal("Cat", tree.Walk().Single(n => n.Key == "specie").Text);
        Assert.Equal("cat2", tree.Walk().Single(n => n.Key == "pet-icon").DmIconState);
        tree.Walk().Single(n => n.Key == "carrier-Red").OnClick();
        tree.Walk().Single(n => n.Key == "move-dropdown0").OnSelected("flip");
        tree = Draw();
        Assert.True(tree.Walk().Single(n => n.Key == "carrier-Red").Selected);
        tree.Walk().Single(n => n.Kind == UiKind.Button && n.Key == "finalize").OnClick();
        (string action, string sent) = Assert.Single(acts);
        Assert.Equal("finalize_pet", action);
        Assert.Contains("\"selected_path\":\"/mob/living/basic/pet/cat\"", sent);
        Assert.Contains("\"selected_carrier\":\"Red\"", sent);
        Assert.Contains("\"selected_trick_moves\":[\"flip\",\"none\",\"none\"]", sent);
    }
}
