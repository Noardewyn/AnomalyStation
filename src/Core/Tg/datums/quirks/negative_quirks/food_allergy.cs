// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/food_allergy.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the quirk's var block and the constant data are generated.

// tg: code/datums/quirks/negative_quirks/food_allergy.dm:1 (interleaved types, rules 1.9)
public partial class datum_controller_global_vars
{
    // tg: code/datums/quirks/negative_quirks/food_allergy.dm:1  GLOBAL_LIST_INIT(possible_food_allergies, list(...))
    public DmList possible_food_allergies;

    // tg: code/datums/quirks/negative_quirks/food_allergy.dm:1  (GLOBAL_MANAGED(possible_food_allergies, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalpossible_food_allergies()
    {
        possible_food_allergies = Dm.list(
            Dm.kv("Alcohol", ALCOHOL),
            Dm.kv("Bugs", BUGS),
            Dm.kv("Dairy", DAIRY),
            Dm.kv("Fruit", FRUIT),
            Dm.kv("Grain", GRAIN),
            Dm.kv("Meat", MEAT),
            Dm.kv("Nuts", NUTS),
            Dm.kv("Seafood", SEAFOOD),
            Dm.kv("Sugar", SUGAR),
            Dm.kv("Vegetables", VEGETABLES));
        Dm.append(ref gvars_datum_init_order, "possible_food_allergies");
    }
}

// tg: code/datums/quirks/negative_quirks/food_allergy.dm:14
public partial class datum_quirk_item_quirk_food_allergic : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/negative_quirks/food_allergy.dm:31
    public override DmTask add(client client_source = null)
    {
        if (target_foodtypes != NONE) // Already set, don't care
            return DmTask.CompletedTask;

        object desired_allergy = client_source?.prefs.read_preference(typeof(datum_preference_choiced_food_allergy));
        if (!Dm.truthy(desired_allergy))
            desired_allergy = "Random";
        if (!Dm.eq(desired_allergy, "Random"))
        {
            target_foodtypes = Dm.num(GLOB.possible_food_allergies[desired_allergy]);
            if (target_foodtypes != NONE) // Got a preference, don't care
                return DmTask.CompletedTask;
        }

        target_foodtypes = Dm.num(pick(assoc_to_values(GLOB.possible_food_allergies) as DmList));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/food_allergy.dm:43
    public override async DmTask add_unique(client client_source = null)
    {
        object what_are_we_actually_killed_by = english_list(bitfield_to_list(target_foodtypes, FOOD_FLAGS_IC()) as DmList); // This should never be more than one thing but just in case we can support it
        // tg reads client_source.mob unchecked: with no client (a quirk given by an admin or a test) the proc runtimes here and
        // gives no dogtag
        if (client_source == null)
            return;
        to_chat(client_source.mob, span_info(I18n.T("You are allergic to []. Watch what you eat!", what_are_we_actually_killed_by)));

        var dogtag = Dm.@new<obj_item_clothing_accessory_dogtag_allergy>(quirk_holder, what_are_we_actually_killed_by);
        await give_item_to_holder(dogtag, Dm.list(LOCATION_BACKPACK, LOCATION_HANDS), flavour_text: I18n.T("Keep it close around the kitchen."), notify_player: TRUE);
    }

    // FOOD_FLAGS_IC (__DEFINES/food.dm:76): a list literal, a new list at every use
    private static DmList FOOD_FLAGS_IC() => Dm.list("Meat", "Vegetables", "Raw food", "Junk food", "Grain", "Fruits", "Dairy products", "Fried food", "Alcohol", "Sugary food", "Gross food", "Toxic food", "Pineapples", "Breakfast food", "Clothing", "Nuts", "Seafood", "Oranges", "Bugs", "Gore", "Rocks", "Eggs");
}
