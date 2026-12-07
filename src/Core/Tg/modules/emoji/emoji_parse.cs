// Translated from tgstation (snapshot 1d99bd7f): code/modules/emoji/emoji_parse.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. An emoji is a picture of tg's emoji set in the line (icon2html of EMOJI_SET's state, DV937) in place of tg's tag of
// the chat sprite sheet (the sheet's class of "emoji-<name>"), whose states are the set's.

public static partial class GlobalProcs
{
    // tg: code/__DEFINES/fonts.dm:16  #define EMOJI_SET 'icons/ui/chat/emoji.dmi'
    internal const string EMOJI_SET = "icons/ui/chat/emoji.dmi";

    // tg: code/modules/emoji/emoji_parse.dm:1
    public static object emoji_parse(object text = null) //turns :ai: into an emoji in text.
    {
        if (!Dm.truthy(text))
            return text;
        object dot = text;
        if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_emojis))))
            return dot;
        DmList emojis = emoji_parse__emojis ??= icon_states_fast(EMOJI_SET);
        string message = Dm.str(text);
        string parsed = "";
        int pos = 1;
        int search = 0;
        string emoji = "";
        while (true)
        {
            search = (int)Dm.num(findtext(message, ":", pos));
            parsed += copytext(message, pos, search);
            if (search != 0)
            {
                pos = search;
                search = (int)Dm.num(findtext(message, ":", pos + 1));
                if (search != 0)
                {
                    emoji = LOWER_TEXT(copytext(message, pos + 1, search));
                    // sheet.icon_tag("emoji-[emoji]"): the set's picture of that state, none for a word that is no emoji
                    string tag = Dm.@in(emoji, emojis) ? icon2html(EMOJI_SET, world, emoji, extra_classes: "emoji") : null;
                    if (tag != null)
                    {
                        parsed += tag;
                        pos = search + 1;
                    }
                    else
                    {
                        parsed += copytext(message, pos, search);
                        pos = search;
                    }
                    emoji = "";
                    continue;
                }
                else
                    parsed += copytext(message, pos, search);
            }
            break;
        }
        return parsed;
    }

    // tg: code/modules/emoji/emoji_parse.dm:6  var/static/list/emojis = icon_states(icon(EMOJI_SET)) (both procs' static, one list)
    private static ref DmList emoji_parse__emojis => ref TgState.Current.GlobalProcs__emoji_parse__emojis;

    // tg: code/modules/emoji/emoji_parse.dm:35
    public static object emoji_sanitize(object text = null) //cuts any text that would not be parsed as an emoji
    {
        object dot = text;
        if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_emojis))))
            return dot;
        DmList emojis = emoji_parse__emojis ??= icon_states_fast(EMOJI_SET);
        string message = Dm.str(text);
        string final = ""; //only tags are added to this
        int pos = 1;
        int search = 0;
        while (true)
        {
            search = (int)Dm.num(findtext(message, ":", pos));
            if (search != 0)
            {
                pos = search;
                search = (int)Dm.num(findtext(message, ":", pos + 1));
                if (search != 0)
                {
                    string word = LOWER_TEXT(copytext(message, pos + 1, search));
                    if (Dm.@in(word, emojis))
                        final += LOWER_TEXT(copytext(message, pos, search + 1));
                    pos = search + 1;
                    continue;
                }
            }
            break;
        }
        return final;
    }
}

public sealed partial class TgState
{
    // tg: code/modules/emoji/emoji_parse.dm:6  emoji_parse's and emoji_sanitize's var/static/list/emojis
    internal DmList GlobalProcs__emoji_parse__emojis;
}
