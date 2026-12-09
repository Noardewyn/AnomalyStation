// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/spawnobjasmob.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/admin/verbs/spawnobjasmob.dm:1  ADMIN_VERB(spawn_obj_as_mob, R_SPAWN, "Spawn Object-Mob", ...)
// DEVIATION(DV1075): present_pref_like_picker (one settings window) becomes one tgui prompt per setting, in the window's order.
public partial class datum_admin_verb_spawn_obj_as_mob : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_spawn_obj_as_mob), "/datum/admin_verb/spawn_obj_as_mob/proc/__avd_do_verb", "object", VERB_ARG_TYPE_TYPEPATH, null, VERB_ARG_SOURCE_INPUT);
    }

    // One setting of the picker: a text or a number is typed, a boolean is Yes or No, a type is picked among typesof(path) and a ckey
    // among the clients, as tg's picker does (datums/browser.dm:409-430). Null: the admin cancelled.
    private static async DmTask<object> ask_setting(client user, string desc, string type, object value, Type path)
    {
        switch (type)
        {
            case "datum":
                // the picker keeps the old value when nothing is picked
                return await pick_closest_path(null, make_types_fancy(typesof(path)) as DmList) ?? value;
            case "ckey":
                return await tgui_input_list(user, Dm.text("[]?", desc), "Customize mob", Dm.add(Dm.list("none"), GLOB.directory) as DmList) ?? value;
            case "number":
                return await tgui_input_number(user, desc, "Customize mob", value, 1000000000, -1000000000, round_value: FALSE);
            case "boolean":
                return await tgui_alert(user, desc, "Customize mob", Dm.list("Yes", "No"));
            default:
                return await tgui_input_text(user, desc, "Customize mob", Dm.str(value), encode: FALSE);
        }
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object chosen = await pick_closest_path(structured_args["object"], make_types_fancy(subtypesof(typeof(obj))) as DmList);

        if (!Dm.truthy(chosen))
            return;

        // name, type and starting value of every setting, in the window's order
        var asked = new (string key, string desc, string type, object value, Type path)[]
        {
            ("name", "Name", "string", "Bob", null),
            ("maxhealth", "Max. health", "number", 100, null),
            ("access", "Access ID", "datum", "Default", typeof(obj_item_card_id)),
            ("objtype", "Base obj type", "datum", Dm.text("[]", chosen), typeof(obj)),
            ("googlyeyes", "Googly eyes", "boolean", "No", null),
            ("disableai", "Disable AI", "boolean", "Yes", null),
            ("idledamage", "Damaged while idle", "boolean", "No", null),
            ("dropitem", "Drop obj on death", "boolean", "Yes", null),
            ("mobtype", "Base mob type", "datum", Dm.text("[]", typeof(mob_living_basic_mimic_copy)), typeof(mob_living_basic_mimic_copy)),
            ("ckey", "ckey", "ckey", "none", null),
        };
        DmList mainsettings = Dm.list();
        foreach (var (key, desc, type, value, path) in asked)
        {
            object answer = await ask_setting(user, desc, type, value, path);
            if (answer == null) // the window's button was not "OK"
                return;
            mainsettings[key] = answer;
        }

        object chosen_obj = text2path(Dm.str(mainsettings["objtype"]));

        object basemob = text2path(Dm.str(mainsettings["mobtype"]));
        if (!ispath(basemob, typeof(mob_living_basic_mimic_copy)) || !ispath(chosen_obj, typeof(obj)))
        {
            to_chat(user.mob, "Mob or object path invalid", confidential: TRUE);
            return; // tg carries on to `new` a null path here
        }

        var copy = await Dm.new_async((Type)chosen_obj, get_turf(user.mob)) as obj;
        var mimic = await Dm.new_async((Type)basemob, get_turf(user.mob), copy, user.mob, Dm.eq(mainsettings["dropitem"], "Yes") ? FALSE : TRUE, Dm.eq(mainsettings["googlyeyes"], "Yes") ? FALSE : TRUE) as mob_living_basic_mimic_copy;

        if (Dm.eq(mainsettings["disableai"], "Yes"))
        {
            qdel(mimic.ai_controller);
            mimic.ai_controller = null;
        }

        if (Dm.eq(mainsettings["idledamage"], "No"))
            mimic.idledamage = FALSE;

        if (Dm.truthy(mainsettings["access"]))
        {
            object newaccess = text2path(Dm.str(mainsettings["access"]));
            if (ispath(newaccess))
            {
                var id = await Dm.new_async((Type)newaccess) as obj_item_card_id; //cant do initial on lists
                if (id != null) // the picker offers only ID cards; a typed path may be another type
                    await mimic.AddComponent(typeof(datum_component_simple_access), id.access);
                qdel(id);
            }
        }

        if (Dm.truthy(mainsettings["maxhealth"]))
        {
            if (!isnum(mainsettings["maxhealth"]))
                mainsettings["maxhealth"] = text2num(mainsettings["maxhealth"]);
            if (Dm.num(mainsettings["maxhealth"]) > 0)
                mimic.maxHealth = Dm.num(mainsettings["maxhealth"]);
        }

        if (Dm.truthy(mainsettings["name"]))
            mimic.real_name = mimic.name = Dm.str(html_decode(Dm.str(mainsettings["name"])));

        if (!Dm.eq(mainsettings["ckey"], "none"))
            mimic.ckey = Dm.str(mainsettings["ckey"]);

        log_admin(Dm.text("[] spawned a sentient object-mob [] from [] at []", key_name(user.mob), mimic, chosen_obj, AREACOORD(user.mob)));
    }
}
