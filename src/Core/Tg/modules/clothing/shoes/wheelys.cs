// Translated from tgstation (snapshot 1d99bd7f): code/modules/clothing/shoes/wheelys.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the wheelys, the roller skates and the ski shoes, whose button pops their wheels (or skis) out as a skateboard
// vehicle the wearer rides (scooter.cs). The var blocks are generated (D111), but the wheelys' own: its wheels var holds the
// vehicle's path until Initialize makes the vehicle, so it is an object here and the generated constructor is kept below.

// tg: code/modules/clothing/shoes/wheelys.dm:1
public partial class obj_item_clothing_shoes_wheelys : obj_item_clothing_shoes
{
    ///False means wheels are not popped out
    // tg: code/modules/clothing/shoes/wheelys.dm:19
    public float wheelToggle = FALSE;
    ///The vehicle associated with the shoes (a path until made)
    // tg: code/modules/clothing/shoes/wheelys.dm:21
    public object wheels = typeof(obj_vehicle_ridden_scooter_skateboard_wheelys);

    private obj_vehicle_ridden_scooter_skateboard_wheelys wheels_vehicle => wheels as obj_vehicle_ridden_scooter_skateboard_wheelys;

    // tg: code/modules/clothing/shoes/wheelys.dm:1  (the generated constructor, kept here: hand mode, see the header)
    public obj_item_clothing_shoes_wheelys()
    {
        name = "Wheely-Heels";
        desc = "Uses patented retractable wheel technology. Never sacrifice speed for style - not that this provides much of either.";
        icon = Dm.resource("icons/map_icons/clothing/shoes.dmi");
        worn_icon = Dm.resource("icons/mob/large-worn-icons/64x64/feet.dmi");
        icon_state = "/obj/item/clothing/shoes/wheelys";
        post_init_icon_state = "sneakers";
        worn_icon_state = "wheelys";
        inhand_icon_state = "sneakers_back";
        greyscale_config = typeof(datum_greyscale_config_sneakers_wheelys);
        greyscale_config_inhand_left = typeof(datum_greyscale_config_sneakers_inhand_left);
        greyscale_config_inhand_right = typeof(datum_greyscale_config_sneakers_inhand_right);
        greyscale_colors = "#545454#ffffff";
        worn_x_dimension = 64;
        worn_y_dimension = 64;
        clothing_flags = 256; // parent_type::clothing_flags | LARGE_WORN_ICON
    }

    // tg: code/modules/clothing/shoes/wheelys.dm:17  (the generated var initializer, kept here: hand mode)
    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        actions_types = Dm.list(typeof(datum_action_item_action_wheelys)); // tg: code/modules/clothing/shoes/wheelys.dm:17
    }

    // tg: code/modules/clothing/shoes/wheelys.dm:23
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_update_icon_updates_onmob)));
        wheels = Dm.@new((Type)wheels, null);
        wheels_vehicle.link_shoes(this);
        return dot;
    }

    // tg: code/modules/clothing/shoes/wheelys.dm:29
    [DmParams("user", "action")]
    public override async DmTask<object> ui_action_click(mob user = null, object actiontype = null)
    {
        if (!isliving(user))
            return null;
        if (!(user.get_item_by_slot(ITEM_SLOT_FEET) is obj_item_clothing_shoes_wheelys))
        {
            balloon_alert(user, I18n.T("must be worn!"));
            return null;
        }
        if (!wheels_vehicle.is_occupant(user))
            wheelToggle = FALSE;
        if (Dm.truthy(wheelToggle))
        {
            await wheels_vehicle.unbuckle_mob(user as mob_living);
            wheelToggle = FALSE;
            return null;
        }
        await wheels_vehicle.forceMove(get_turf(user));
        await wheels_vehicle.setDir(user.dir);
        await wheels_vehicle.buckle_mob(user as mob_living);
        wheelToggle = TRUE;
        return null;
    }

    // tg: code/modules/clothing/shoes/wheelys.dm:46
    public override async DmTask<object> dropped(mob user = null, float? silent = null, params object[] __extra)
    {
        if (Dm.truthy(wheelToggle))
        {
            await wheels_vehicle.unbuckle_mob(user as mob_living);
            wheelToggle = FALSE;
        }
        return await base.dropped(user, silent, __extra);
    }

    // tg: code/modules/clothing/shoes/wheelys.dm:52
    public virtual async DmTask toggle_wheels(object status = null)
    {
        if (Dm.truthy(status))
            worn_icon_state = Dm.text($"{initial(this, "worn_icon_state")}-on");
        else
            worn_icon_state = Dm.text($"{initial(this, "worn_icon_state")}");
        playsound(this, Dm.resource("sound/items/weapons/tap.ogg"), 10, TRUE);
        update_appearance();
    }

    // tg: code/modules/clothing/shoes/wheelys.dm:60
    public override object Destroy(float? force = null)
    {
        if (wheels is datum made)
        {
            qdel(made);
            wheels = null;
        }
        return base.Destroy(force);
    }
}
