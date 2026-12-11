// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/effects/posters/contraband.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the random contraband poster's Initialize, the pinup poster's pick (a loadout item) and the browse-more blurbs of the Blood
// Geometer, DONK CO., Mothic ration chart and Tea Over Tizira posters; the other contraband posters are data (their var blocks are
// generated).

// These icon_states may be overridden, but are for mapper's convinence
// tg: code/game/objects/effects/posters/contraband.dm:2
public partial class obj_item_poster_random_contraband : obj_item_poster
{
    // tg: code/game/objects/effects/posters/contraband.dm:7
    [DmParams("mapload", "new_poster_structure")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        ADD_TRAIT(this, TRAIT_CONTRABAND, INNATE_TRAIT);
        return dot;
    }
}

/// Creates a random poster designed for a certain audience
// tg: code/game/objects/effects/posters/contraband.dm:11
public partial class obj_item_poster_random_contraband_pinup : obj_item_poster_random_contraband
{
    /// List of posters which make you feel a certain type of way
    // tg: code/game/objects/effects/posters/contraband.dm:15 (static)
    internal static DmList pinup_posters => TgState.Current.obj_item_poster_random_contraband_pinup__pinup_posters ??= Dm.list(
        typeof(obj_structure_sign_poster_contraband_lizard),
        typeof(obj_structure_sign_poster_contraband_lusty_xenomorph),
        typeof(obj_structure_sign_poster_contraband_double_rainbow),
        typeof(obj_structure_sign_poster_contraband_double_gunshow),
        typeof(obj_structure_sign_poster_contraband_rabbit_hole),
        typeof(obj_structure_sign_poster_contraband_bridge_bunny),
        typeof(obj_structure_sign_poster_contraband_rabbit_swole));

    // tg: code/game/objects/effects/posters/contraband.dm:25
    [DmParams("mapload", "new_poster_structure")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        poster_type = pick(pinup_posters) as Type;
        return base.Initialize(mapload, __extra);
    }
}

public sealed partial class TgState
{
    // tg: code/game/objects/effects/posters/contraband.dm:15  the pinup poster's static pinup_posters
    internal DmList obj_item_poster_random_contraband_pinup__pinup_posters;
}

// tg: code/game/objects/effects/posters/contraband.dm:629 (Poster sprite art by MetalClone, original art by SpessMenArt.)
public partial class obj_structure_sign_poster_contraband_blood_geometer : obj_structure_sign_poster_contraband
{
    // tg: code/game/objects/effects/posters/contraband.dm:634
    public override async DmTask<object> examine_more(mob user = null)
    {
        DmList dot = await base.examine_more(user) as DmList ?? Dm.list();
        Dm.append(ref dot, span_notice(I18n.T("<i>You browse some of the poster's information...</i>")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("THE BLOOD GEOMETER. This name strikes fear into all who know the truth behind the blood-stained moniker of the blood goddess, her true name lost to time.")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("In this <i>purely fictional</i> film, follow Ace Ironlungs as he delves into his deadliest mystery yet, and watch him uncover the real culprits behind the bloody plot hatched to bring about a new age of chaos.")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Starring Mason Williams as Ace Ironlungs, Sandra Faust as Vera Killian, and Brody Hart as Cody Parker. A Darrel Hatchkinson film. Screenplay by Adam Allan, music by Joel Karlsbad, directed by Darrel Hatchkinson.")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Thrilling, scary and genuinely worrying. The Blood Geometer has shocked us to our very cores with such striking visuals and overwhelming gore. - New Canadanian Film Guild")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Rated M for mature. A Pangalactic Studios Picture.")));
        return dot;
    }
}

// tg: code/game/objects/effects/posters/contraband.dm:390
public partial class obj_structure_sign_poster_contraband_donk_co : obj_structure_sign_poster_contraband
{
    // tg: code/game/objects/effects/posters/contraband.dm:395
    public override async DmTask<object> examine_more(mob user = null)
    {
        DmList dot = await base.examine_more(user) as DmList ?? Dm.list();
        Dm.append(ref dot, span_notice(I18n.T("<i>You browse some of the poster's information...</i>")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("DONK CO. BRAND DONK POCKETS: IRRESISTABLY DONK!")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("AVAILABLE IN OVER 200 DONKTASTIC FLAVOURS: TRY CLASSIC MEAT, HOT AND SPICY, NEW YORK PEPPERONI PIZZA, BREAKFAST SAUSAGE AND EGG, PHILADELPHIA CHEESESTEAK, HAMBURGER DONK-A-RONI, CHEESE-O-RAMA, AND MANY MORE!")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("AVAILABLE FROM ALL GOOD RETAILERS, AND MANY BAD ONES TOO!")));
        return dot;
    }
}

// tg: code/game/objects/effects/posters/contraband.dm:527
public partial class obj_structure_sign_poster_contraband_mothic_rations : obj_structure_sign_poster_contraband
{
    // tg: code/game/objects/effects/posters/contraband.dm:532
    public override async DmTask<object> examine_more(mob user = null)
    {
        DmList dot = await base.examine_more(user) as DmList ?? Dm.list();
        Dm.append(ref dot, span_notice(I18n.T("<i>You browse some of the poster's information...</i>")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Va Lümla Commissary Menu (Spring 335)")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Sparkweed Cigarettes, Half-Pack (6): 1 Ticket")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Töchtaüse Schnapps, Bottle (4 Measures): 2 Tickets")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Activin Gum, Pack (4): 1 Ticket")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("A18 Sustenance Bar, Breakfast, Bar (4): 1 Ticket")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Pizza, Margherita, Standard Slice: 1 Ticket")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Keratin Wax, Medicated, Tin (20 Measures): 2 Tickets")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Setae Soap, Herb Scent, Bottle (20 Measures): 2 Tickets")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Additional Bedding, Floral Print, Sheet: 5 Tickets")));
        return dot;
    }
}

// tg: code/game/objects/effects/posters/contraband.dm:599
public partial class obj_structure_sign_poster_contraband_tea_over_tizira : obj_structure_sign_poster_contraband
{
    // tg: code/game/objects/effects/posters/contraband.dm:604
    public override async DmTask<object> examine_more(mob user = null)
    {
        DmList dot = await base.examine_more(user) as DmList ?? Dm.list();
        Dm.append(ref dot, span_notice(I18n.T("<i>You browse some of the poster's information...</i>")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("At the climax of the Human-Lizard war, the human crew of a bomber rescue two enemy soldiers from the vacuum of space. Seeing the souls behind the propaganda, they begin to question their orders, and imprisonment turns to hospitality.")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Is victory worth losing our humanity?")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Starring Dara Reilly, Anton DuBois, Jennifer Clarke, Raz-Parla and Seri-Lewa. An Adriaan van Jenever production. A Carlos de Vivar film. Screenplay by Robert Dane. Music by Joel Karlsbad. Produced by Adriaan van Jenever. Directed by Carlos de Vivar.")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Heartbreaking and thought-provoking- Tea Over Tizira asks questions that few have had the boldness to ask before: The London New Inquirer")));
        Dm.append(ref dot, "\t" + span_info(I18n.T("Rated PG13. A Pangalactic Studios Picture.")));
        return dot;
    }
}
