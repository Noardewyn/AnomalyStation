// Translated from tgstation (snapshot 1d99bd7f): code/modules/awaymissions/mission_code/stationCollision.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the Station Collision mission's bible spawner, its mostly empty guns, the five digits of the captain's safe code
// rolled at round start, the papers that hint at them and the safe they open. The var blocks are generated.

//These vars hold the code itself, they'll be generated at round-start
public partial class datum_controller_global_vars : datum_controller
{
    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:77  GLOBAL_VAR_INIT(sc_safecode1, "[rand(0,9)]")
    public object sc_safecode1;

    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:77  (GLOBAL_MANAGED, __DEFINES/__globals.dm:5)
    public virtual void InitGlobalsc_safecode1()
    {
        sc_safecode1 = Dm.text("[]", rand(0, 9));
        Dm.append(ref gvars_datum_init_order, "sc_safecode1");
    }

    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:78  GLOBAL_VAR_INIT(sc_safecode2, "[rand(0,9)]")
    public object sc_safecode2;

    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:78  (GLOBAL_MANAGED, __DEFINES/__globals.dm:5)
    public virtual void InitGlobalsc_safecode2()
    {
        sc_safecode2 = Dm.text("[]", rand(0, 9));
        Dm.append(ref gvars_datum_init_order, "sc_safecode2");
    }

    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:79  GLOBAL_VAR_INIT(sc_safecode3, "[rand(0,9)]")
    public object sc_safecode3;

    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:79  (GLOBAL_MANAGED, __DEFINES/__globals.dm:5)
    public virtual void InitGlobalsc_safecode3()
    {
        sc_safecode3 = Dm.text("[]", rand(0, 9));
        Dm.append(ref gvars_datum_init_order, "sc_safecode3");
    }

    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:80  GLOBAL_VAR_INIT(sc_safecode4, "[rand(0,9)]")
    public object sc_safecode4;

    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:80  (GLOBAL_MANAGED, __DEFINES/__globals.dm:5)
    public virtual void InitGlobalsc_safecode4()
    {
        sc_safecode4 = Dm.text("[]", rand(0, 9));
        Dm.append(ref gvars_datum_init_order, "sc_safecode4");
    }

    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:81  GLOBAL_VAR_INIT(sc_safecode5, "[rand(0,9)]")
    public object sc_safecode5;

    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:81  (GLOBAL_MANAGED, __DEFINES/__globals.dm:5)
    public virtual void InitGlobalsc_safecode5()
    {
        sc_safecode5 = Dm.text("[]", rand(0, 9));
        Dm.append(ref gvars_datum_init_order, "sc_safecode5");
    }
}

/*
 * Landmarks - Instead of spawning a new object type, I'll spawn the bible using a landmark!
 */
// tg: code/modules/awaymissions/mission_code/stationCollision.dm:22
public partial class obj_effect_landmark_sc_bible_spawner : obj_effect_landmark
{
    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:25
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        base.Initialize(mapload, __extra);
        obj_item_book_bible holy_bible = Dm.@new<obj_item_book_bible_booze>(loc);
        holy_bible.name = "The Holy book of the Geometer";
        holy_bible.deity_name = "Narsie";
        holy_bible.icon_state = "melted";
        holy_bible.inhand_icon_state = "melted";
        holy_bible.lefthand_file = Dm.resource("icons/mob/inhands/items/books_lefthand.dmi");
        holy_bible.righthand_file = Dm.resource("icons/mob/inhands/items/books_righthand.dmi");
        Dm.@new<obj_item_paper_fluff_awaymissions_stationcollision_safehint_paper_bible>(holy_bible);
        Dm.@new<obj_item_pen>(holy_bible);
        return INITIALIZE_HINT_QDEL;
    }
}

/*
 * Guns - I'm making these specifically so that I dont spawn a pile of fully loaded weapons on the map.
 */
//Syndicate sub-machine guns.
// tg: code/modules/awaymissions/mission_code/stationCollision.dm:51
public partial class obj_item_gun_ballistic_automatic_c20r_sc_c20r : obj_item_gun_ballistic_automatic_c20r
{
    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:53
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        foreach (object ammo in Dm.each_cast<object>(magazine.stored_ammo))
        {
            if (prob(95)) //95% chance
                Dm.remove(ref magazine.stored_ammo, ammo);
        }
        return dot;
    }
}

//Barman's shotgun
// tg: code/modules/awaymissions/mission_code/stationCollision.dm:60
public partial class obj_item_gun_ballistic_shotgun_sc_pump : obj_item_gun_ballistic_shotgun
{
    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:62
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        foreach (object ammo in Dm.each_cast<object>(magazine.stored_ammo))
        {
            if (prob(95)) //95% chance
                Dm.remove(ref magazine.stored_ammo, ammo);
        }
        return dot;
    }
}

/*
 * Safe code hints
 */
//Pieces of paper actually containing the hints
// tg: code/modules/awaymissions/mission_code/stationCollision.dm:84
public partial class obj_item_paper_fluff_awaymissions_stationcollision_safehint_paper_prison : obj_item_paper_fluff_awaymissions_stationcollision
{
    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:87
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        default_raw_text = I18n.T("<i>The ink is smudged, you can only make out a couple numbers:</i> '[]**[]*'", GLOB.sc_safecode1, GLOB.sc_safecode4);
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/modules/awaymissions/mission_code/stationCollision.dm:91
public partial class obj_item_paper_fluff_awaymissions_stationcollision_safehint_paper_hydro : obj_item_paper_fluff_awaymissions_stationcollision
{
    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:94
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        default_raw_text = I18n.T("<i>Although the paper is shredded, you can clearly see the number:</i> '[]'", GLOB.sc_safecode2);
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/modules/awaymissions/mission_code/stationCollision.dm:103
public partial class obj_item_paper_fluff_awaymissions_stationcollision_safehint_paper_bible : obj_item_paper_fluff_awaymissions_stationcollision
{
    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:106
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        default_raw_text = I18n.T("<i>It would appear that the pen hidden with the paper had leaked ink over the paper.\n\t\t\tHowever you can make out the last three digits:</i>'[][][]'\n\t\t\t",
            GLOB.sc_safecode3, GLOB.sc_safecode4, GLOB.sc_safecode5);
        return base.Initialize(mapload, __extra);
    }
}

/*
 * Captain's safe
 */
// tg: code/modules/awaymissions/mission_code/stationCollision.dm:130
public partial class obj_structure_secure_safe_sc_ssafe : obj_structure_secure_safe
{
    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:133
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        string lock_code = Dm.text("[][][][][]", GLOB.sc_safecode1, GLOB.sc_safecode2, GLOB.sc_safecode3, GLOB.sc_safecode4, GLOB.sc_safecode5);
        Waiting.NoSleep(AddComponent(typeof(datum_component_lockable_storage),
            Dm.named("lock_code", lock_code),
            Dm.named("can_hack_open", FALSE)));
        return dot;
    }

    // tg: code/modules/awaymissions/mission_code/stationCollision.dm:141
    public override async DmTask PopulateContents()
    {
        await base.PopulateContents();
        Dm.@new<obj_item_gun_energy_mindflayer>(this);
        Dm.@new<obj_item_soulstone>(this);
        Dm.@new<obj_item_clothing_suit_hooded_cultrobes_hardened>(this);
        Dm.@new<obj_item_stack_ore_diamond>(this);
    }
}
