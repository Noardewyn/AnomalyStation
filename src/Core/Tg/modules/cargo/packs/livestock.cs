// Translated from tgstation (snapshot 1d99bd7f): code/modules/cargo/packs/livestock.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The livestock packs' own fills: the extra animals, the cat and corgi variants and the stasis crate. The var blocks are generated (D111).

// tg: code/modules/cargo/packs/livestock.dm:5
public partial class datum_supply_pack_critter_stasis : datum_supply_pack_critter
{
    // tg: code/modules/cargo/packs/livestock.dm:8
    public override async DmTask<object> fill(obj container = null)
    {
        object dot = await base.fill(container);
        foreach (mob_living stasis_mob in Dm.each<mob_living>(container))
            await stasis_mob.apply_status_effect(typeof(datum_status_effect_grouped_stasis), STASIS_CRATE_EFFECT);
        return dot;
    }
}

// tg: code/modules/cargo/packs/livestock.dm:20
public partial class datum_supply_pack_critter_parrot : datum_supply_pack_critter
{
    public override async DmTask<object> generate(atom A = null, datum_bank_account paying_account = null, Type crate_override = null)
    {
        object dot = await base.generate(A, paying_account, crate_override);
        for (int i = 1; i <= 4; i++)
            await Dm.new_async<mob_living_basic_parrot>(dot);
        return dot;
    }
}

// tg: code/modules/cargo/packs/livestock.dm:33
public partial class datum_supply_pack_critter_butterfly : datum_supply_pack_critter
{
    public override async DmTask<object> generate(atom A = null, datum_bank_account paying_account = null, Type crate_override = null)
    {
        object dot = await base.generate(A, paying_account, crate_override);
        for (int i = 1; i <= 49; i++)
            await Dm.new_async<mob_living_basic_butterfly>(dot);
        return dot;
    }
}

// tg: code/modules/cargo/packs/livestock.dm:49
public partial class datum_supply_pack_critter_cat : datum_supply_pack_critter
{
    public override async DmTask<object> generate(atom A = null, datum_bank_account paying_account = null, Type crate_override = null)
    {
        object dot = await base.generate(A, paying_account, crate_override);
        if (!prob(50))
            return dot;
        var delete_cat = Dm.locate<mob_living_basic_pet_cat>(dot);
        if (delete_cat == null)
            return dot;
        qdel(delete_cat);
        await Dm.new_async<mob_living_basic_pet_cat__proc>(dot);
        return dot;
    }
}

// tg: code/modules/cargo/packs/livestock.dm:76
public partial class datum_supply_pack_critter_corgi : datum_supply_pack_critter
{
    public override async DmTask<object> generate(atom A = null, datum_bank_account paying_account = null, Type crate_override = null)
    {
        object dot = await base.generate(A, paying_account, crate_override);
        if (prob(50))
        {
            var D = Dm.locate<mob_living_basic_pet_dog_corgi>(dot);
            if (Dm.eq(D.gender, FEMALE))
            {
                qdel(D);
                await Dm.new_async<mob_living_basic_pet_dog_corgi_lisa>(dot);
            }
        }
        return dot;
    }
}

// tg: code/modules/cargo/packs/livestock.dm:126
public partial class datum_supply_pack_critter_crab : datum_supply_pack_critter
{
    public override async DmTask<object> generate(atom A = null, datum_bank_account paying_account = null, Type crate_override = null)
    {
        object dot = await base.generate(A, paying_account, crate_override);
        for (int i = 1; i <= 49; i++)
            await Dm.new_async<mob_living_basic_crab>(dot);
        return dot;
    }
}

// tg: code/modules/cargo/packs/livestock.dm:235
public partial class datum_supply_pack_critter_garden_gnome : datum_supply_pack_critter
{
    public override async DmTask<object> generate(atom A = null, datum_bank_account paying_account = null, Type crate_override = null)
    {
        object dot = await base.generate(A, paying_account, crate_override);
        for (int i = 1; i <= 2; i++)
            await Dm.new_async<mob_living_basic_garden_gnome>(dot);
        return dot;
    }
}
