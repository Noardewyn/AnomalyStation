using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The atmospherics and engineering machines' leftovers: a pipenet's gas colour (the gas visuals), the canister's shielding cell, the suit
/// storage unit's wires, the radio's and the APC's wires windows, the bowman headsets' ear protection and the mining headset's callouts.
/// </summary>
public class EngineeringMachineLeftoverTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        Listen(r);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.In(() => ADD_TRAIT(bob, TRAIT_ADVANCEDTOOLUSER, "test"));
        r.Step(Second);
        return (r, bob);
    }

    private static T Make<T>(AudioRoom r, atom where) where T : atom
    {
        T thing = r.In(() => Dm.@new<T>(where));
        r.Step(2);
        return thing;
    }

    private static T Hold<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item
    {
        T thing = Make<T>(r, r.In(() => who.loc as atom));
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(who.put_in_hands(thing)))));
        return thing;
    }

    private static string Examine(AudioRoom r, atom thing, mob user)
        => r.In(() => string.Join("\n", Dm.each(Waiting.NoSleep(thing.examine(user)) as DmList).Select(Dm.str)));

    [Fact]
    public void APipenetsGasColourBlendsItsGasesAndEveryPipeHoldsItsVisual()
    {
        var (r, bob) = Room(15701);
        var made = new List<obj_machinery_atmospherics_pipe_smart>();
        for (int x = 3; x <= 6; x++)
        {
            int xx = x;
            made.Add(r.In(() => Dm.@new<obj_machinery_atmospherics_pipe_smart>(locate(xx, 6, 1), TRUE, EAST)));
        }
        r.In(() => SSair.setup_template_machinery(Dm.list(made.Cast<object>().ToArray())));
        r.Step(Second);
        datum_pipeline net = r.In(() => made[0].parent);
        Assert.NotNull(net);
        obj_effect_abstract_gas_visual visual = r.In(() => net.GetGasVisual(Dm.resource("icons/obj/pipes_n_cables/!pipe_gas_overlays.dmi")));
        // one visual for the pipenet, in every member's vis_contents; an empty pipenet is black
        foreach (var pipe in made)
            Assert.True(r.In(() => Dm.@in(visual, pipe.vis_contents)));
        Assert.Equal(COLOR_BLACK, r.In(() => net.gasmix_color as string));

        // plasma enough to fill the colour: tg's plasma pink
        r.In(() =>
        {
            net.air.adjust_gas(typeof(datum_gas_plasma), 1000);
            net.update = TRUE;
        });
        r.Step(Second);
        Assert.Equal("#ffc0cb", r.In(() => net.gasmix_color as string));
        Assert.Equal("#ffc0cb", r.In(() => visual.color as string));

        // a little plasma in a big pipenet is a darker pink (the empty weight blends it toward black)
        r.In(() =>
        {
            net.air.remove_specific(typeof(datum_gas_plasma), Dm.num(((DmList)net.air.moles)[typeof(datum_gas_plasma)]) - 2);
            net.update = TRUE;
        });
        r.Step(Second);
        string dim = r.In(() => net.gasmix_color as string);
        Assert.NotEqual("#ffc0cb", dim);
        Assert.NotEqual(COLOR_BLACK, dim);
        DmList hsv = Dm.rgb2num(dim, COLORSPACE_HSV);
        Assert.True(Dm.num(hsv[3]) < 100, $"{dim} is darker than plasma's pink");

        // a pipe taken out of the pipenet leaves its visual
        obj_machinery_atmospherics_pipe_smart last = made[^1];
        r.In(() => qdel(last));
        r.Step(Second);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void BlendHSVKeepsTheEndsAndGoesTheShortWayRoundTheHue()
    {
        var (r, _) = Room(15702);
        r.In(() =>
        {
            Assert.Equal("#ff0000", BlendHSV("#ff0000", "#0000ff", 0));
            Assert.Equal("#00ff00", BlendHSV("#00ff00", "#ff00ff", 0));
            // red to blue the short way passes magenta, not green
            DmList mid = Dm.rgb2num(BlendHSV("#ff0000", "#0000ff", 0.5f) as string);
            Assert.True(Dm.num(mid[1]) > 100 && Dm.num(mid[3]) > 100 && Dm.num(mid[2]) < 30, "red and blue blend to magenta");
        });
    }

    [Fact]
    public void ACanistersShieldingCellGoesInThroughTheHatchAndIsPriedOut()
    {
        var (r, bob) = Room(15703);
        var can = Make<obj_machinery_portable_atmospherics_canister_air>(r, r.In(() => locate(5, 4, 1)));
        Assert.Null(r.In(() => can.internal_cell));
        Assert.Contains("no cell installed", Examine(r, can, bob));

        // a shut hatch refuses the cell
        var cell = Hold<obj_item_stock_parts_power_store_cell_high>(r, bob);
        r.In(() => Assert.Equal(ITEM_INTERACT_BLOCKING, Waiting.NoSleep(can.item_interaction(bob, cell))));
        Assert.Null(r.In(() => can.internal_cell));

        r.In(() => can.panel_open = TRUE);
        r.In(() => Assert.Equal(ITEM_INTERACT_SUCCESS, Waiting.NoSleep(can.item_interaction(bob, cell))));
        Assert.Same(cell, r.In(() => can.internal_cell));
        Assert.Same(can, r.In(() => cell.loc));
        Assert.Contains("of its total charge", Examine(r, can, bob));
        Assert.Equal(100f, r.In(() => Dm.num(((DmList)Waiting.NoSleep(can.ui_data(bob)))["cellCharge"])));

        // the crowbar drops it on the floor
        var bar = Hold<obj_item_crowbar>(r, bob);
        r.In(() => Assert.Equal(ITEM_INTERACT_SUCCESS, Waiting.NoSleep(can.crowbar_act(bob, bar))));
        Assert.Null(r.In(() => can.internal_cell));
        Assert.Same(r.In(() => can.loc), r.In(() => cell.loc));

        // a canister leaks when damaged (its gas leaker), and a map's canister starts with a high-capacity cell
        Assert.NotNull(r.In(() => can.GetComponent(typeof(datum_component_gas_leaker))));
        var mapped = r.In(() =>
        {
            float previous = SSatoms.initialized;
            SSatoms.initialized = INITIALIZATION_INNEW_MAPLOAD; // as the map loader makes it
            var made = Dm.@new<obj_machinery_portable_atmospherics_canister_plasma>(locate(6, 4, 1));
            SSatoms.initialized = previous;
            return made;
        });
        Assert.IsType<obj_item_stock_parts_power_store_cell_high>(r.In(() => mapped.internal_cell));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ASuitStorageUnitsWiresTurnItsUvAndSafetiesBehindTheOpenPanel()
    {
        var (r, bob) = Room(15704);
        var ssu = Make<obj_machinery_suit_storage_unit_standard_unit>(r, r.In(() => locate(5, 4, 1)));
        var wires = r.In(() => ssu.wires) as datum_wires_suit_storage_unit;
        Assert.NotNull(wires);
        Assert.False(r.In(() => wires.interactable(bob)));
        r.In(() => ssu.panel_open = TRUE);
        Assert.True(r.In(() => wires.interactable(bob)));

        Assert.Equal(0f, r.In(() => ssu.uv_super));
        r.In(() => Waiting.NoSleep(wires.pulse(WIRE_HACK, bob)));
        Assert.Equal(1f, r.In(() => ssu.uv_super));
        Assert.Contains("The UV bulb is glowing.", r.In(() => Dm.each(wires.get_status()).Select(Dm.str).ToList()));

        r.In(() => Waiting.NoSleep(wires.cut(WIRE_SAFETY, bob)));
        Assert.Equal(0f, r.In(() => ssu.safeties));
        r.In(() => Waiting.NoSleep(wires.cut(WIRE_SAFETY, bob)));
        Assert.Equal(1f, r.In(() => ssu.safeties));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ABowmanHeadsetKeepsAFlashbangsBangOutOfTheEars()
    {
        var (r, bob) = Room(15705);
        mob_living_carbon_human alice = r.Dummy(4, 6);
        r.Step(2);
        var bowman = Make<obj_item_radio_headset_headset_sec_alt>(r, r.In(() => bob.loc as atom));
        var plain = Make<obj_item_radio_headset_headset_sec>(r, r.In(() => alice.loc as atom));
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.equip_to_slot_if_possible(bowman, ITEM_SLOT_EARS)))));
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(alice.equip_to_slot_if_possible(plain, ITEM_SLOT_EARS)))));
        Assert.Equal(EAR_PROTECTION_NORMAL, r.In(() => Dm.num(bob.get_ear_protection())));
        Assert.Equal(0f, r.In(() => Dm.num(alice.get_ear_protection())));

        // both two tiles from the bang
        var bang = Make<obj_item_grenade_flashbang>(r, r.In(() => locate(6, 5, 1)));
        r.In(() => Waiting.Detach(bang.detonate()));
        r.Step(4);
        float Deaf(mob_living_carbon_human who) => r.In(() => (who.get_organ_slot(ORGAN_SLOT_EARS) as obj_item_organ_ears).temporary_deafness);
        Assert.Equal(0f, Deaf(bob));
        Assert.True(Deaf(alice) > 0f, "the unprotected ears ring");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheRadiosAndTheApcsWiresWindowsOpenOnlyWhenTheirPanelsAre()
    {
        var (r, bob) = Room(15706);
        var radio = Make<obj_item_radio>(r, r.In(() => bob.loc as atom));
        var wires = r.In(() => radio.wires) as datum_wires_radio;
        Assert.False(r.In(() => wires.interactable(bob)));
        r.In(() => radio.unscrewed = TRUE);
        Assert.True(r.In(() => wires.interactable(bob)));

        // a cyborg knows the engineering wires of an APC
        var apc = Make<obj_machinery_power_apc_auto_name_directional_north>(r, r.In(() => locate(5, 6, 1)));
        var apcWires = r.In(() => apc.wires) as datum_wires_apc;
        Assert.False(r.In(() => apcWires.can_reveal_wires(bob)));
        r.In(() => ADD_TRAIT(bob, TRAIT_KNOW_ENGI_WIRES, "test"));
        Assert.True(r.In(() => apcWires.can_reveal_wires(bob)));
        Assert.Contains("The AI connection light is on.", r.In(() => Dm.each(apcWires.get_status()).Select(Dm.str).ToList()));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMiningHeadsetsCalloutsWaitForTheEarsAndAToggle()
    {
        var (r, bob) = Room(15707);
        var headset = Make<obj_item_radio_headset_headset_cargo_mining>(r, r.In(() => bob.loc as atom));
        var callouts = r.In(() => headset.GetComponent(typeof(datum_component_callouts))) as datum_component_callouts;
        Assert.NotNull(callouts);
        Assert.Equal(0f, r.In(() => Dm.num(callouts.active)));
        Assert.Contains("Use ctrl-click to enable or disable callouts.", Examine(r, headset, bob));

        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.equip_to_slot_if_possible(headset, ITEM_SLOT_EARS)))));
        Assert.Same(bob, r.In(() => callouts.cur_user));
        r.In(() => callouts.on_ctrl_click(headset, bob));
        Assert.Equal(1f, r.In(() => Dm.num(callouts.active)));

        // a callout marker over a tile: tg's coloured point of the chosen option
        var marker = r.In(() => Waiting.NoSleep(bob.point_at(locate(6, 4, 1), TRUE, typeof(obj_effect_temp_visual_point_callout))) as obj_effect_temp_visual_point_callout);
        Assert.NotNull(marker);
        r.In(() => marker.set_callout(bob, typeof(datum_callout_option_danger)));
        Assert.Equal("danger", r.In(() => marker.icon_state as string));
        Assert.NotNull(r.In(() => marker.color));

        r.In(() => Waiting.NoSleep(bob.dropItemToGround(headset)));
        Assert.Null(r.In(() => callouts.cur_user));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheTypesMadeLiveAreCreatedAndDestroyedCleanly()
    {
        var (r, bob) = Room(15708);
        foreach (Type type in new[]
        {
            typeof(obj_item_radio_headset_syndicate_alt), typeof(obj_item_radio_headset_headset_sec_alt), typeof(obj_item_radio_headset_heads_captain_alt),
            typeof(obj_item_radio_headset_heads_hos_alt), typeof(obj_item_radio_headset_headset_cargo_mining), typeof(obj_item_radio_headset_headset_cent_alt),
            typeof(obj_machinery_suit_storage_unit_standard_unit), typeof(obj_machinery_portable_atmospherics_canister_nitrous_oxide),
            typeof(obj_effect_temp_visual_point_callout), typeof(obj_effect_abstract_gas_visual),
        })
        {
            atom thing = r.In(() => (atom)Dm.@new(type, locate(6, 4, 1)));
            r.Step(2);
            Assert.False(r.In(() => InertSeam.IsInert(thing)), type.Name + " is live");
            r.In(() => qdel(thing));
            r.Step(2);
        }
        foreach (Type type in new[] { typeof(datum_component_callouts), typeof(datum_wires_suit_storage_unit) })
            Assert.False(type.IsDefined(typeof(DmInertAttribute), inherit: false), type.Name + " is live");
        r.AssertNoRuntimes();
    }
}
