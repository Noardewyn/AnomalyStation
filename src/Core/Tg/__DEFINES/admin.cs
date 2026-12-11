// Translated from tgstation (snapshot 1d99bd7f): code/__DEFINES/admin.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL (M6 slice 1: a misplaced blood trail's mapping log names its place): the readable coordinates of an atom
// (COORD, AREACOORD, Admin_Coordinates_Readable, Safe_COORD_Location); the admin links ADMIN_QUE, ADMIN_FLW, ADMIN_LOOKUP,
// ADMIN_LOOKUPFLW, ADMIN_JMP, ADMIN_COORDJMP and ADMIN_VERBOSEJMP (D326: the law rack's admin messages); the links of
// the player-name macro ADMIN_FULLMONTY. The other admin defines are numbers and links of the admin panel, generated or not yet used.

public static partial class GlobalProcs
{
    // tg: code/__DEFINES/admin.dm:66  #define COORD(src) "[src ? src.Admin_Coordinates_Readable() : "nonexistent location"]"
    public static string COORD(atom src) => Dm.text("[]", src != null ? src.Admin_Coordinates_Readable() : "nonexistent location");

    // tg: code/__DEFINES/admin.dm:67  #define AREACOORD(src) "[src ? src.Admin_Coordinates_Readable(TRUE) : "nonexistent location"]"
    public static string AREACOORD(atom src) => Dm.text("[]", src != null ? src.Admin_Coordinates_Readable(TRUE) : "nonexistent location");

    // tg: code/__DEFINES/admin.dm:48
    public static string ADMIN_QUE(object user) => Dm.text("(<a href='byond://?_src_=holder;[];adminmoreinfo=[]'>?</a>)", HrefToken(forceGlobal: TRUE), AdminLinkRef(user));

    // BYOND gives text a reference too, and tg passes a key (a mob's fingerprintslast) to the admin link macros; the port's REF knows
    // no text, so a key's link carries the key itself (the admins' panels read no such link yet, D275)
    private static object AdminLinkRef(object user) => user is string key ? key : REF(user);

    // tg: code/__DEFINES/admin.dm:81
    public static string ADMIN_SEE_ZLEVEL_LAYOUT() => Dm.text("(<A href='byond://?_src_=holder;[];debug_z_levels=1'>SEE Z-LEVEL LAYOUT</a>)", HrefToken(forceGlobal: TRUE));

    // tg: code/__DEFINES/admin.dm:49
    public static string ADMIN_FLW(object user) => Dm.text("(<a href='byond://?_src_=holder;[];adminplayerobservefollow=[]'>FLW</a>)", HrefToken(forceGlobal: TRUE), AdminLinkRef(user));

    // tg: code/__DEFINES/admin.dm:57  (gaps A1)
    public static string ADMIN_SYNDICATE_REPLY(object user) => Dm.text("(<a href='byond://?_src_=holder;[];SyndicateReply=[]'>RPLY</a>)", HrefToken(forceGlobal: TRUE), AdminLinkRef(user));

    // tg: code/__DEFINES/admin.dm:50
    public static string ADMIN_PP(object user) => Dm.text("(<a href='byond://?_src_=holder;[];adminplayeropts=[]'>PP</a>)", HrefToken(forceGlobal: TRUE), AdminLinkRef(user));

    // tg: code/__DEFINES/admin.dm:52
    public static string ADMIN_SM(object user) => Dm.text("(<a href='byond://?_src_=holder;[];subtlemessage=[]'>SM</a>)", HrefToken(forceGlobal: TRUE), AdminLinkRef(user));

    // tg: code/__DEFINES/admin.dm:53
    public static string ADMIN_TP(object user) => Dm.text("(<a href='byond://?_src_=holder;[];traitor=[]'>TP</a>)", HrefToken(forceGlobal: TRUE), AdminLinkRef(user));

    // tg: code/__DEFINES/admin.dm:56
    public static string ADMIN_CENTCOM_REPLY(object user) => Dm.text("(<a href='byond://?_src_=holder;[];CentComReply=[]'>RPLY</a>)", HrefToken(forceGlobal: TRUE), AdminLinkRef(user));

    // tg: code/__DEFINES/admin.dm:58
    public static string ADMIN_SC(object user) => Dm.text("(<a href='byond://?_src_=holder;[];adminspawncookie=[]'>SC</a>)", HrefToken(forceGlobal: TRUE), AdminLinkRef(user));

    // tg: code/__DEFINES/admin.dm:62
    public static string ADMIN_SET_SD_CODE => Dm.text("(<a href='byond://?_src_=holder;[];set_selfdestruct_code=1'>SETCODE</a>)", HrefToken(forceGlobal: TRUE));

    // tg: code/__DEFINES/admin.dm:70
    public static string ADMIN_INDIVIDUALLOG(object user) => Dm.text("(<a href='byond://?_src_=holder;[];individuallog=[]'>LOGS</a>)", HrefToken(forceGlobal: TRUE), AdminLinkRef(user));

    // tg: code/__DEFINES/admin.dm:63
    public static string ADMIN_FULLMONTY_NONAME(object user) => Dm.text("[] [] [] [] [] [] [] []", ADMIN_QUE(user), ADMIN_PP(user), ADMIN_VV(user), ADMIN_SM(user), ADMIN_FLW(user), ADMIN_TP(user), ADMIN_INDIVIDUALLOG(user), ADMIN_SMITE(user));

    // tg: code/__DEFINES/admin.dm:64
    public static string ADMIN_FULLMONTY(object user) => Dm.text("[] []", key_name_admin(user), ADMIN_FULLMONTY_NONAME(user));

    // tg: code/__DEFINES/admin.dm:59  (gaps A1)
    public static string ADMIN_SMITE(object user) => Dm.text("(<a href='byond://?_src_=holder;[];adminsmite=[]'>SMITE</a>)", HrefToken(forceGlobal: TRUE), AdminLinkRef(user));

    // tg: code/__DEFINES/admin.dm:73  (the Lua editor's link to the code of a log entry)
    public static string ADMIN_LUAVIEW_CHUNK(object state, object log_index) => Dm.text("(<a href='byond://?_src_=holder;[];lua_state=[];log_index=[]'>VIEW CODE</a>)", HrefToken(forceGlobal: TRUE), REF(state), log_index);

    // tg: code/__DEFINES/admin.dm:51  (gaps A1b)
    public static string ADMIN_VV(object atom) => Dm.text("(<a href='byond://?_src_=vars;[];Vars=[]'>VV</a>)", HrefToken(forceGlobal: TRUE), REF(atom));

    // tg: code/__DEFINES/admin.dm:75  (the paper's request_state must be TRUE for the link to show it)
    public static string ADMIN_SHOW_PAPER(object atom) => Dm.text("(<A href='byond://?_src_=holder;[];show_paper=[]'>SHOW</a>)", HrefToken(forceGlobal: TRUE), REF(atom));

    // tg: code/__DEFINES/admin.dm:79
    public static string ADMIN_PLAY_INTERNET(object text, object credit) => Dm.text("(<A href='byond://?_src_=holder;[];play_internet=[];credit=[]'>PLAY</a>)", HrefToken(forceGlobal: TRUE), url_encode(text), credit);

    // tg: code/__DEFINES/admin.dm:77
    public static string ADMIN_PRINT_FAX(object atom, object sender, object destination) => Dm.text("(<a href='byond://?_src_=holder;[];print_fax=[];sender_name=[];destination=[]'>PRINT</a>)", HrefToken(forceGlobal: TRUE), REF(atom), url_encode(sender), url_encode(destination));

    // tg: code/__DEFINES/admin.dm:71  (the macro writes REF(src) of whoever expands it; the verbs' src is the verb datum)
    public static string ADMIN_TAG(object src, object datum) => Dm.text("(<A href='byond://?src=[];[];tag_datum=[]'>TAG</a>)", REF(src), HrefToken(forceGlobal: TRUE), REF(datum));

    // tg: code/__DEFINES/admin.dm:60
    public static string ADMIN_LOOKUP(object user) => Dm.text("[][]", key_name_admin(user), ADMIN_QUE(user));

    // tg: code/__DEFINES/admin.dm:61
    public static string ADMIN_LOOKUPFLW(object user) => Dm.text("[][] []", key_name_admin(user), ADMIN_QUE(user), ADMIN_FLW(user));

    // tg: code/__DEFINES/admin.dm:65
    public static string ADMIN_JMP(atom src) => Dm.text("(<a href='byond://?_src_=holder;[];adminplayerobservecoodjump=1;X=[];Y=[];Z=[]'>JMP</a>)", HrefToken(forceGlobal: TRUE), src.x, src.y, src.z);

    // tg: code/__DEFINES/admin.dm:68
    public static string ADMIN_COORDJMP(atom src) => Dm.text("[]", src != null ? src.Admin_Coordinates_Readable(FALSE, TRUE) : "nonexistent location");

    // tg: code/__DEFINES/admin.dm:69
    public static string ADMIN_VERBOSEJMP(atom src) => Dm.text("[]", src != null ? src.Admin_Coordinates_Readable(TRUE, TRUE) : "nonexistent location");
}

// tg: code/__DEFINES/admin.dm:83 (interleaved types, rules 1.9)
public partial class atom
{
    // tg: code/__DEFINES/admin.dm:83
    public virtual object Admin_Coordinates_Readable(object area_name = null, object admin_jump_ref = null)
    {
        turf turf_at_coords = Safe_COORD_Location() as turf;
        if (turf_at_coords == null)
            return "nonexistent location";
        return Dm.text("[]([],[],[])[]", Dm.truthy(area_name) ? Dm.text("[] ", get_area_name(turf_at_coords, TRUE)) : "", turf_at_coords.x, turf_at_coords.y, turf_at_coords.z, Dm.truthy(admin_jump_ref) ? Dm.text(" []", ADMIN_JMP(turf_at_coords)) : "");
    }

    // tg: code/__DEFINES/admin.dm:87
    public virtual object Safe_COORD_Location()
    {
        atom drop_atom = drop_location() as atom;
        if (drop_atom == null)
            return null; //not a valid atom.
        turf drop_turf = get_step(drop_atom, 0); //resolve where the thing is.
        if (drop_turf == null) //incase it's inside a valid drop container, inside another container. ie if a mech picked up a closet and has it inside its internal storage.
        {
            atom last_try = drop_atom.loc?.drop_location() as atom; //one last try, otherwise fuck it.
            if (last_try != null)
                drop_turf = get_step(last_try, 0);
        }
        return drop_turf;
    }
}

// tg: code/__DEFINES/admin.dm:98
public partial class turf : atom
{
    // tg: code/__DEFINES/admin.dm:98
    public override object Safe_COORD_Location()
    {
        return this;
    }
}
