// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/fantasy/prefixes.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the fantasy prefixes. The var blocks are generated. The words an affix puts into an item's name are part of
// the name, like the item names themselves, so they are not run through I18n.

// tg: code/datums/components/fantasy/prefixes.dm:1
public partial class datum_fantasy_affix_cosmetic_prefixes : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/prefixes.dm:9
    public override async DmTask New(params object[] __extra)
    {
        goodPrefixes = Dm.list(
            "greater",
            "major",
            "blessed",
            "superior",
            "empowered",
            "honed",
            "true",
            "glorious",
            "robust");
        badPrefixes = Dm.list(
            "lesser",
            "minor",
            "blighted",
            "inferior",
            "enfeebled",
            "rusted",
            "unsteady",
            "tragic",
            "gimped",
            "cursed");

        weight = (Dm.length(goodPrefixes) + Dm.length(badPrefixes)) * 10;
    }

    // tg: code/datums/components/fantasy/prefixes.dm:36
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        if (Dm.gt(comp.quality, 0) || (Dm.eq(comp.quality, 0) && prob(50)))
            return Dm.text("[] []", pick(goodPrefixes), newName);
        else
            return Dm.text("[] []", pick(badPrefixes), newName);
    }
}

// tg: code/datums/components/fantasy/prefixes.dm:42
public partial class datum_fantasy_affix_tactical : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/prefixes.dm:48
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        obj_item master = comp.parent as obj_item;
        comp.appliedComponents.Add(await master.AddComponent(typeof(datum_component_tactical)));
        return Dm.text("tactical []", newName);
    }
}

// tg: code/datums/components/fantasy/prefixes.dm:53
public partial class datum_fantasy_affix_pyromantic : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/prefixes.dm:58
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        obj_item master = comp.parent as obj_item;
        comp.appliedComponents.Add(await master.AddComponent(typeof(datum_component_igniter), Dm.clamp(comp.quality, 1, 10)));
        return Dm.text("pyromantic []", newName);
    }
}

// tg: code/datums/components/fantasy/prefixes.dm:63
public partial class datum_fantasy_affix_vampiric : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/prefixes.dm:69
    public override object validate(obj_item attached = null)
    {
        return attached.force; //don't apply to things that just bap people
    }

    // tg: code/datums/components/fantasy/prefixes.dm:72
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        obj_item master = comp.parent as obj_item;
        await master.AddElement(typeof(datum_element_lifesteal), comp.quality);
        return Dm.text("vampiric []", newName);
    }

    // tg: code/datums/components/fantasy/prefixes.dm:77
    public override async DmTask remove(datum_component_fantasy comp = null)
    {
        obj_item master = comp.parent as obj_item;
        master.RemoveElement(typeof(datum_element_lifesteal), comp.quality);
    }
}

// tg: code/datums/components/fantasy/prefixes.dm:81
public partial class datum_fantasy_affix_beautiful : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/prefixes.dm:86
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        obj_item master = comp.parent as obj_item;
        await master.AddElement(typeof(datum_element_beauty), Dm.max(Dm.num(comp.quality), 1) * 250);
        return Dm.text("[] []", pick("aesthetic", "beautiful", "gorgeous", "pretty"), newName);
    }

    // tg: code/datums/components/fantasy/prefixes.dm:91
    public override async DmTask remove(datum_component_fantasy comp = null)
    {
        obj_item master = comp.parent as obj_item;
        master.RemoveElement(typeof(datum_element_beauty), Dm.max(Dm.num(comp.quality), 1) * 250);
    }
}

// tg: code/datums/components/fantasy/prefixes.dm:95
public partial class datum_fantasy_affix_ugly : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/prefixes.dm:100
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        obj_item master = comp.parent as obj_item;
        await master.AddElement(typeof(datum_element_beauty), Dm.min(Dm.num(comp.quality), -1) * 250);
        return Dm.text("[] []", pick("fugly", "ugly", "grotesque", "hideous"), newName);
    }

    // tg: code/datums/components/fantasy/prefixes.dm:105
    public override async DmTask remove(datum_component_fantasy comp = null)
    {
        obj_item master = comp.parent as obj_item;
        master.RemoveElement(typeof(datum_element_beauty), Dm.min(Dm.num(comp.quality), -1) * 250);
    }
}

// tg: code/datums/components/fantasy/prefixes.dm:109
public partial class datum_fantasy_affix_venomous : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/prefixes.dm:114
    public override object validate(obj_item attached = null)
    {
        return attached.force; //don't apply to things that just bap people
    }

    // tg: code/datums/components/fantasy/prefixes.dm:117
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        obj_item master = comp.parent as obj_item;
        Type picked_poison = (Type)pick(Dm.list(
            typeof(datum_reagent_toxin_plantbgone),
            typeof(datum_reagent_toxin_mutetoxin),
            typeof(datum_reagent_toxin_amanitin),
            typeof(datum_reagent_toxin_lipolicide),
            typeof(datum_reagent_toxin_spewium),
            typeof(datum_reagent_toxin_heparin),
            typeof(datum_reagent_toxin_rotatium),
            typeof(datum_reagent_toxin_histamine)));
        DmList names = Dm.list();
        names[typeof(datum_reagent_toxin_plantbgone)] = "plantbane";
        names[typeof(datum_reagent_toxin_mutetoxin)] = "mimemind";
        names[typeof(datum_reagent_toxin_amanitin)] = "dormant death";
        names[typeof(datum_reagent_toxin_lipolicide)] = "famineblood";
        names[typeof(datum_reagent_toxin_spewium)] = "gulchergut";
        names[typeof(datum_reagent_toxin_heparin)] = "jabberwound";
        names[typeof(datum_reagent_toxin_rotatium)] = "spindown";
        names[typeof(datum_reagent_toxin_histamine)] = "creeping malaise";
        object poisonname = names[picked_poison];
        await master.AddElement(typeof(datum_element_venomous), picked_poison, Dm.add(comp.quality, 1));
        //seriously don't @ me about the correct use of venom vs poison. shut up.
        return Dm.text("[]-[] []", poisonname, pick("poisoned", "envenomed", "laced"), newName);
    }

    // tg's remove names the element without its arguments, so it finds no bespoke element to detach and the venom stays on
    // the item (prefixes.dm:146); kept as tg has it.
    // tg: code/datums/components/fantasy/prefixes.dm:144
    public override async DmTask remove(datum_component_fantasy comp = null)
    {
        obj_item master = comp.parent as obj_item;
        master.RemoveElement(typeof(datum_element_venomous));
    }
}

// tg: code/datums/components/fantasy/prefixes.dm:148
public partial class datum_fantasy_affix_soul_stealer : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/prefixes.dm:153
    public override object validate(obj_item attached = null)
    {
        if (Dm.truthy(attached.force))
            return FALSE;
        if (Dm.truthy(attached.atom_storage))
            return FALSE;
        return TRUE;
    }

    // tg: code/datums/components/fantasy/prefixes.dm:160
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        obj_item master = comp.parent as obj_item;
        comp.appliedComponents.Add(await master.AddComponent(typeof(datum_component_soul_stealer)));
        return Dm.text("soul-[] []", pick("stealing", "hungering", "devouring"), newName);
    }
}

/// On hitting a mob chain lightning will jump to another mob within 2 tiles of the original target
// tg: code/datums/components/fantasy/prefixes.dm:166
public partial class datum_fantasy_affix_thunderfury : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/prefixes.dm:172
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        await comp.parent.AddElement(typeof(datum_element_chain_lightning_attack), get_damage(comp), get_range(comp), get_limit(comp));
        return Dm.text("Thunderfury, Blessed []", newName);
    }

    // tg: code/datums/components/fantasy/prefixes.dm:176
    public override async DmTask remove(datum_component_fantasy comp = null)
    {
        comp.parent.RemoveElement(typeof(datum_element_chain_lightning_attack), get_damage(comp), get_range(comp), get_limit(comp));
    }

    // tg: code/datums/components/fantasy/prefixes.dm:179
    public virtual float get_damage(datum_component_fantasy comp = null)
    {
        return Dm.min(Dm.round(Dm.num(comp.quality), 2), 20);
    }

    // tg: code/datums/components/fantasy/prefixes.dm:182
    public virtual float get_range(datum_component_fantasy comp = null)
    {
        return Dm.min(Dm.round(Dm.sqrt(Dm.num(comp.quality)), 1), 3);
    }

    // tg: code/datums/components/fantasy/prefixes.dm:185
    public virtual float get_limit(datum_component_fantasy comp = null)
    {
        return Dm.min(Dm.round(Dm.sqrt(Dm.num(comp.quality)), 1), 3);
    }
}
