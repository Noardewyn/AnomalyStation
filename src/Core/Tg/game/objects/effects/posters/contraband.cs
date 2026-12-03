// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/effects/posters/contraband.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: only the random contraband poster's Initialize and the Blood Geometer's blurb (a virtual domain's); the contraband posters
// are data (their var blocks are generated), and the pinup poster's pick is not on MetaStation.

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
