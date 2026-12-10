// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/addict.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the addict quirks' choices); the var blocks are generated.

public static partial class GlobalProcs
{
    // tg: code/modules/client/preferences/addict.dm:1
    public static DmList setup_junkie_addictions(DmList possible_addictions = null)
    {
        DmList dot = possible_addictions;
        foreach (Type addiction in Dm.each_cast<Type>(dot))
        {
            Dm.remove(ref dot, addiction);
            dot[Dm.initial(addiction, (datum_reagent p) => p.name)] = addiction;
        }
        return dot;
    }

    // tg: code/modules/client/preferences/addict.dm:7
    public static DmList setup_smoker_addictions(DmList possible_addictions = null)
    {
        DmList dot = possible_addictions;
        foreach (Type addiction in Dm.each_cast<Type>(dot))
        {
            Dm.remove(ref dot, addiction);
            dot[format_text(Dm.initial(addiction, (atom p) => p.name))] = addiction; // Format text to remove \improper used in cigarette packs
        }
        return dot;
    }
}

// tg: code/modules/client/preferences/addict.dm:14
public partial class datum_preference_choiced_junkie : datum_preference_choiced
{
    // tg: code/modules/client/preferences/addict.dm:20
    public override DmList init_possible_values()
    {
        return (DmList)Dm.add(Dm.list("Random"), assoc_to_keys(GLOB.possible_junkie_addictions));
    }

    // tg: code/modules/client/preferences/addict.dm:23
    public override object create_default_value()
    {
        return "Random";
    }

    // tg: code/modules/client/preferences/addict.dm:26
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        return Dm.@in(Dm.initial(typeof(datum_quirk_item_quirk_addict_junkie), (datum_quirk p) => p.name), preferences.all_quirks) ? TRUE : FALSE;
    }

    // tg: code/modules/client/preferences/addict.dm:31
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}

// tg: code/modules/client/preferences/addict.dm:34
public partial class datum_preference_choiced_smoker : datum_preference_choiced
{
    // tg: code/modules/client/preferences/addict.dm:40
    public override DmList init_possible_values()
    {
        return (DmList)Dm.add(Dm.list("Random"), assoc_to_keys(GLOB.possible_smoker_addictions));
    }

    // tg: code/modules/client/preferences/addict.dm:43
    public override object create_default_value()
    {
        return "Random";
    }

    // tg: code/modules/client/preferences/addict.dm:46
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        return Dm.@in(Dm.initial(typeof(datum_quirk_item_quirk_addict_smoker), (datum_quirk p) => p.name), preferences.all_quirks) ? TRUE : FALSE;
    }

    // tg: code/modules/client/preferences/addict.dm:51
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}

// tg: code/modules/client/preferences/addict.dm:54
public partial class datum_preference_choiced_alcoholic : datum_preference_choiced
{
    // tg: code/modules/client/preferences/addict.dm:60
    public override DmList init_possible_values()
    {
        return (DmList)Dm.add(Dm.list("Random"), assoc_to_keys(GLOB.possible_alcoholic_addictions));
    }

    // tg: code/modules/client/preferences/addict.dm:63
    public override object create_default_value()
    {
        return "Random";
    }

    // tg: code/modules/client/preferences/addict.dm:66
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        return Dm.@in(Dm.initial(typeof(datum_quirk_item_quirk_addict_alcoholic), (datum_quirk p) => p.name), preferences.all_quirks) ? TRUE : FALSE;
    }

    // tg: code/modules/client/preferences/addict.dm:71
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}
