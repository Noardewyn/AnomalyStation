// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/persistence/trophies.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the trophies the curator's display cases keep between rounds in data/trophy_items.json (tg's older
// data/npc_saves/TrophyItems.json is read once and deleted), shown again as holographic showpieces, and the admin Trophy
// Manager's list.

/// trophy data datum, for admin manipulation
// tg: code/controllers/subsystem/persistence/trophies.dm:2
public partial class datum_trophy_data : datum
{
    /// path of the item the trophy will try to mimic, null if path_string is invalid
    // tg: code/controllers/subsystem/persistence/trophies.dm:4
    public object path;

    /// the message that appears under the item
    // tg: code/controllers/subsystem/persistence/trophies.dm:6
    public object message;

    /// the key of the one who placed the item in the trophy case
    // tg: code/controllers/subsystem/persistence/trophies.dm:8
    public object placer_key;

    // tg: code/controllers/subsystem/persistence/trophies.dm:35
    public virtual void load_from_json(DmList json_data = null)
    {
        path = json_data["path"];
        message = json_data["message"];
        placer_key = json_data["placer_key"];
    }

    // tg: code/controllers/subsystem/persistence/trophies.dm:40
    public virtual DmList to_json()
    {
        DmList new_data = Dm.list();
        new_data["path"] = path;
        new_data["message"] = message;
        new_data["placer_key"] = placer_key;
        new_data["is_valid"] = Dm.truthy(text2path(Dm.str(path))) ? TRUE : FALSE;
        return new_data;
    }
}

public partial class datum_controller_subsystem_persistence
{
    /// Loads the trophies from the source file, and places a few in trophy display cases.
    // tg: code/controllers/subsystem/persistence/trophies.dm:11
    public virtual void load_trophies()
    {
        DmList raw_saved_trophies = Dm.list();
        if (Dm.truthy(fexists("data/npc_saves/TrophyItems.json")))
        {
            DmFileRef json_file = Dm.file("data/npc_saves/TrophyItems.json");
            if (!Dm.truthy(fexists(json_file)))
                return;
            var json = Dm.json_decode(file2text(json_file)) as DmList;
            if (!Dm.truthy(json))
                return;
            raw_saved_trophies = json["data"] as DmList;
            fdel("data/npc_saves/TrophyItems.json");
        }
        else
        {
            DmFileRef json_file = Dm.file("data/trophy_items.json");
            if (!Dm.truthy(fexists(json_file)))
                return;
            var json = Dm.json_decode(file2text(json_file)) as DmList;
            if (!Dm.truthy(json))
                return;
            raw_saved_trophies = json["data"] as DmList;
        }

        foreach (object raw_json in Dm.each(raw_saved_trophies))
        {
            var parsed_trophy_data = Dm.@new<datum_trophy_data>();
            parsed_trophy_data.load_from_json(raw_json as DmList);
            saved_trophies.Add(parsed_trophy_data);
        }

        set_up_trophies();
    }

    /// Returns a list for the admin trophy panel.
    // tg: code/controllers/subsystem/persistence/trophies.dm:49
    public virtual DmList trophy_ui_data()
    {
        DmList ui_data = Dm.list();
        foreach (datum_trophy_data data in Dm.each_cast<datum_trophy_data>(saved_trophies))
        {
            DmList pdata = data.to_json();
            pdata["ref"] = REF(data);
            Dm.append(ref ui_data, Dm.list(pdata));
        }

        return ui_data;
    }

    /// Puts trophies into trophy cases.
    // tg: code/controllers/subsystem/persistence/trophies.dm:63
    public virtual void set_up_trophies()
    {
        DmList valid_trophies = Dm.list();

        foreach (datum_trophy_data data in Dm.each_cast<datum_trophy_data>(saved_trophies))
        {
            if (data == null) //sanity for incorrect deserialization
                continue;

            Type path = text2path(Dm.str(data.path));
            if (path == null) //If the item no longer exist, ignore it
                continue;

            valid_trophies.Add(data);
        }

        foreach (obj_structure_displaycase_trophy trophy_case in Dm.each_cast<obj_structure_displaycase_trophy>(GLOB.trophy_cases))
        {
            if (!Dm.truthy(valid_trophies.len))
                break;

            if (trophy_case.showpiece != null)
                continue;

            trophy_case.set_up_trophy(pick_n_take(valid_trophies) as datum_trophy_data);
        }
    }

    ///Collects trophies from all existing trophy cases.
    // tg: code/controllers/subsystem/persistence/trophies.dm:88
    public virtual void collect_trophies()
    {
        foreach (obj_structure_displaycase_trophy trophy_case in Dm.each_cast<obj_structure_displaycase_trophy>(GLOB.trophy_cases))
            save_trophy(trophy_case);

        DmFileRef json_file = Dm.file("data/trophy_items.json");
        DmList file_data = Dm.list();
        DmList converted_data = Dm.list();

        foreach (datum_trophy_data data in Dm.each_cast<datum_trophy_data>(saved_trophies))
            converted_data = Dm.add(converted_data, Dm.list(data.to_json())) as DmList;

        converted_data = remove_duplicate_trophies(converted_data) as DmList;

        file_data["data"] = converted_data;
        fdel(json_file);
        Dm.output_to(json_file, Dm.json_encode(file_data));
    }

    ///gets the list of json trophies, and deletes the ones with an identical path and message
    // tg: code/controllers/subsystem/persistence/trophies.dm:106
    public virtual object remove_duplicate_trophies(DmList trophies = null)
    {
        DmList ukeys = Dm.list();
        DmList dot = Dm.list();
        foreach (DmList trophy in Dm.each_cast<DmList>(trophies))
        {
            string tkey = Dm.text("[]-[]", trophy["path"], trophy["message"]);
            if (Dm.truthy(ukeys[tkey]))
                continue;
            dot = Dm.add(dot, Dm.list(trophy)) as DmList;
            ukeys[tkey] = TRUE;
        }
        return dot;
    }

    ///If there is a trophy in the trophy case, saved it, if the trophy was not a holo trophy and has a message attached.
    // tg: code/controllers/subsystem/persistence/trophies.dm:118
    public virtual void save_trophy(obj_structure_displaycase_trophy trophy_case = null)
    {
        if (!Dm.truthy(trophy_case.holographic_showpiece) && trophy_case.showpiece != null && Dm.truthy(trophy_case.trophy_message))
        {
            var data = Dm.@new<datum_trophy_data>();
            data.path = trophy_case.showpiece.type;
            data.message = trophy_case.trophy_message;
            data.placer_key = trophy_case.placer_key;
            saved_trophies.Add(data);
        }
    }
}
