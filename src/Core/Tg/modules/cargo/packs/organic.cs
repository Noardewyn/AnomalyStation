// Translated from tgstation (snapshot 1d99bd7f): code/modules/cargo/packs/organic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The pizza crate's own fill: its random pizzas, the rare infinite box with its report, the pizza bomb and the romerol pizza. The var blocks are generated (D111).

// tg: code/modules/cargo/packs/organic.dm:177
public partial class datum_supply_pack_organic_pizza : datum_supply_pack_organic
{
    // tg: code/modules/cargo/packs/organic.dm:209
    public override async DmTask<object> fill(obj container = null)
    {
        object dot = await base.fill(container);
        obj new_crate = container;
        DmList rng_pizza_list = pizza_types.Copy();
        bool add_romerol = prob(romerol_chance);
        for (int i = 1; i <= 5; i++)
        {
            if (add_anomalous(new_crate))
                continue;
            if (add_boombox(new_crate))
                continue;
            obj_item_pizzabox pizzabox = await add_normal_pizza(new_crate, rng_pizza_list);
            var pizza = pizzabox.pizza as obj_item_food_pizza;
            if (add_romerol && pizza != null)
            {
                await ((datum_reagents)pizza.reagents).add_reagent(typeof(datum_reagent_romerol), pizza.slices_left);
                add_romerol = false;
                log_game(Dm.text("A romerol pizza (as []) was created in a pizza crate delivery.", pizza));
                message_admins(Dm.text("A romerol pizza (as []) was created in a pizza crate delivery.", pizza));
            }
        }
        return dot;
    }

    /// adds the chance for an infinite pizza box
    // tg: code/modules/cargo/packs/organic.dm:226
    public virtual bool add_anomalous(obj new_crate = null)
    {
        if (Dm.truthy(anomalous_box_provided))
            return false;
        if (!prob(infinite_pizza_chance))
            return false;
        Dm.@new<obj_item_pizzabox_infinite>(new_crate);
        anomalous_box_provided = TRUE;
        log_game("An anomalous pizza box was provided in a pizza crate at during cargo delivery.");
        if (prob(50))
        {
            _addtimer(Dm.@new<datum_callback>(this, nameof(anomalous_pizza_report)), rand(30 * SECONDS, 180 * SECONDS), file: "code/modules/cargo/packs/organic.dm", line: 235);
            message_admins("An anomalous pizza box was provided in a pizza crate at during cargo delivery.");
        }
        else
            message_admins("An anomalous pizza box was silently created with no command report in a pizza crate delivery.");
        return true;
    }

    /// adds a chance of a pizza bomb replacing a pizza
    // tg: code/modules/cargo/packs/organic.dm:242
    public virtual bool add_boombox(obj new_crate = null)
    {
        if (Dm.truthy(boombox_provided))
            return false;
        if (!prob(bomb_pizza_chance))
            return false;
        Type boombox_type = prob(bomb_dud_chance) ? typeof(obj_item_pizzabox_bomb) : typeof(obj_item_pizzabox_bomb_armed);
        Dm.@new(boombox_type, new_crate);
        boombox_provided = TRUE;
        log_game("A pizza box bomb was created by a pizza crate delivery.");
        message_admins("A pizza box bomb has arrived in a pizza crate delivery.");
        return true;
    }

    /// adds a randomized pizza from the pizza list
    // tg: code/modules/cargo/packs/organic.dm:255
    public virtual async DmTask<obj_item_pizzabox> add_normal_pizza(obj new_crate = null, DmList rng_pizza_list = null)
    {
        object randomize_pizza = pick_weight(rng_pizza_list);
        Dm.remove(ref rng_pizza_list, randomize_pizza);
        var new_pizza_box = await Dm.new_async<obj_item_pizzabox>(new_crate);
        var pizza = await Dm.new_async((Type)randomize_pizza, new_pizza_box) as obj_item_food_pizza;
        new_pizza_box.pizza = pizza;
        pizza.slice();
        new_pizza_box.boxtag = pizza.boxtag;
        new_pizza_box.boxtag_set = TRUE;
        new_pizza_box.update_appearance(Dm.bitor(UPDATE_ICON, UPDATE_DESC));
        return new_pizza_box;
    }

    /// tells crew that an infinite pizza box exists, half of the time, based on a roll in the anamolous box proc
    // tg: code/modules/cargo/packs/organic.dm:267
    public virtual void anomalous_pizza_report()
    {
        print_command_report(I18n.T("[], our anomalous materials divison has reported a missing object that is highly likely to have been sent to your station during a routine cargo delivery. Please search all crates and manifests provided with the delivery and return the object if is located. The object resembles a standard <b>\\[DATA EXPUNGED\\]</b> and is to be considered <b>\\[REDACTED\\]</b> and returned at your leisure. Note that objects the anomaly produces are specifically attuned exactly to the individual opening the anomaly; regardless of species, the individual will find the object edible and it will taste great according to their personal definitions, which vary significantly based on person and species.", station_name()));
    }
}
