// Translated from tgstation (snapshot 1d99bd7f): code/modules/cargo/packs/costumes_toys.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The toy packs' own fills: the costume crate's clown tank, the toy, card and sticker crates and the surplus Christmas gifts. The var blocks are generated (D111).

// tg: code/modules/cargo/packs/costumes_toys.dm:144
public partial class datum_supply_pack_costumes_toys_costume : datum_supply_pack_costumes_toys
{
    // tg: code/modules/cargo/packs/costumes_toys.dm:170
    public override async DmTask<object> fill(obj container = null)
    {
        await base.fill(container);
        object funny_gas_internals;
        funny_gas_internals = pick(Dm.sub(subtypesof(typeof(obj_item_tank_internals_emergency_oxygen_engi_clown)), typeof(obj_item_tank_internals_emergency_oxygen_engi_clown)));
        await Dm.new_async((Type)funny_gas_internals, container);
        return null;
    }
}

// tg: code/modules/cargo/packs/costumes_toys.dm:176
public partial class datum_supply_pack_costumes_toys_randomised_toys : datum_supply_pack_costumes_toys_randomised
{
    // tg: code/modules/cargo/packs/costumes_toys.dm:187
    public override async DmTask<object> fill(obj container = null)
    {
        object the_toy;
        for (int i = 1; i <= num_contained; i++)
        {
            if (prob(50))
                the_toy = pick_weight(GLOB.arcade_prize_pool);
            else
                the_toy = typeof(obj_effect_spawner_random_entertainment_plushie_delux);
            await Dm.new_async((Type)the_toy, container);
        }
        return null;
    }
}

// tg: code/modules/cargo/packs/costumes_toys.dm:229
public partial class datum_supply_pack_costumes_toys_randomised_tcg : datum_supply_pack_costumes_toys_randomised
{
    // tg: code/modules/cargo/packs/costumes_toys.dm:240
    public override async DmTask<object> fill(obj container = null)
    {
        object cardpacktype;
        for (int i = 1; i <= 10; i++)
        {
            cardpacktype = pick(subtypesof(typeof(obj_item_cardpack)));
            await Dm.new_async((Type)cardpacktype, container);
        }
        return null;
    }
}

// tg: code/modules/cargo/packs/costumes_toys.dm:246
public partial class datum_supply_pack_costumes_toys_stickers : datum_supply_pack_costumes_toys
{
    // tg: code/modules/cargo/packs/costumes_toys.dm:253
    public override async DmTask<object> fill(obj container = null)
    {
        obj crate = container;
        float count = rand(1, 2);
        for (int i = 1; i <= count; i++)
            await Dm.new_async<obj_item_storage_box_stickers>(crate);

        if (prob(30)) // a pair of googly eyes because funny
            await Dm.new_async<obj_item_storage_box_stickers_googly>(crate);
        return null;
    }
}

// tg: code/modules/cargo/packs/costumes_toys.dm:285
public partial class datum_supply_pack_costumes_toys_christmas : datum_supply_pack_costumes_toys
{
    // tg: code/modules/cargo/packs/costumes_toys.dm:294
    public override async DmTask<object> fill(obj container = null)
    {
        obj crate = container;
        DmList mail_recipients = Dm.list();
        foreach (mob_living_carbon_human human in Dm.each<mob_living_carbon_human>(GLOB.player_list))
        {
            if (Dm.eq(human.stat, DEAD) || human.mind == null)
                continue;
            // Skip wizards, nuke ops, cyborgs; They're not written down as employees
            if (!Dm.truthy(Dm.bitand(human.mind.assigned_role.job_flags, JOB_CREW_MEMBER)))
                continue;
            Dm.append(ref mail_recipients, human.mind);
        }

        float gifts = rand(4, 6);
        for (int i = 1; i <= gifts; i++)
        {
            var gift = await Dm.new_async<obj_item_gift_anything>(crate);
            var recipient = pick_n_take(mail_recipients) as datum_mind;
            if (recipient != null)
                gift.assign_recipient(recipient);
            else
                qdel(gift);
        }
        return null;
    }
}
