// Translated from tgstation (snapshot 1d99bd7f): code/modules/clothing/neck/collar_bomb.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the collar bomb, which sticks to the neck it is locked on and, set off by its big yellow button or a pulse of its
// wire (datums/wires/collar_bomb.cs), counts five seconds down over its wearer's head and takes that head off. The var blocks are
// generated (D111).

///Special neckwear that kills its wearer if triggered, by either its specific remote or assemblies.
// tg: code/modules/clothing/neck/collar_bomb.dm:3
public partial class obj_item_clothing_neck_collar_bomb : obj_item_clothing_neck
{
    // tg: code/modules/clothing/neck/collar_bomb.dm:23
    [DmParams("mapload", "button")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload);
        obj_item_collar_bomb_button button = Dm.arg<obj_item_collar_bomb_button>(__extra, 0);
        this.button = button;
        if (button != null)
            button.collar = this;
        set_wires(Dm.@new<datum_wires_collar_bomb>(this));
        Waiting.NoSleep(AddElement(typeof(datum_element_cuffable_item)));
        return dot;
    }

    // tg: code/modules/clothing/neck/collar_bomb.dm:30
    public override object Destroy(float? force = null)
    {
        if (button != null)
            button.collar = null;
        button = null;
        return base.Destroy(force);
    }

    // tg: code/modules/clothing/neck/collar_bomb.dm:35
    public override object create_moth_snack()
    {
        return null;
    }

    // tg: code/modules/clothing/neck/collar_bomb.dm:38
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        if (user.get_item_by_slot(ITEM_SLOT_NECK) == this)
            return dot;
        Dm.append(ref dot, span_tinynotice(I18n.T("It has a [] panel that could be interacted with...", EXAMINE_HINT(I18n.T("wire")))));
        return dot;
    }

    // tg: code/modules/clothing/neck/collar_bomb.dm:44
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (!Dm.truthy(is_wire_tool(tool)))
            return await base.item_interaction(user, tool, modifiers, __extra);

        await wires.interact(user);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/clothing/neck/collar_bomb.dm:51
    public override async DmTask equipped__proc(mob user = null, object slot = null, float? initial = null)
    {
        await base.equipped__proc(user, slot, initial);
        if (Dm.eq(slot, ITEM_SLOT_NECK))
            ADD_TRAIT(this, TRAIT_NODROP, INNATE_TRAIT);
    }

    // tg: code/modules/clothing/neck/collar_bomb.dm:56
    public override async DmTask<object> dropped(mob user = null, float? silent = null, params object[] __extra)
    {
        object dot = await base.dropped(user, silent, __extra);
        REMOVE_TRAIT(this, TRAIT_NODROP, INNATE_TRAIT);
        return dot;
    }

    // tg: code/modules/clothing/neck/collar_bomb.dm:60
    public virtual async DmTask explosive_countdown(object ticks_left = null)
    {
        active = TRUE;
        float left = Dm.num(ticks_left);
        if (left > 0)
        {
            playsound(this, Dm.resource("sound/items/timer.ogg"), 30, FALSE);
            balloon_alert_to_viewers(Dm.text("[]", left));
            left--;
            _addtimer(Dm.@new<datum_callback>(this, nameof(explosive_countdown), left), 1 * SECONDS, file: "code/modules/clothing/neck/collar_bomb.dm", line: 66);
            return;
        }

        playsound(this, Dm.resource("sound/effects/snap.ogg"), 75, TRUE);
        if (!ishuman(loc))
        {
            balloon_alert_to_viewers(I18n.T("dud..."));
            active = FALSE;
            return;
        }
        var brian = (mob_living_carbon_human)loc;
        if (brian.get_item_by_slot(ITEM_SLOT_NECK) != this)
        {
            balloon_alert_to_viewers(I18n.T("dud..."));
            active = FALSE;
            return;
        }
        visible_message(span_warning(I18n.T("[] goes off, outright decapitating []!", this, brian)), span_hear(I18n.T("You hear a fleshy boom!")));
        playsound(this, SFX_EXPLOSION, 30, TRUE);
        await brian.apply_damage(200, BRUTE, BODY_ZONE_HEAD);
        var myhead = brian.get_bodypart(BODY_ZONE_HEAD) as obj_item_bodypart_head;
        if (myhead != null)
            await myhead.dismember();
        brian.investigate_log(Dm.text("has been decapitated by [].", this), INVESTIGATE_DEATHS);
        flash_color(brian, flash_color: COLOR_RED, flash_time: 1 * SECONDS);
        qdel(this);
    }
}

///The button that detonates the collar.
// tg: code/modules/clothing/neck/collar_bomb.dm:90
public partial class obj_item_collar_bomb_button : obj_item
{
    // tg: code/modules/clothing/neck/collar_bomb.dm:101
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        object dot = await base.attack_self(user, modifiers, __extra);
        if (Dm.truthy(DOING_INTERACTION_WITH_TARGET(user, this)))
            return dot;
        balloon_alert_to_viewers(I18n.T("pushing the button..."));
        if (!Dm.truthy(await do_after(user, 1.2f * SECONDS, target: this)))
            return dot;
        playsound(user, Dm.resource("sound/machines/click.ogg"), 25, TRUE);
        if (collar == null || Dm.truthy(collar.active))
            return dot;
        await collar.explosive_countdown(ticks_left: 5);
        if (!ishuman(collar?.loc))
            return dot;
        var brian = (mob_living_carbon_human)collar.loc;
        if (brian.get_item_by_slot(ITEM_SLOT_NECK) == collar)
            brian.investigate_log(Dm.text("has had their [] triggered by [] via yellow button.", collar, user), INVESTIGATE_DEATHS);
        return dot;
    }

    // tg: code/modules/clothing/neck/collar_bomb.dm:119
    public override object Destroy(float? force = null)
    {
        if (collar != null)
            collar.button = null;
        collar = null;
        return base.Destroy(force);
    }
}
