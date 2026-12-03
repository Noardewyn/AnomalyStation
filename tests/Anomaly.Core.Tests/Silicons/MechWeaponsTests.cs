using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Silicons;

/// <summary>
/// The exosuit weapons whose shots lean on the exosuit itself: the Odysseus' syringe gun fills each dart from its own reagent store,
/// one syringe's volume at a time, and spends a loaded syringe per shot (syringe.dm:35); the mounted taser's electrodes keep the tase
/// going off the chassis' cell and let go once the chassis' equipment is disabled (stun.dm:155).
/// </summary>
public class MechWeaponsTests
{
    private const int LineY = 4, Second = 20;

    private static datum_reagents Reagents(atom a) => (datum_reagents)a.reagents;

    [Fact]
    public void AnOdysseusSyringeGunShootsADartOfItsOwnReagents()
    {
        var r = new AudioRoom(12, 9, seed: 16711);
        mob_living_carbon_human bob = r.Join(2, LineY, "Bob");
        mob_living_carbon_human rob = r.Dummy(6, LineY);
        var mech = r.In(() => Dm.@new<obj_vehicle_sealed_mecha_odysseus>(locate(3, LineY, 1)));
        var gun = r.In(() => Dm.@new<obj_item_mecha_parts_mecha_equipment_medical_syringe_gun>(mech.loc));
        var syringe = r.In(() => Dm.@new<obj_item_reagent_containers_syringe>(locate(3, LineY + 1, 1)));
        r.Step(Second);
        r.In(() => Waiting.NoSleep(gun.attach(mech, Dm.TRUE)));
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(mech.mob_enter(bob)))));
        r.Step(2);
        Assert.Same(mech, r.In(() => bob.loc));

        // the syringe beside the exosuit loads into the gun; the gun's store holds 30u of epinephrine
        r.In(() => { Waiting.Detach(gun.action(bob, syringe)); return 0; });
        r.Step();
        Assert.Same(gun, r.In(() => syringe.loc));
        Assert.Equal(1, r.In(() => Dm.num(gun.syringes?.len ?? 0)));
        r.In(() => Waiting.NoSleep(Reagents(gun).add_reagent(typeof(datum_reagent_medicine_epinephrine), 30)));

        r.In(() => { mech.weapons_safety = Dm.FALSE; return 0; });
        r.In(() => { Waiting.Detach(gun.action(bob, rob)); return 0; });
        r.Step(Second);

        // the dart carried one syringe's volume (15u) into Rob; the syringe was spent
        Assert.Equal(15f, r.In(() => Dm.num(Reagents(gun).total_volume)), 1);
        Assert.Equal(0, r.In(() => Dm.num(gun.syringes?.len ?? 0)));
        Assert.True(r.In(() => QDELETED(syringe)), "the shot syringe is gone");
        Assert.True(r.In(() => Dm.num(Reagents(rob).get_reagent_amount(typeof(datum_reagent_medicine_epinephrine)))) > 10,
            "Rob was not injected: " + string.Join("\n", r.Room.RuntimeText));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMountedTaserTasesOffTheChassisCellUntilItsEquipmentIsDisabled()
    {
        var r = new AudioRoom(12, 9, seed: 16712);
        mob_living_carbon_human bob = r.Join(2, LineY, "Bob");
        mob_living_carbon_human rob = r.Dummy(6, LineY);
        var mech = r.In(() => Dm.@new<obj_vehicle_sealed_mecha_gygax_dark_loaded>(locate(3, LineY, 1)));
        var taser = r.In(() => Dm.@new<obj_item_mecha_parts_mecha_equipment_weapon_energy_taser>(mech.loc));
        r.Step(Second);
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(mech.mob_enter(bob)))));
        r.Step(2);
        r.In(() => Waiting.NoSleep(taser.attach(mech, Dm.TRUE)));
        r.Step();
        Assert.Same(taser, r.In(() => mech.equip_by_category[MECHA_R_ARM]));

        // the pilot's eye (1.8 m) down at Rob's middle three tiles ahead
        string aim = "icon-x=16;icon-y=16;left=1;button=right;" + ClientSeam.AimParam(3 * 32, LineY * 32, 28.8, 90, -7.5);
        r.In(() => { mech.weapons_safety = Dm.FALSE; return 0; });
        r.In(() => { Waiting.Detach(taser.action(bob, rob, Dm.params2list(aim))); return 0; });
        r.Step(Second / 2);
        Assert.True(r.In(() => Dm.truthy(rob.has_status_effect(typeof(datum_status_effect_tased)))),
            "the electrodes missed Rob: " + string.Join("\n", r.Room.RuntimeText));

        // each tick of the tase draws a quarter second's STANDARD_CELL_CHARGE * 0.05 from the chassis' cell; the 0.25 s ticks
        // ride the fast processing's 0.2 s fires, so a second holds two or three of them
        float before = r.In(() => Dm.num(mech.get_charge()));
        r.Step(Second);
        float drawn = before - r.In(() => Dm.num(mech.get_charge()));
        float perTick = STANDARD_CELL_CHARGE * 0.05f * 0.25f;
        Assert.True(drawn >= 2 * perTick && drawn <= 3 * perTick, $"the tase drew {drawn} J in a second");
        Assert.True(r.In(() => Dm.truthy(rob.has_status_effect(typeof(datum_status_effect_tased)))));

        // a chassis whose equipment is disabled (an EMP) can no longer power the electrodes
        r.In(() => { mech.equipment_disabled = 1; return 0; });
        r.Step(Second / 2);
        Assert.False(r.In(() => Dm.truthy(rob.has_status_effect(typeof(datum_status_effect_tased)))), "the tase outlived the disabled equipment");
        r.AssertNoRuntimes();
    }
}
