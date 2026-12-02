// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/tools/spess_knife.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the spess knife, a folding multi-tool whose radial unfolds a knife (butchering, eye stabs), a screwdriver or
// wirecutters, and now and then (more often for the clumsy) the wrong tool. The var block is generated (D111).

// tg: code/game/objects/items/tools/spess_knife.dm:3
public partial class obj_item_spess_knife : obj_item
{
    // tg: code/game/objects/items/tools/spess_knife.dm:1  #define NO_TOOL "fold"
    public const string NO_TOOL = "fold";

    // tg: code/game/objects/items/tools/spess_knife.dm:27
    public override object get_all_tool_behaviours()
    {
        return Dm.list(TOOL_KNIFE, TOOL_SCREWDRIVER, TOOL_WIRECUTTER);
    }

    // tg: code/game/objects/items/tools/spess_knife.dm:30
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_butchering),
            Dm.named("speed", 8 * SECONDS),
            Dm.named("effectiveness", 100),
            Dm.named("disabled", TRUE)));
        string base_state = Dm.str(Dm.initial(this, "icon_state"));
        options = Dm.list(
            Dm.kv(NO_TOOL, image(icon: Dm.resource("icons/obj/tools.dmi"), icon_state: base_state)),
            Dm.kv(TOOL_KNIFE, image(icon: Dm.resource("icons/obj/tools.dmi"), icon_state: Dm.text("[]_[]", base_state, TOOL_KNIFE))),
            Dm.kv(TOOL_SCREWDRIVER, image(icon: Dm.resource("icons/obj/tools.dmi"), icon_state: Dm.text("[]_[]", base_state, TOOL_SCREWDRIVER))),
            Dm.kv(TOOL_WIRECUTTER, image(icon: Dm.resource("icons/obj/tools.dmi"), icon_state: Dm.text("[]_[]", base_state, TOOL_WIRECUTTER))));
        return dot;
    }

    // tg: code/game/objects/items/tools/spess_knife.dm:45
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        object dot = await base.attack_self(user, modifiers, __extra);
        object old_tool_behaviour = tool_behaviour;
        object new_tool_behaviour = await show_radial_menu(user, this, options, require_near: TRUE, tooltips: TRUE);
        if (new_tool_behaviour == null || Dm.eq(new_tool_behaviour, tool_behaviour))
            return dot;
        if (Dm.eq(new_tool_behaviour, NO_TOOL))
            tool_behaviour = null;
        else
            tool_behaviour = new_tool_behaviour;

        float mistake_chance = HAS_TRAIT(user, TRAIT_CLUMSY) ? wrong_tool_prob * 5 : wrong_tool_prob;
        bool mistake_occured = false;
        if (tool_behaviour != null && prob(mistake_chance))
        {
            do
                pick_tool(); // Pick random tool, excluding the desired and current one
            while (Dm.eq(tool_behaviour, new_tool_behaviour) || Dm.eq(tool_behaviour, old_tool_behaviour));
            mistake_occured = true;
        }

        if (tool_behaviour == null)
        {
            update_weight_class(WEIGHT_CLASS_TINY);
            balloon_alert(user, I18n.T("folded"));
        }
        else
        {
            update_weight_class(WEIGHT_CLASS_SMALL);
            balloon_alert(user, mistake_occured ? I18n.T("oops! [] out", tool_behaviour) : I18n.T("[] out", tool_behaviour));
        }

        update_tool_parameters();
        update_appearance(UPDATE_ICON_STATE);
        playsound(this, Dm.resource("sound/items/weapons/empty.ogg"), 50, TRUE);
        return dot;
    }

    /// Used to pick random tool behavior for the knife
    // tg: code/game/objects/items/tools/spess_knife.dm:75
    public virtual void pick_tool()
    {
        tool_behaviour = pick_weight(Dm.list(
            Dm.kv(TOOL_KNIFE, 10),
            Dm.kv(TOOL_SCREWDRIVER, 10),
            Dm.kv(TOOL_WIRECUTTER, 10),
            Dm.kv(TOOL_WRENCH, 5),
            Dm.kv(TOOL_SHOVEL, 2),
            Dm.kv(TOOL_SAW, 2),
            Dm.kv(TOOL_ROLLINGPIN, 1)));
    }

    /// Used to update sounds and tool parameters during switching
    // tg: code/game/objects/items/tools/spess_knife.dm:87
    public virtual void update_tool_parameters()
    {
        var butchering = GetComponent(typeof(datum_component_butchering)) as datum_component_butchering;
        butchering.butchering_enabled = Dm.eq(tool_behaviour, TOOL_KNIFE) ? TRUE : FALSE;
        RemoveElement(typeof(datum_element_eyestab));
        System.Type reference = null;
        switch (tool_behaviour)
        {
            case TOOL_KNIFE:
                force = 8;
                reference = typeof(obj_item_knife);
                Waiting.NoSleep(AddElement(typeof(datum_element_eyestab)));
                break;
            case TOOL_SCREWDRIVER:
                force = 4;
                reference = typeof(obj_item_screwdriver);
                Waiting.NoSleep(AddElement(typeof(datum_element_eyestab)));
                break;
            case TOOL_WIRECUTTER:
                force = 4;
                reference = typeof(obj_item_wirecutters);
                break;
            case TOOL_WRENCH:
                force = 4;
                reference = typeof(obj_item_wrench);
                break;
            case TOOL_SHOVEL:
                force = 6;
                reference = typeof(obj_item_shovel);
                break;
            case TOOL_SAW:
                force = 6;
                reference = typeof(obj_item_knife); // There is no manual saw in the game ATM to refer
                break;
            case TOOL_ROLLINGPIN:
                force = 6;
                reference = typeof(obj_item_kitchen_rollingpin);
                break;
            default:
                force = 0;
                break;
        }
        if (reference == null)
        {
            sharpness = NONE;
            hitsound = Dm.initial(this, "hitsound");
            usesound = Dm.initial(this, "usesound");
        }
        else
        {
            sharpness = Dm.num(Dm.initial(reference, "sharpness"));
            hitsound = Dm.initial(reference, "hitsound");
            usesound = Dm.initial(reference, "usesound");
        }
    }

    // tg: code/game/objects/items/tools/spess_knife.dm:129
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);

        if (Dm.truthy(tool_behaviour))
            Dm.append(ref dot, I18n.T("It has a [] extended out.", tool_behaviour));
        else
            Dm.append(ref dot, I18n.T("It's folded."));
        return dot;
    }

    // tg: code/game/objects/items/tools/spess_knife.dm:137
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        icon_state = (string)Dm.initial(this, "icon_state");

        if (Dm.truthy(tool_behaviour))
            icon_state += Dm.text("_[]", sanitize_css_class_name(tool_behaviour));

        if (Dm.truthy(tool_behaviour))
            inhand_icon_state = Dm.text("[]_unfolded", Dm.initial(this, "inhand_icon_state"));
        else
            inhand_icon_state = Dm.initial(this, "inhand_icon_state");

        return await base.update_icon_state(__extra);
    }
}
