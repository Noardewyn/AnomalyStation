// Translated from tgstation (snapshot 1d99bd7f): code/_globalvars/lighting.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The light templates of the light debug windows (the var_light_debug_enabled var is in light_debug.cs). The subtype rows are generated.

public partial class datum_controller_global_vars
{
    /// Global list of all light template types
    // tg: code/_globalvars/lighting.dm:4  GLOBAL_LIST_INIT_TYPED(light_types, /datum/light_template, generate_light_types())
    public DmList light_types;

    // tg: code/_globalvars/lighting.dm:4
    public virtual void InitGloballight_types()
    {
        light_types = generate_light_types();
        Dm.append(ref gvars_datum_init_order, nameof(light_types));
    }
}

public static partial class GlobalProcs
{
    // tg: code/_globalvars/lighting.dm:7
    public static DmList generate_light_types()
    {
        DmList types = Dm.list();
        foreach (Type template_path in Dm.each_cast<Type>(typesof(typeof(datum_light_template))))
        {
            if (Dm.initial(template_path, (datum_light_template p) => p.ignore_type) == template_path)
                continue;
            var template = Dm.@new(template_path) as datum_light_template;
            types[template.id] = template;
        }
        return types;
    }

    /// The templates the two light windows list (tg writes the same loop in both windows' ui_static_data).
    // tg: code/modules/admin/verbs/light_debug.dm:211
    public static DmList light_template_static_data()
    {
        DmList data = Dm.list();
        DmList templates = Dm.list();
        DmList category_ids = Dm.list();
        data["templates"] = templates;
        data["category_ids"] = category_ids;
        foreach (object id in Dm.each(GLOB.light_types))
        {
            var template = GLOB.light_types[id] as datum_light_template;
            DmList insert = Dm.list();
            DmList light_info = Dm.list();
            light_info["name"] = template.name;
            light_info["power"] = template.power;
            light_info["range"] = template.range;
            light_info["color"] = template.color;
            light_info["angle"] = template.angle;
            insert["light_info"] = light_info;
            insert["description"] = template.desc;
            insert["id"] = template.id;
            insert["category"] = template.category;
            // the picture (tg's spritesheet class "light_fantastic_[id]" is the template's icon and state here)
            insert["icon"] = template.icon;
            insert["icon_state"] = template.icon_state;
            if (!Dm.truthy(category_ids[template.category]))
                category_ids[template.category] = Dm.list();
            Dm.append(category_ids[template.category] as DmList, id);
            templates[template.id] = insert;
        }

        var first_template = GLOB.light_types[GLOB.light_types[1]] as datum_light_template;
        data["default_id"] = first_template.id;
        data["default_category"] = first_template.category;
        return data;
    }
}

/// Light templates. They describe how a light looks, and links that to names/icons that can be used when templating/debugging
// tg: code/_globalvars/lighting.dm:17
public partial class datum_light_template : datum
{
    // tg: code/_globalvars/lighting.dm:43
    public override async DmTask New(params object[] __extra)
    {
        id = Dm.str(replacetext(Dm.text("[]", type), "/", "-"));
    }

    /// Create an atom with our light details
    // tg: code/_globalvars/lighting.dm:47
    public virtual async DmTask<atom> create(atom location = null, object direction = null)
    {
        var lad = await Dm.new_async(spawn_type, location) as atom;
        lad.light_flags = Dm.bitand(lad.light_flags, ~LIGHT_FROZEN);
        await lad.set_light(range, power, color, angle, l_on: TRUE);
        await lad.setDir(direction);

        lad.light_flags = Dm.bitor(lad.light_flags, LIGHT_FROZEN);
        return lad;
    }
}

/// Template that reads info off a light subtype
// tg: code/_globalvars/lighting.dm:59
public partial class datum_light_template_read_light : datum_light_template
{
    // tg: code/_globalvars/lighting.dm:63
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        if (!Dm.truthy(desc))
            desc = Dm.str(Dm.text("[]", path_to_read));
        if (!Dm.truthy(icon))
            icon = Dm.str(Dm.initial(path_to_read, (obj_machinery_light p) => p.icon));
        if (!Dm.truthy(icon_state))
            icon_state = Dm.str(Dm.initial(path_to_read, (obj_machinery_light p) => p.icon_state));
        range = Dm.initial(path_to_read, (obj_machinery_light p) => p.brightness);
        power = Dm.initial(path_to_read, (obj_machinery_light p) => p.bulb_power);
        color = Dm.str(Dm.initial(path_to_read, (obj_machinery_light p) => p.bulb_colour));
        angle = Dm.initial(path_to_read, (obj_machinery_light p) => p.light_angle);
        spawn_type = path_to_read;
    }
}
