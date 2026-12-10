// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/conjure/cheese.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/conjure/cheese.dm:1
public partial class datum_action_cooldown_spell_conjure_cheese : datum_action_cooldown_spell_conjure
{
    // Half the time the invocation spells out the cheese wheel's type ref, its digits swapped for letters.
    // tg: code/modules/spells/spell_types/conjure/cheese.dm:19
    [DmParams("Target", "original")]
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        if (prob(50))
            return;
        string cheese_hex_path = uppertext(copytext(REF(typeof(obj_item_food_cheese_wheel)), 4, -1));
        DmList replacements = Dm.list(
            Dm.kv("0", "O"),
            Dm.kv("1", "L"),
            Dm.kv("2", "Z"),
            Dm.kv("3", "'E"),
            Dm.kv("4", "'A"),
            Dm.kv("5", "S"),
            Dm.kv("6", "'B"),
            Dm.kv("7", "T"),
            Dm.kv("8", "-B"),
            Dm.kv("9", "G"));
        foreach (string digit in Dm.each<string>(replacements))
            cheese_hex_path = replacetext(cheese_hex_path, digit, replacements[digit]);
        invocation = Dm.text("PL'YR DOT PL'CTM' [] G!", cheese_hex_path);
    }
}
