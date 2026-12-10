// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/persistence/trophy_fishes.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the fish on a persistent trophy mount (the bar's), kept in data/trophy_fishes.json under the mount's id.
public partial class datum_controller_subsystem_persistence
{
    // tg: code/controllers/subsystem/persistence/trophy_fishes.dm:1-8  (file-local defines)
    private const string PERSISTENCE_FISH_ID = "fish_id";
    private const string PERSISTENCE_FISH_NAME = "fish_name";
    private const string PERSISTENCE_FISH_SIZE = "fish_size";
    private const string PERSISTENCE_FISH_WEIGHT = "fish_weight";
    private const string PERSISTENCE_FISH_MATERIAL = "fish_material";
    private const string PERSISTENCE_FISH_CATCHER = "fish_catcher";
    private const string PERSISTENCE_FISH_CATCH_DATE = "fish_catch_date";
    private const string PERSISTENCE_FISH_TRAITS = "fish_traits";

    ///Instantiate a fish, then set its size, weight, eventually materials and finally add it to the mount.
    // tg: code/controllers/subsystem/persistence/trophy_fishes.dm:11
    public virtual async DmTask load_trophy_fish(obj_structure_fish_mount mount = null)
    {
        if (!Dm.truthy(mount.persistence_id))
            return;
        if (trophy_fishes_database == null)
            trophy_fishes_database = Dm.@new<datum_json_database>("data/trophy_fishes.json");

        var data = trophy_fishes_database.get_key(mount.persistence_id) as DmList;
        if (!Dm.truthy(length(data)))
            return;
        object fish_id = data[PERSISTENCE_FISH_ID];
        if (!Dm.truthy(fish_id)) //For a reason or another, the id isn't there
            return;
        // PORT(harness): a world without the fishing subsystem (the toy worlds) has no catchable fish to look the id up in.
        Type fish_path = SSfishing?.catchable_fish?[fish_id] as Type;
        if (fish_path == null) //the fish was removed, uh uh.
            return;
        var fish = await Dm.new_async(fish_path, mount, /* apply_qualities = */ FALSE) as obj_item_fish;
        var traits_text = data[PERSISTENCE_FISH_TRAITS] as DmList;
        if (traits_text != null)
        {
            DmList traits = Dm.list();
            foreach (object text_path in Dm.each(traits_text))
            {
                Type path = text2path(Dm.str(text_path));
                if (path != null)
                    Dm.combine(traits, path);
            }
            fish.fish_traits = traits;
        }
        await fish.apply_traits();
        await fish.update_size_and_weight(data[PERSISTENCE_FISH_SIZE], data[PERSISTENCE_FISH_WEIGHT]);
        Type material_path = text2path(Dm.str(data[PERSISTENCE_FISH_MATERIAL]));
        if (material_path != null)
        {
            //setting the list otherwise seems to cause some issues, thank you Byond.
            DmList mat_list = Dm.list();
            mat_list[material_path] = fish.weight;
            await fish.set_custom_materials(mat_list);
        }
        await fish.persistence_load(data);
        fish.name = Dm.str(data[PERSISTENCE_FISH_NAME]);
        await fish.set_status(FISH_DEAD, silent: TRUE);
        fish.catch_date = data[PERSISTENCE_FISH_CATCH_DATE];
        await mount.add_fish(fish, from_persistence: TRUE, catcher: data[PERSISTENCE_FISH_CATCHER]);
    }

    // tg: code/controllers/subsystem/persistence/trophy_fishes.dm:50
    public virtual async DmTask save_trophy_fish(obj_structure_fish_mount mount = null)
    {
        obj_item_fish fish = mount.mounted_fish;
        if (fish == null || !Dm.truthy(mount.persistence_id))
            return;
        if (trophy_fishes_database == null)
            trophy_fishes_database = Dm.@new<datum_json_database>("data/trophy_fishes.json");

        DmList data = Dm.list();
        object fish_id = fish.fish_id;
        if (fish.fish_id_redirect_path != null)
            fish_id = Dm.initial(fish.fish_id_redirect_path, (obj_item_fish p) => p.fish_id);

        data[PERSISTENCE_FISH_ID] = fish_id;
        data[PERSISTENCE_FISH_NAME] = fish.name;
        data[PERSISTENCE_FISH_SIZE] = fish.size;
        data[PERSISTENCE_FISH_WEIGHT] = Dm.num(fish.weight) / fish.material_weight_mult;
        var material = await fish.get_master_material() as datum_material;
        data[PERSISTENCE_FISH_MATERIAL] = Dm.text("[]", material?.type);
        data[PERSISTENCE_FISH_CATCHER] = fish.catcher_name;
        data[PERSISTENCE_FISH_CATCH_DATE] = fish.catch_date;
        DmList traits = Dm.list();
        foreach (object trait_path in Dm.each(fish.fish_traits))
            traits.Add(Dm.text("[]", trait_path));
        data[PERSISTENCE_FISH_TRAITS] = traits;

        fish.persistence_save(data);
        trophy_fishes_database.set_key(mount.persistence_id, data);
    }
}
