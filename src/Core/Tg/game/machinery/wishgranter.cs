// Translated from tgstation (snapshot 1d99bd7f): code/game/machinery/wishgranter.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The wish granter of the cube ruin: the first touch makes it stir, the second speaks the wish, and its one charge turns a
// crewman who is not yet an antagonist into its avatar.

// tg: code/game/machinery/wishgranter.dm:1
public partial class obj_machinery_wish_granter : obj_machinery
{
    // tg: code/game/machinery/wishgranter.dm:13
    public override async DmTask<object> attack_hand(mob user = null, DmList modifiers = null, params object[] __extra)
    {
        object dot = await base.attack_hand(user, modifiers, __extra);
        if (Dm.truthy(dot))
            return dot;
        if (charges <= 0)
        {
            to_chat(user, span_boldnotice(I18n.T("The Wish Granter lies silent.")));
            return dot;
        }

        else if (!ishuman(user))
        {
            to_chat(user, span_boldnotice(I18n.T("You feel a dark stirring inside of the Wish Granter, something you want nothing of. Your instincts are better than any man's.")));
            return dot;
        }

        else if (Dm.truthy(user.is_antag()))
        {
            to_chat(user, span_boldnotice(I18n.T("Even to a heart as dark as yours, you know nothing good will come of this. Something instinctual makes you pull away.")));
        }

        else if (!Dm.truthy(insisting))
        {
            to_chat(user, span_boldnotice(I18n.T("Your first touch makes the Wish Granter stir, listening to you. Are you really sure you want to do this?")));
            insisting++;
        }

        else
        {
            to_chat(user, span_boldnotice(I18n.T("You speak. []. The Wish Granter answers.", pick(
                I18n.T("I want the station to disappear"),
                I18n.T("Humanity is corrupt, mankind must be destroyed"),
                I18n.T("I want to be rich"),
                I18n.T("I want to rule the world"),
                I18n.T("I want immortality.")))));
            to_chat(user, span_boldnotice(I18n.T("Your head pounds for a moment, before your vision clears. You are the avatar of the Wish Granter, and your power is LIMITLESS! And it's all yours. You need to make sure no one can take it from you. No one can know, first.")));

            charges--;
            insisting = 0;

            await user.mind.add_antag_datum(typeof(datum_antagonist_wishgranter));

            to_chat(user, span_warning(I18n.T("You have a very bad feeling about this.")));
        }

        return dot;
    }
}
