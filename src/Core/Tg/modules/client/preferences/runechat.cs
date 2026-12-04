// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/runechat.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/client/preferences/runechat.dm:1
[DmPath("/datum/preference/toggle/enable_runechat")]
public partial class datum_preference_toggle_enable_runechat : datum_preference_toggle
{
}

// tg: code/modules/client/preferences/runechat.dm:6
[DmPath("/datum/preference/toggle/enable_runechat_non_mobs")]
public partial class datum_preference_toggle_enable_runechat_non_mobs : datum_preference_toggle
{
}

// tg: code/modules/client/preferences/runechat.dm:11
[DmPath("/datum/preference/toggle/enable_runechat_ghosts")]
public partial class datum_preference_toggle_enable_runechat_ghosts : datum_preference_toggle
{
}

// tg: code/modules/client/preferences/runechat.dm:16
[DmPath("/datum/preference/toggle/see_rc_emotes")]
public partial class datum_preference_toggle_see_rc_emotes : datum_preference_toggle
{
}

// tg: code/modules/client/preferences/runechat.dm:21
[DmPath("/datum/preference/numeric/max_chat_length")]
public partial class datum_preference_numeric_max_chat_length : datum_preference_numeric
{
    // tg: code/modules/client/preferences/runechat.dm:29
    public override object create_default_value()
    {
        return CHAT_MESSAGE_MAX_LENGTH;
    }
}
