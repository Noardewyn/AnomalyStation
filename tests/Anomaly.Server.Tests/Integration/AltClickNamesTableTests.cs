using System.Reflection;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// DV764's Alt-click rows (HintNames.AltClicks): every row is a type whose own C# class overrides tg's click_alt, so the row applies; and asked
/// in a real world, a sample of them names the click by the thing's state or calls it no action where tg's handler only refuses.
/// </summary>
public class AltClickNamesTableTests
{
    private static readonly ScreentipHint Alt = new(LEFT_CLICK, false, false, true, null);

    [Fact]
    public void Every_alt_click_row_is_a_type_that_overrides_click_alt()
    {
        var rows = (System.Collections.IEnumerable)typeof(HintNames).GetField("Rows", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        var types = new List<Type>();
        foreach (object row in rows)
        {
            var fields = row.GetType().GetFields();
            if ((string)fields[1].GetValue(row)! == "click_alt")
                types.Add((Type)fields[0].GetValue(row)!);
        }
        Assert.True(types.Count >= 88, $"{types.Count} Alt-click rows");
        Assert.Equal(types.Count, types.Distinct().Count());
        Assert.Empty(types.Where(t => t.GetMethod("click_alt", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly) == null).Select(t => t.Name));
    }

    [Fact]
    public void Alt_click_names_follow_the_things_state()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4613, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(20);
        var lines = new List<string>();
        using (w.World.Enter())
        {
            turf at = body.loc as turf;
            void Ask(string state, atom target)
                => lines.Add($"{state}: {HintNames.Of(body, target, Alt) ?? "-"}{(HintNames.DoesNothing(body, target, Alt) ? " dead" : "")}");

            var sleeper = Dm.@new<obj_machinery_sleeper>(at);
            sleeper.state_open = 1;
            Ask("sleeper open", sleeper);
            sleeper.state_open = 0;
            Ask("sleeper closed", sleeper);
            var canister = Dm.@new<obj_machinery_portable_atmospherics_canister>(at);
            Ask("canister", canister);
            canister.holding = Dm.@new<obj_item_tank_internals_oxygen>(canister);
            Ask("canister with a tank", canister);
            Ask("captain's headset", Dm.@new<obj_item_radio_headset_heads_captain>(at));
            Ask("security headset", Dm.@new<obj_item_radio_headset_headset_sec>(at));
            var coat = Dm.@new<obj_item_clothing_suit_hooded_wintercoat_science>(at);
            Ask("coat", coat);
            coat.zipped = 1;
            Ask("coat zipped", coat);
            Ask("vent", Dm.@new<obj_machinery_atmospherics_components_unary_vent_pump>(at));
            Ask("deck", Dm.@new<obj_item_toy_cards_deck>(at));
            Ask("eyepatch", Dm.@new<obj_item_clothing_glasses_eyepatch>(at));
            Ask("paper", Dm.@new<obj_item_paper>(at));
            Ask("carbon paper", Dm.@new<obj_item_paper_carbon>(at));
        }

        string[] expected =
        {
            "sleeper open: Close",
            "sleeper closed: Open",
            "canister: - dead",
            "canister with a tank: Remove tank",
            "captain's headset: Loud mode on",
            "security headset: - dead",
            "coat: Zip",
            "coat zipped: Unzip",
            "vent: - dead",
            "deck: - dead",
            "eyepatch: Flip",
            "paper: Fold plane",
            "carbon paper: - dead",
        };
        Assert.Equal(string.Join("\n", expected), string.Join("\n", lines));
    }
}
