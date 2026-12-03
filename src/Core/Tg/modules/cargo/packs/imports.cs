// Translated from tgstation (snapshot 1d99bd7f): code/modules/cargo/packs/imports.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The imports' own fills: the dumpster's corpse, the mafia starter pack and the cargo shuttle's air upgrade. The var blocks are generated (D111).

// tg: code/modules/cargo/packs/imports.dm:84
public partial class datum_supply_pack_imports_dumpstercorpse : datum_supply_pack_imports
{
    // tg: code/modules/cargo/packs/imports.dm:92
    public override async DmTask<object> generate(atom A = null, datum_bank_account paying_account = null, Type crate_override = null)
    {
        object dot = await base.generate(A, paying_account, crate_override);
        var corpse = Dm.locate<mob_living_carbon_human>(dot);
        await corpse.death();
        return dot;
    }
}

// tg: code/modules/cargo/packs/imports.dm:131
public partial class datum_supply_pack_imports_mafia : datum_supply_pack_imports
{
    // tg: code/modules/cargo/packs/imports.dm:138
    public override async DmTask<object> fill(obj container = null)
    {
        obj our_crate = container;
        for (int items = 1; items <= 4; items++)
        {
            await Dm.new_async<obj_effect_spawner_random_clothing_mafia_outfit>(our_crate);
            await Dm.new_async<obj_item_virgin_mary>(our_crate);
            if (prob(30)) //Not all mafioso have mustaches, some people also find this item annoying.
                await Dm.new_async<obj_item_clothing_mask_fakemoustache_italian>(our_crate);
        }
        if (prob(10)) //A little extra sugar every now and then to shake things up.
            await Dm.new_async<obj_item_switchblade>(our_crate);
        return null;
    }
}

// tg: code/modules/cargo/packs/imports.dm:366
public partial class datum_supply_pack_imports_fan_upgrade : datum_supply_pack_imports
{
    // tg: code/modules/cargo/packs/imports.dm:380
    public override async DmTask<object> generate(atom A = null, datum_bank_account paying_account = null, Type crate_override = null)
    {
        if (Dm.truthy(SSshuttle.renew_cargo_air))
            return await base.generate(A, paying_account, crate_override);

        foreach (obj spawnpoint in Dm.each_cast<obj>(GLOB.cargo_shuttle_flaps_landmarks))
        {
            await Dm.new_async<obj_structure_plasticflaps>(spawnpoint.loc);
            SSshuttle.renew_cargo_air = TRUE;
            order_flags = ORDER_INVISIBLE;
        }
        return await base.generate(A, paying_account, crate_override);
    }
}
