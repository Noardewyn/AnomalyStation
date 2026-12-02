// Translated from tgstation (snapshot 1d99bd7f): code/__DEFINES/vv.dm (the function-like defines) and code/__DEFINES/typeids.dm:8
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The function-like defines VV reads; the constants are generated. The href builders (VV_HREF_TARGET*, VV_TOPIC_LINK) are not
// translated: the client's View Variables window sends typed actions that the server turns into the same href_list (DV799).

public static partial class GlobalProcs
{
    // tg: code/__DEFINES/typeids.dm:8  #define IS_NORMAL_LIST(L) (GET_TYPEID("\ref[L]") == TYPEID_NORMAL_LIST): every list of the port
    // but an alist is a normal list (BYOND's special lists, contents and overlays, are DmLists the port locates like any other)
    public static bool IS_NORMAL_LIST(object L) => L is DmList list && !list.IsAlist;

    // tg: code/__DEFINES/vv.dm:39  #define IS_VALID_ASSOC_KEY(V) (!isnum(V))
    public static bool IS_VALID_ASSOC_KEY(object V) => !Dm.isnum(V);

    // tg: code/__DEFINES/vv.dm:31  #define VV_MSG_TAGGED(num) "<br><font size='1' color='red'><b>Tagged Datum #[num]</b></font>"
    public static string VV_MSG_TAGGED(object num) => Dm.text("<br><font size='1' color='red'><b>Tagged Datum #[]</b></font>", num);

    // tg: code/__DEFINES/vv.dm:56  #define VV_DROPDOWN_OPTION(href_key, name) . += "<a href='...[href_key]=TRUE;target=[REF(src)]'>[name]</a>"
    // An option is the pair list(href_key, name) the window draws and sends back; `.` is the proc's list.
    public static void VV_DROPDOWN_OPTION(DmList dot, object href_key, object name) => dot.Add(Dm.list(Dm.list(href_key, name)));

    // tg: code/__DEFINES/is_helpers.dm:25  #define isalist(A) (istype(A, /alist))
    public static bool isalist(object A) => A is DmList { IsAlist: true };
}
