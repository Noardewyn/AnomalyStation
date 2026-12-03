// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/fantasy/_fantasy.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: an item's fantasy quality (a +N or -N after its name), its affixes and the bonuses they give. The var
// block is generated.

// tg: code/datums/components/fantasy/_fantasy.dm:1
public partial class datum_component_fantasy : datum_component
{
    // tg: code/datums/components/fantasy/_fantasy.dm:13  var/static/list/affixListing
    private static DmList affixListing
    {
        get => TgState.Current.datum_component_fantasy__affixListing;
        set => TgState.Current.datum_component_fantasy__affixListing = value;
    }

    /// affixes expects an initialized list
    // tg: code/datums/components/fantasy/_fantasy.dm:16
    [DmParams("quality", "affixes", "canFail", "announce")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object quality = Dm.arg(__extra, 0);
        DmList affixes = Dm.arg(__extra, 1) as DmList ?? Dm.list();
        object canFail = Dm.arg(__extra, 2) ?? FALSE;
        object announce = Dm.arg(__extra, 3) ?? FALSE;
        if (!isitem(parent) || HAS_TRAIT(parent, TRAIT_INNATELY_FANTASTICAL_ITEM))
            return COMPONENT_INCOMPATIBLE;

        this.quality = quality;
        if (this.quality == null)
            this.quality = random_quality();
        this.canFail = canFail;
        this.announce = announce;

        this.affixes = affixes;
        appliedComponents = Dm.list();
        if (Dm.truthy(affixes) && Dm.length(affixes) > 0)
            set_affixes();
        else
            random_affixes();
        return null;
    }

    // tg: code/datums/components/fantasy/_fantasy.dm:33
    public override object Destroy(float? force = null)
    {
        Waiting.NoSleep(unmodify());
        affixes = null;
        return base.Destroy(force);
    }

    // tg: code/datums/components/fantasy/_fantasy.dm:38
    public override async DmTask RegisterWithParent()
    {
        obj_item master = parent as obj_item;
        originalName = master.name;
        await modify();
        RegisterSignal(parent, COMSIG_STACK_CAN_MERGE, nameof(try_merge_stack));
    }

    // tg: code/datums/components/fantasy/_fantasy.dm:44
    [SignalHandler]
    public virtual object try_merge_stack(obj_item_stack to_merge = null, object in_hand = null)
    {
        return CANCEL_STACK_MERGE;
    }

    // tg: code/datums/components/fantasy/_fantasy.dm:48
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        await unmodify();
    }

    // tg: code/datums/components/fantasy/_fantasy.dm:51
    [DmParams("newComp", "original", "quality", "affixes", "canFail", "announce")]
    public override async DmTask InheritComponent(datum_component C = null, object i_am_original = null, params object[] __extra)
    {
        datum_component_fantasy newComp = C as datum_component_fantasy;
        object quality = Dm.arg(__extra, 0);
        object canFail = Dm.arg(__extra, 2);
        object announce = Dm.arg(__extra, 3);
        await unmodify();
        if (Dm.truthy(newComp))
        {
            this.quality = Dm.add(this.quality, newComp.quality);
            this.canFail = newComp.canFail;
            this.announce = newComp.announce;
        }
        else
        {
            this.quality = Dm.add(this.quality, quality);
            this.canFail = Dm.truthy(canFail) ? canFail : this.canFail;
            this.announce = Dm.truthy(announce) ? announce : this.announce;
        }
        await modify();
    }

    // tg: code/datums/components/fantasy/_fantasy.dm:63
    public virtual object random_quality()
    {
        object quality = Dm.pick_weighted((1, 15), (2, 14), (2, 13), (2, 12), (3, 11), (3, 10), (3, 9), (4, 8), (4, 7), (4, 6), (5, 5), (5, 4), (5, 3), (6, 2), (6, 1), (6, 0));
        if (prob(50))
            quality = Dm.neg(quality);
        return quality;
    }

    /// proc on creation for random affixes
    // tg: code/datums/components/fantasy/_fantasy.dm:70
    public virtual void random_affixes(object force = null)
    {
        float alignment = 0;
        if (Dm.ge(quality, 0))
            alignment = Dm.num(Dm.bitor(alignment, AFFIX_GOOD));
        if (Dm.le(quality, 0))
            alignment = Dm.num(Dm.bitor(alignment, AFFIX_EVIL));

        if (!Dm.truthy(affixListing))
        {
            affixListing = Dm.list();
            foreach (Type T in Dm.each<Type>(subtypesof(typeof(datum_fantasy_affix))))
            {
                datum_fantasy_affix affix = (datum_fantasy_affix)Dm.@new(T);
                affixListing[affix] = affix.weight;
            }
        }

        if (Dm.length(affixes) > 0)
        {
            if (!Dm.truthy(force))
                return;
            affixes = Dm.list();
        }

        float usedSlots = NONE;
        float slots = Dm.max(1, Dm.abs(Dm.num(quality)));
        for (float i = 1; i <= slots; i++) // We want at least 1 affix applied
        {
            datum_fantasy_affix affix = pick_weight(affixListing) as datum_fantasy_affix;
            if (Dm.truthy(Dm.bitand(affix.placement, usedSlots)))
                continue;
            if (!Dm.truthy(Dm.bitand(affix.alignment, alignment)))
                continue;
            if (!Dm.truthy(affix.validate(parent as obj_item)))
                continue;
            affixes.Add(affix);
            usedSlots = Dm.num(Dm.bitor(usedSlots, affix.placement));
        }
    }

    /// proc on creation for specific affixes given to the fantasy component
    // tg: code/datums/components/fantasy/_fantasy.dm:101
    public virtual void set_affixes(object force = null)
    {
        float usedSlots = NONE;
        foreach (datum_fantasy_affix affix in Dm.each<datum_fantasy_affix>(affixes)) // We want at least 1 affix applied
        {
            if (Dm.truthy(Dm.bitand(affix.placement, usedSlots)) || !Dm.truthy(affix.validate(parent as obj_item)))
            {
                affixes.Remove(affix); //bad affix (can't be added to this item)
                continue;
            }
            usedSlots = Dm.num(Dm.bitor(usedSlots, affix.placement));
        }
    }

    // tg: code/datums/components/fantasy/_fantasy.dm:109
    public virtual async DmTask modify()
    {
        obj_item master = parent as obj_item;
        await master.apply_fantasy_bonuses(quality);

        object newName = originalName;
        foreach (datum_fantasy_affix affix in Dm.each<datum_fantasy_affix>(affixes))
            newName = await affix.apply(this, newName);

        if (!Dm.eq(quality, 0))
            newName = Dm.text("[] [][]", newName, Dm.gt(quality, 0) ? "+" : "", quality);

        if (Dm.truthy(canFail) && prob(Dm.num(Dm.mul(Dm.sub(quality, 9), 10))))
        {
            turf place = get_turf(parent);
            place.visible_message(span_danger(I18n.T("[] [] for a while, then evaporates.", parent, span_blue(I18n.T("violently glows blue")))));
            await master.burn__proc();
            return;
        }

        master.name = Dm.text("[]", newName);
        if (Dm.truthy(announce))
            this.announce__proc();
    }

    // tg: code/datums/components/fantasy/_fantasy.dm:131
    public virtual async DmTask unmodify()
    {
        obj_item master = parent as obj_item;

        foreach (datum_fantasy_affix affix in Dm.each<datum_fantasy_affix>(affixes))
            await affix.remove(this);
        QDEL_LIST(appliedComponents);
        await master.remove_fantasy_bonuses(quality);

        master.name = Dm.text("[]", originalName);
    }

    // tg: code/datums/components/fantasy/_fantasy.dm:142
    public virtual void announce__proc()
    {
        turf location = get_turf(parent);
        string effect_description;
        bool good = Dm.ge(quality, 0);
        if (good)
            effect_description = "<span class='heavy_brass'>" + I18n.T("shimmering golden glow") + "</span>";
        else
            effect_description = span_bold(I18n.T("mottled black glow"));

        string text = I18n.T("The [] is covered by a [] and then transforms into []!", originalName, effect_description, parent);
        location.visible_message(good ? span_notice(text) : span_danger(text));
    }
}

public sealed partial class TgState
{
    // tg: code/datums/components/fantasy/_fantasy.dm:13  /datum/component/fantasy: var/static/list/affixListing
    internal DmList datum_component_fantasy__affixListing;
}
