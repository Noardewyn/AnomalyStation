// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/curse_announcement.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The var block is generated.

/**
 * # curse announcement element!
 *
 * Bespoke element that sends a harrowing message when you first pick up an item, applying a spooky color outline and renaming the item.
 * For most items, it will announce when picked up. If the item can be equipped, though, it will only announce when the item is worn.
 * Possible improvements for the future: add an option to allow the cursed affix to be a prefix. right now only coded for suffixes
 */
// tg: code/datums/elements/curse_announcement.dm:8
public partial class datum_element_curse_announcement : datum_element
{
    // tg: code/datums/elements/curse_announcement.dm:20
    [DmParams("target", "announcement_message", "filter_color", "new_name", "fantasy_component")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object announcement_message = Dm.arg(__extra, 0);
        object filter_color = Dm.arg(__extra, 1);
        object new_name = Dm.arg(__extra, 2);
        datum_component_fantasy fantasy_component = Dm.arg<datum_component_fantasy>(__extra, 3);
        object dot = await base.Attach(target, __extra);
        if (!isitem(target))
            return ELEMENT_INCOMPATIBLE;
        obj_item cursed_item = target as obj_item;
        this.announcement_message = announcement_message;
        this.filter_color = filter_color;
        this.new_name = new_name;
        this.fantasy_component = WEAKREF(fantasy_component) as datum_weakref;
        if (Dm.truthy(cursed_item.slot_equipment_priority)) //if it can equip somewhere, only go active when it is actually done
            RegisterSignal(cursed_item, COMSIG_ITEM_EQUIPPED, nameof(on_equipped));
        else
            RegisterSignal(cursed_item, COMSIG_ITEM_PICKUP, nameof(on_pickup));
        return dot;
    }

    // tg: code/datums/elements/curse_announcement.dm:34
    public override object Detach(datum target = null, params object[] __extra)
    {
        object dot = base.Detach(target, __extra);
        UnregisterSignal(target, Dm.list(COMSIG_ITEM_EQUIPPED, COMSIG_ITEM_PICKUP));
        return dot;
    }

    // tg: code/datums/elements/curse_announcement.dm:38
    [SignalHandler]
    public virtual void on_equipped(obj_item cursed_item = null, mob equipper = null, object slot = null)
    {
        if (Dm.truthy(Dm.bitand(cursed_item.slot_flags, slot)))
            announce(cursed_item, equipper);
    }

    // tg: code/datums/elements/curse_announcement.dm:43
    [SignalHandler]
    public virtual void on_pickup(obj_item cursed_item = null, mob grabber = null)
    {
        announce(cursed_item, grabber);
    }

    // tg removes the element by its type alone, so it finds no bespoke element to detach (it was attached with its
    // arguments): the element stays, and each later pickup or equip announces again. Kept as tg has it.
    // tg: code/datums/elements/curse_announcement.dm:47
    public virtual void announce(obj_item cursed_item = null, mob cursed = null)
    {
        //this is from rpgloot, remove the quality suffix to format the name correctly
        string quality_suffix_text = null;
        datum_component_fantasy perchance_to_dream = fantasy_component?.resolve() as datum_component_fantasy;
        if (perchance_to_dream != null)
        {
            quality_suffix_text = Dm.text(" []", perchance_to_dream.quality);
            cursed_item.name = replacetext(cursed_item.name, quality_suffix_text, "") as string;
        }

        //modifications to the item so it looks cursed
        to_chat(cursed, span_userdanger(Dm.text("[]", announcement_message)));
        cursed_item.add_filter("cursed_item", 9, Dm.list(Dm.kv("type", "outline"), Dm.kv("color", filter_color), Dm.kv("size", 1)));
        cursed_item.name = Dm.text("[][]", cursed_item, new_name);

        //this is from rpgloot, readd the quality suffix
        if (Dm.truthy(quality_suffix_text))
            cursed_item.name += quality_suffix_text;
        cursed_item.RemoveElement(typeof(datum_element_curse_announcement));
    }
}
