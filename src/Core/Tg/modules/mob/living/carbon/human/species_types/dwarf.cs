// The port's own code (DV931; docs/ai/specs/dwarf.md): the dwarf, a playable species that tg does not have (GitHub issue #25). Not a
// translation; it stands on tg's species (code/modules/mob/living/carbon/human/_species.dm), tg's dwarf traits (TRAIT_DWARF's height
// and passtable, TRAIT_STUBBY_BODY's slow climbing, TRAIT_STRONG_STOMACH), tg's physiology keys and tg's movespeed modifiers.
using System.Collections.Immutable;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.DwarfDefines;
using static Anomaly.Core.Tg.GlobalProcs;

[assembly: DmPortType(typeof(Anomaly.Core.Tg.datum_species_dwarf))]
[assembly: DmPortType(typeof(Anomaly.Core.Tg.obj_item_organ_tongue_dwarf))]
[assembly: DmPortType(typeof(Anomaly.Core.Tg.datum_movespeed_modifier_dwarf))]
[assembly: DmPortType(typeof(Anomaly.Core.Tg.datum_movespeed_modifier_dwarf_floating))]
[assembly: DmPortType(typeof(Anomaly.Core.Tg.mob_living_carbon_human_species_dwarf))]

namespace Anomaly.Core.Tg;

/// <summary>
/// DEVIATION(DV931): the dwarf. The human's body, limbs, hair, skin tones, language and blood, drawn at tg's dwarf height (TRAIT_DWARF:
/// the "Gnome" displacement filters, 0.83 of the human picture) and 1.08 wide (an appearance <c>transform</c>), with the stat block of
/// <see cref="Physiology"/>, a walk of 0.90x (0.6x when pushing off in zero gravity), a 1.38 shock coefficient (a net 1.35x), a heat limit of 373.15 K,
/// tg's strong stomach, a tongue that does not mind raw or gross food, and the dwarven liver.
/// </summary>
[DmPath("/datum/species/dwarf")]
public partial class datum_species_dwarf : datum_species
{
    /// <summary>The species' width: the human picture is drawn this many times as wide.</summary>
    public const float Width = 1.08f;

    /// <summary>The beard every dwarf starts with and the preview wears: tg's "Beard (Dwarf)" (<c>sprite_accessories/facial_hair.dm:21</c>).</summary>
    public const string Beard = "Beard (Dwarf)";

    /// <summary>
    /// The physiology multipliers the species gives at gain and takes back (the inverse) at loss. Physiology applies after armour
    /// (<c>_bodyparts.dm:720-746</c>), so a dwarf's brute is cut after his armour; tg's species <c>damage_modifier</c> is not used, as it
    /// adds to armour. The stamina multiplier is the sober one. The tool speed is the port's own key, read by <c>use_tool</c>.
    /// </summary>
    public static readonly ImmutableArray<(string Key, float Multiplier)> Physiology =
    [
        (BRUTE, 0.9f),
        (BURN, 0.9f),
        (TOX, 0.5f),
        (OXY, 1.35f),
        (STAMINA, 1.12f),
        (PHYS_COEFF_KNOCKDOWN, 0.75f),
        (PHYS_COEFF_HUNGER_MOD, 1.2f),
        (PHYS_COEFF_TOOL_SPEED, 1 / 1.15f),
    ];

    public datum_species_dwarf()
    {
        name = "Dwarf";
        plural_form = "Dwarves";
        id = SPECIES_DWARF;
        examine_limb_id = SPECIES_HUMAN; // the human's limbs
        skinned_type = typeof(obj_item_stack_sheet_animalhide_carbon_human);
        changesource_flags = Dm.bitor(Dm.bitor(Dm.bitor(Dm.bitor(Dm.bitor(Dm.bitor(MIRROR_BADMIN, WABBAJACK), MIRROR_MAGIC), MIRROR_PRIDE), ERT_SPAWN), RACE_SWAP), SLIME_EXTRACT); // the human's
        // A shock nets 1.35x a human's through the real path: tg's take_overall_damage hands each limb's 0.9 burn cut on to the next limb, so
        // spread burn lands at about 0.979 of its amount, and 1.38 x 0.979 is 1.35 (tuned against that loop, not 1.35 / 0.9).
        siemens_coeff = 1.38f;
        bodytemp_heat_damage_limit = 373.15f; // the human's is 340.15 K
        mutanttongue = typeof(obj_item_organ_tongue_dwarf);
        mutantliver = typeof(obj_item_organ_liver_dwarf);
    }

    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        inherent_traits = Dm.list(
            TRAIT_USES_SKINTONES, // the human's
            TRAIT_DWARF, // tg's dwarf height filters and passtable
            TRAIT_STUBBY_BODY, // climbing takes 1.5x
            TRAIT_STRONG_STOMACH); // dirty food, vomit and gross food do not bother him
    }

    public override async DmTask on_species_gain(mob_living_carbon_human human_who_gained_species = null, datum_species old_species = null, object pref_load = null, float? regenerate_icons = null, float? replace_missing = null)
    {
        await base.on_species_gain(human_who_gained_species, old_species, pref_load, regenerate_icons, replace_missing);
        foreach ((string key, float multiplier) in Physiology)
            MODIFY_PHYSIOLOGY(human_who_gained_species, key, multiplier);
        scale_width(human_who_gained_species, Width);
        // TRAIT_DWARF's effects (the height and passtable) come from on_dwarf_trait (init_signals.dm:20), which a human made as a dwarf (the
        // species subtype, a spawn) gains its species before registering (human/Initialize sets the species before living/Initialize
        // registers the signals): the handler runs here too, so that body is short and walks under tables as well (both are idempotent).
        human_who_gained_species.on_dwarf_trait(human_who_gained_species);
        await human_who_gained_species.add_movespeed_modifier(typeof(datum_movespeed_modifier_dwarf), update: FALSE);
        await human_who_gained_species.add_movespeed_modifier(typeof(datum_movespeed_modifier_dwarf_floating));
    }

    public override async DmTask on_species_loss(mob_living_carbon_human human = null, datum_species new_species = null, object pref_load = null, params object[] __extra)
    {
        await base.on_species_loss(human, new_species, pref_load, __extra);
        // a dwarf who keeps tg's dwarfism keeps TRAIT_DWARF from the mutation, so no trait signal tells on_dwarf_trait: back to dwarfism's height
        await human.update_mob_height();
        foreach ((string key, float multiplier) in Physiology)
            MODIFY_PHYSIOLOGY(human, key, 1 / multiplier);
        if (is_widened(human)) // a transform reset since (the polymorph belt's matrix(), an admin's) already dropped the 1.08
            scale_width(human, 1 / Width);
        human.remove_movespeed_modifier(typeof(datum_movespeed_modifier_dwarf), update: FALSE);
        human.remove_movespeed_modifier(typeof(datum_movespeed_modifier_dwarf_floating));
    }

    /// <summary>
    /// Scales the mob's width under its current transform (applied first, in the body's own frame): lying down and standing up turn the
    /// transform (<c>update_transform</c>), and the width turns with the body, so a dwarf who lies down and stands up is still 1.08 wide.
    /// </summary>
    private static void scale_width(mob_living_carbon_human who, float x)
        => who.transform = Dm.matrix().Scale(x, 1).Multiply(who.transform);

    /// <summary>
    /// Whether the mob's transform carries the species' width: its body x axis is 1.08 as long as its y axis, whatever turn (lying) or
    /// uniform scale (gigantism) is on top of it. False once something set the transform back to <c>matrix()</c>.
    /// </summary>
    private static bool is_widened(mob_living_carbon_human who)
    {
        var m = (matrix)who.transform;
        float x = MathF.Sqrt(m.a * m.a + m.d * m.d), y = MathF.Sqrt(m.b * m.b + m.e * m.e);
        return y > 0 && MathF.Abs(x / y - Width) < 0.01f;
    }

    public override async DmTask prepare_human_for_preview(mob_living_carbon_human human = null)
    {
        human.set_haircolor("#b55239", update: FALSE); // ginger
        human.set_facial_haircolor("#b55239", update: FALSE);
        human.set_facial_hairstyle(Beard, update: FALSE);
        human.set_hairstyle("Bedhead", update: TRUE);
    }

    public override object get_physical_attributes()
    {
        return I18n.T("Dwarves are short, broad humans: a head shorter and a little wider than most, with heavy bones, thick skin and a stomach that takes anything. They walk slower, climb slower and tire faster, but they shrug off blows, poisons and hard work.");
    }

    public override object get_species_description()
    {
        return I18n.T("Dwarves are a stout offshoot of humanity, bred short and broad by generations of deep mining. Tough, hardy and good with their hands, they are short of breath and short of leg.");
    }

    public override object get_species_lore()
    {
        return Dm.list(
            I18n.T("The dwarves trace their line to the first delvers of the Ferric Belt, a ring of iron-rich asteroids worked by hand long before the corporations brought drills. Generations in low tunnels and thin air made the delvers short, broad and stubborn, and the gene-clinics of the mining colonies made sure their children stayed that way."),

            I18n.T("A delver colony lives by its seams. Its families keep long records of every vein they opened and every debt they are owed, and a delver who forgets a grudge is thought to have forgotten his family. Beards are worn by all, and kept long; losing one is a disgrace."),

            I18n.T("Nanotrasen hires dwarves gladly: they dig faster, eat what they are given and complain only to each other. Station crews learn quickly that a dwarf works best with a mug of ale in reach, and worst when sober."));
    }

    public override object create_pref_unique_perks()
    {
        return Dm.list(
            Dm.list(
                Dm.kv(SPECIES_PERK_TYPE, SPECIES_POSITIVE_PERK),
                Dm.kv(SPECIES_PERK_ICON, FA_ICON_SHIELD_HALVED),
                Dm.kv(SPECIES_PERK_NAME, I18n.T("Stout Frame")),
                Dm.kv(SPECIES_PERK_DESC, I18n.T("Dwarves take 10% less brute and burn damage after armour, half as much toxin damage, and stay knocked down a quarter less."))),
            Dm.list(
                Dm.kv(SPECIES_PERK_TYPE, SPECIES_POSITIVE_PERK),
                Dm.kv(SPECIES_PERK_ICON, FA_ICON_HAMMER),
                Dm.kv(SPECIES_PERK_NAME, I18n.T("Delver's Hands")),
                Dm.kv(SPECIES_PERK_DESC, I18n.T("Dwarves work 15% faster with tools: welders, wrenches, crowbars, pickaxes and drills."))),
            Dm.list(
                Dm.kv(SPECIES_PERK_TYPE, SPECIES_POSITIVE_PERK),
                Dm.kv(SPECIES_PERK_ICON, FA_ICON_DRUMSTICK_BITE),
                Dm.kv(SPECIES_PERK_NAME, I18n.T("Subterranean Diet")),
                Dm.kv(SPECIES_PERK_DESC, I18n.T("Dwarves have strong stomachs: food off the floor makes them neither sick nor disgusted, and raw or gross food tastes fine."))),
            Dm.list(
                Dm.kv(SPECIES_PERK_TYPE, SPECIES_NEUTRAL_PERK),
                Dm.kv(SPECIES_PERK_ICON, FA_ICON_TABLE),
                Dm.kv(SPECIES_PERK_NAME, I18n.T("Short")),
                Dm.kv(SPECIES_PERK_DESC, I18n.T("Dwarves are short enough to walk under tables, but take half as long again to climb onto anything else."))),
            Dm.list(
                Dm.kv(SPECIES_PERK_TYPE, SPECIES_NEGATIVE_PERK),
                Dm.kv(SPECIES_PERK_ICON, FA_ICON_PERSON_WALKING),
                Dm.kv(SPECIES_PERK_NAME, I18n.T("Short Legs")),
                Dm.kv(SPECIES_PERK_DESC, I18n.T("Dwarves move 10% slower, and push off 40% slower when floating in zero gravity."))),
            Dm.list(
                Dm.kv(SPECIES_PERK_TYPE, SPECIES_NEGATIVE_PERK),
                Dm.kv(SPECIES_PERK_ICON, FA_ICON_LUNGS),
                Dm.kv(SPECIES_PERK_NAME, I18n.T("Short of Breath")),
                Dm.kv(SPECIES_PERK_DESC, I18n.T("Dwarves take 35% more suffocation damage, 12% more stamina damage while sober, and get hungry 20% faster."))));
    }
}

/// <summary>DEVIATION(DV931): the dwarf's tongue, the human's without its dislike of raw and gross food (the Subterranean Diet).</summary>
[DmPath("/obj/item/organ/tongue/dwarf")]
public partial class obj_item_organ_tongue_dwarf : obj_item_organ_tongue
{
    public obj_item_organ_tongue_dwarf()
    {
        name = "dwarven tongue";
        disliked_foodtypes = Dm.bitor(Dm.bitor(CLOTH, BUGS), GORE); // the human's (GROSS | RAW | CLOTH | BUGS | GORE) but raw and gross
    }
}

/// <summary>
/// DEVIATION(DV931): the dwarf's walk, 0.90x of the human's: 0.17 on top of tg's run delay (1.5, the config's RUN_DELAY) is 1.5 / 1.67.
/// Not while floating or flying, as tg's settler modifier (<c>movespeed/modifiers/mobs.dm:165</c>); <see cref="datum_movespeed_modifier_dwarf_floating"/> is.
/// </summary>
[DmPath("/datum/movespeed_modifier/dwarf")]
public partial class datum_movespeed_modifier_dwarf : datum_movespeed_modifier
{
    public datum_movespeed_modifier_dwarf()
    {
        multiplicative_slowdown = 0.17f;
        blacklisted_movetypes = Dm.bitor(FLOATING, FLYING);
    }
}

/// <summary>
/// DEVIATION(DV931): the dwarf pushing off in zero gravity, 0.6x of the human's: 1.0 on top of tg's run delay (1.5) is 1.5 / 2.5. Only while
/// floating (<c>movetypes</c>); tg's drift is not touched.
/// </summary>
[DmPath("/datum/movespeed_modifier/dwarf_floating")]
public partial class datum_movespeed_modifier_dwarf_floating : datum_movespeed_modifier
{
    public datum_movespeed_modifier_dwarf_floating()
    {
        multiplicative_slowdown = 1f;
        movetypes = FLOATING;
    }
}

/// <summary>DEVIATION(DV931): a dwarf to spawn, as tg has a human subtype of each species (<c>human.dm:1029</c>, the spawn panel).</summary>
[DmPath("/mob/living/carbon/human/species/dwarf")]
public partial class mob_living_carbon_human_species_dwarf : mob_living_carbon_human_species
{
    public mob_living_carbon_human_species_dwarf()
    {
        race = typeof(datum_species_dwarf);
    }
}

/// <summary>
/// The dwarf's constants (DV931): the port's own, so not in tg's generated <see cref="Defines"/> (its manifest lists tg's defines only).
/// </summary>
public static class DwarfDefines
{
    /// <summary>DEVIATION(DV931): the dwarf's species id (tg has no dwarf species; its dwarfism is a mutation).</summary>
    public const string SPECIES_DWARF = "dwarf";

    /// <summary>DEVIATION(DV931): the port's own physiology key, a multiplier of a tool's delay in <c>use_tool</c> (the dwarf's 1/1.15).</summary>
    public const string PHYS_COEFF_TOOL_SPEED = "tool_speed";

    /// <summary>
    /// DEVIATION(DV931): the height of a dwarf who also has tg's dwarfism (TRAIT_DWARF from his species and from the mutation): the dwarf's
    /// Gnome cut once more, 10 of the human's 29 rows (tg has no stacking). Between tg's monkey heights (4) and the dwarf's (6), a value
    /// none of tg's height switches uses for anything else.
    /// </summary>
    public const int HUMAN_HEIGHT_DWARF_DWARFISM = 5;
}
