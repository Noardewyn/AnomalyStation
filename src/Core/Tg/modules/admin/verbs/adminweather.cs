// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/adminweather.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1034): input_bitfield (an HTML checkbox page) is the number prompt of the flags' sum, as View Variables'
// bitfield editor. The pick lists are keyed by the path text (a typepath in a list the window shows is its text). BLACKBOX_LOG_ADMIN_VERB:
// the blackbox (not translated).

// tg: code/modules/admin/verbs/adminweather.dm:1  ADMIN_VERB(run_weather, R_ADMIN|R_FUN, "Run Weather", ...)
public partial class datum_admin_verb_run_weather : datum_admin_verb
{
    // tg: code/__DEFINES/weather.dm:31  GLOBAL_LIST_INIT(thunder_chance_options)
    internal static DmList thunder_chance_options() => Dm.list(
        Dm.kv("Relentless - The Sky is Angry, Very Angry", THUNDER_CHANCE_INSANE),
        Dm.kv("Abundant - A shocking amount of thunder", THUNDER_CHANCE_HIGH),
        Dm.kv("Regular - Standard Storm Activity", THUNDER_CHANCE_AVERAGE),
        Dm.kv("Occasional - A polite amount of thunder", THUNDER_CHANCE_RARE),
        Dm.kv("Rare - Like finding a four-leaf clover, but in the sky", THUNDER_CHANCE_VERY_RARE),
        Dm.kv("None - Admin Safe Space (Thunder Disabled)", 0));

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList weather_choices = Dm.list();
        foreach (Type weather_type in Dm.each_cast<Type>(valid_subtypesof(typeof(datum_weather))))
            weather_choices[Dm.text("[]", weather_type)] = weather_type;

        object weather_name = await tgui_input_list(user, "Choose a weather to run", "Weather", weather_choices);
        if (!Dm.truthy(weather_name))
            return;
        var weather_choice = weather_choices[weather_name] as Type;
        if (weather_choice == null)
            return;

        turf current_turf = get_turf(user.mob);
        object z_level = await tgui_input_number(user, "Z-Level to target", "Z-Level", current_turf?.z, world.maxz, 1);
        if (!isnum(z_level))
            return;

        object custom_choice = await tgui_alert(user, "How would you like to run the weather settings?", "Custom Weather", Dm.list("Default", "Custom", "Cancel"));
        switch (Dm.str(custom_choice))
        {
            case "Default":
                SSweather.run_weather(weather_choice, z_level); // default settings
                message_admins(Dm.text("[] started weather of type [] on the z-level [].", key_name_admin(user), weather_choice, z_level));
                log_admin(Dm.text("[] started weather of type [] on the z-level [].", key_name(user), weather_choice, z_level));
                return;
            case "Cancel":
                return;
        }

        DmList area_choices = Dm.list();
        foreach (area area_instance in Dm.each_cast<area>(GLOB.areas))
        {
            string area_key = Dm.text("[]", area_instance.GetType());
            if (area_choices[area_key] is not DmList)
                area_choices[area_key] = Dm.list();
            Dm.append((DmList)area_choices[area_key], area_instance);
        }

        object area_name = await tgui_input_list(user, "Select an area for weather to target", "Target Area", area_choices);
        if (!Dm.truthy(area_name))
            return;
        var area_choice = area_choices[area_name] as DmList;
        if (area_choice == null)
            return;

        object weather_bitflags = await tgui_input_number(user, "Weather flags - Select the flags for your weather event (the sum of the flags)", "weather_flags", Dm.initial(weather_choice, (datum_weather p) => p.weather_flags), 16777215, 0);
        if (weather_bitflags == null)
            return;

        Type reagent_choice = null;
        if (Dm.truthy(Dm.bitand(weather_bitflags, Dm.bitor(WEATHER_TURFS, WEATHER_MOBS))))
        {
            object reagent_option = await tgui_alert(user, "Would you like to make the weather use a custom reagent?", "Weather Reagent", Dm.list("Yes", "No", "Cancel"));
            switch (Dm.str(reagent_option))
            {
                case "Cancel":
                    return;
                case "Yes":
                {
                    DmList reagent_choices = Dm.list();
                    foreach (Type reagent_type in Dm.each_cast<Type>(subtypesof(typeof(datum_reagent))))
                        reagent_choices[Dm.text("[]", reagent_type)] = reagent_type;

                    object reagent_name = await tgui_input_list(user, "Select a reagent for the rain", "Rain Reagent", reagent_choices);
                    if (!Dm.truthy(reagent_name))
                        return;
                    reagent_choice = reagent_choices[reagent_name] as Type;
                    break;
                }
            }
        }

        object thunder_value = null;
        if (Dm.truthy(Dm.bitand(weather_bitflags, WEATHER_THUNDER)))
        {
            DmList thunder_choices = thunder_chance_options();
            object thunder_choice = await tgui_input_list(user, "How much thunder would you like", "Thunder", thunder_choices);
            if (!Dm.truthy(thunder_choice))
                return;
            thunder_value = thunder_choices[thunder_choice];
        }

        DmList weather_data = Dm.list(
            Dm.kv(WEATHER_FORCED_AREAS, area_choice),
            Dm.kv(WEATHER_FORCED_FLAGS, weather_bitflags),
            Dm.kv(WEATHER_FORCED_THUNDER, thunder_value),
            Dm.kv(WEATHER_FORCED_REAGENT, reagent_choice));

        SSweather.run_weather(weather_choice, z_level, weather_data);

        message_admins(Dm.text("[] started weather of type [] on the z-level [].", key_name_admin(user), weather_choice, z_level));
        log_admin(Dm.text("[] started weather of type [] on the z-level [].", key_name(user), weather_choice, z_level));
    }
}

// tg: code/modules/admin/verbs/adminweather.dm:87  ADMIN_VERB(stop_weather, R_ADMIN|R_DEBUG, "Stop All Active Weather", ...)
public partial class datum_admin_verb_stop_weather : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        log_admin(Dm.text("[] stopped all currently active weather.", key_name(user)));
        message_admins(Dm.text("[] stopped all currently active weather.", key_name_admin(user)));
        foreach (datum_weather current_weather in Dm.each_cast<datum_weather>(SSweather.processing.Copy()))
        {
            if (Dm.truthy(Dm.@in(current_weather, SSweather.processing)))
                current_weather.end();
        }
        await DmTask.CompletedTask;
    }
}
