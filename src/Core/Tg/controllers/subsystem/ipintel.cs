// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/ipintel.dm, code/__DEFINES/ipintel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Globalization;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The VPN check of the login (check_ip_intel at client/New), its cache and whitelist over the ipintel and ipintel_whitelist tables of the host's
// database (AdminSqlSeam, rules 13), with the lookup through the host's HttpSeam as tg's rust-g request. It stays off unless the config gives
// IPINTEL_EMAIL (tg's default). DEVIATION(DV1066): SSipintel is not a live subsystem (it never fires, and its OnConfigLoad only tells the
// admins that the config is wrong): its procs are here and what it holds (the answers asked this run, the minute's count of requests) is the
// world's IpIntelState; the database is the host's, so tg's `sql_enabled` flag is whether the host has one; the minute of the rate limit is the
// world's time (replays have no wall clock); an address that the database had is kept in the run's answers (tg's fetch forgot to keep it, and so
// answered an internal error for each address it had cached); a request that fails or answers nothing readable is a query error (tg's runtime).
// tg's request blocks the world for as long as the service takes, which a server cannot afford: the host asks ipintel_prefetch_url what the login
// will need and makes the request on a worker thread before the Join enters the world, and the world's blocking request is answered from it (the
// answer is recorded for a replay as any host answer is); a failed lookup is kept by the host for a minute so reconnects do not ask again. Where
// the host has no database or the intel is already known, nothing is fetched. The exemptions that need the client (living playtime) are tg's
// own, applied in the world afterwards, so a player they exempt may have been looked up needlessly. Addresses are kept as text (IPv6 included).

/// <summary>What tg's SSipintel holds: the intel asked for each address this run, and the requests of the minute.</summary>
public sealed class IpIntelState
{
    /// <summary>Cache for previously queried IP addresses and those stored in the database.</summary>
    public readonly Dictionary<string, datum_ip_intel> Cached = new(StringComparer.Ordinal);

    /// <summary>The minute the count belongs to.</summary>
    public double Minute = double.NaN;

    /// <summary>The store for rate limiting.</summary>
    public double RateLimitMinute;

    /// <summary>The world's state.</summary>
    public static IpIntelState Current => World.Current.GetExtension(static _ => new IpIntelState());
}

/// The ip intel for a given address
// tg: code/controllers/subsystem/ipintel.dm:14
[DmPath("/datum/ip_intel")]
public partial class datum_ip_intel : datum
{
    /// If this intel was just queried, the status of the query
    public object query_status;
    public object result;
    public object address;
    public object date;
}

public static partial class GlobalProcs
{
    private const string IPINTEL_UNKNOWN_INTERNAL_ERROR = "unknown_internal_error";
    private const string IPINTEL_UNKNOWN_QUERY_ERROR = "unknown_query_error";
    private const string IPINTEL_RATE_LIMITED_DAY = "rate_limited_day";
    private const string IPINTEL_RATE_LIMITED_MINUTE = "rate_limited_minute";
    private const string IPINTEL_BAD_IP = "bad_ip";
    private const string IPINTEL_GOOD_IP = "good_ip";

    // tg: code/controllers/subsystem/ipintel.dm:43
    public static bool ipintel_is_enabled()
        => Dm.truthy(length(config.Get(typeof(datum_config_entry_string_ipintel_email)))) && Dm.truthy(length(config.Get(typeof(datum_config_entry_string_ipintel_base)))) && admin_sql() != null;

    // tg: code/controllers/subsystem/ipintel.dm:46
    public static string ipintel_get_address_intel_state(object address, object probability_override = null)
    {
        if (!ipintel_is_enabled())
            return IPINTEL_GOOD_IP;
        object intel = ipintel_query_address(address);
        if (intel == null)
        {
            stack_trace("query_address did not return an ip intel response", "code/controllers/subsystem/ipintel.dm", 49);
            return IPINTEL_UNKNOWN_INTERNAL_ERROR;
        }

        if (intel is string state)
            return state;

        var ip_intel = (datum_ip_intel)intel;
        if (!(Dm.eq(ip_intel.query_status, "success") || Dm.eq(ip_intel.query_status, "cached")))
            return IPINTEL_UNKNOWN_QUERY_ERROR;
        object check_probability = Dm.truthy(probability_override) ? probability_override : config.Get(typeof(datum_config_entry_number_ipintel_rating_bad));
        if (Dm.num(ip_intel.result) >= Dm.num(check_probability))
            return IPINTEL_BAD_IP;
        return IPINTEL_GOOD_IP;
    }

    /// The URL of the lookup a login from an address will need, or null when none is: ipintel is off, or this run already has the address's intel.
    /// The host fetches it before the Join enters the world; cache_days is how long the database's cached intel holds and rate_minute
    /// the lookups the config allows a minute (the host counts them, the world's own count only sees the requests it makes).
    // tg: code/controllers/subsystem/ipintel.dm:81 (the query's URL)
    public static string ipintel_prefetch_url(object address, out double cache_days, out double rate_minute)
    {
        cache_days = Dm.num(config.Get(typeof(datum_config_entry_number_ipintel_cache_length)));
        rate_minute = Dm.num(config.Get(typeof(datum_config_entry_number_ipintel_rate_minute)));
        if (!ipintel_is_enabled() || IpIntelState.Current.Cached.ContainsKey(Dm.str(address)))
            return null;
        return ipintel_query_url(address);
    }

    private static string ipintel_query_url(object address)
    {
        string query_base = Dm.text("https://[]/check.php?ip=", config.Get(typeof(datum_config_entry_string_ipintel_base)));
        return Dm.text("[][]&contact=[]&flags=b&format=json", query_base, address, config.Get(typeof(datum_config_entry_string_ipintel_email)));
    }

    // tg: code/controllers/subsystem/ipintel.dm:62
    public static object ipintel_is_rate_limited()
    {
        IpIntelState state = IpIntelState.Current;
        double expected_minute_key = Math.Floor(Dm.num(world.time) / (60 * SECONDS));

        if (state.Minute != expected_minute_key)
        {
            state.Minute = expected_minute_key;
            state.RateLimitMinute = 0;
        }

        if (state.RateLimitMinute >= Dm.num(config.Get(typeof(datum_config_entry_number_ipintel_rate_minute))))
            return IPINTEL_RATE_LIMITED_MINUTE;
        return FALSE;
    }

    // tg: code/controllers/subsystem/ipintel.dm:72
    public static object ipintel_query_address(object address, object allow_cached = null)
    {
        allow_cached ??= TRUE;
        if (!ipintel_is_enabled())
            return null;
        IpIntelState state = IpIntelState.Current;
        string key = Dm.str(address);
        if (Dm.truthy(allow_cached) && ipintel_fetch_cached_ip_intel(address))
            return state.Cached[key];
        object is_rate_limited = ipintel_is_rate_limited();
        if (Dm.truthy(is_rate_limited))
            return is_rate_limited;
        state.RateLimitMinute += 1;

        string query = ipintel_query_url(address);

        var request = Dm.@new<datum_http_request>();
        request.prepare(RUSTG_HTTP_METHOD_GET, query);
        request.execute_blocking();
        datum_http_response response = request.into_response();
        var intel = Dm.@new<datum_ip_intel>();
        DmList data;
        try
        {
            data = Dm.json_decode(response.body) as DmList;
        }
        catch (DmRuntimeException)
        {
            data = null;
        }
        if (Dm.truthy(response.errored) || data == null)
        {
            intel.query_status = "error";
            return intel;
        }
        // logger.Log(LOG_CATEGORY_DEBUG, "ip check response body", data)
        intel.query_status = data["status"];
        if (!Dm.eq(intel.query_status, "success"))
            return intel;
        intel.result = data["result"];
        if (intel.result is string)
            intel.result = text2num(intel.result);
        if (intel.result is not (float or double or int or long)) // null, or a list or object the service should not send
        {
            intel.query_status = "error";
            return intel;
        }
        intel.date = ISOtime();
        intel.address = address;
        state.Cached[key] = intel;
        ipintel_add_intel_to_database(intel);
        return intel;
    }

    // tg: code/controllers/subsystem/ipintel.dm:112
    public static void ipintel_add_intel_to_database(datum_ip_intel intel)
    {
        IAdminSql sql = admin_sql(); // SSdbcore.Connect()
        if (sql == null)
            return;
        sql.AddIpIntel(Dm.str(intel.address), Dm.num(intel.result));
    }

    // tg: code/controllers/subsystem/ipintel.dm:133
    public static bool ipintel_fetch_cached_ip_intel(object address)
    {
        IAdminSql sql = admin_sql();
        if (sql == null)
            return false;
        object ipintel_cache_length = config.Get(typeof(datum_config_entry_number_ipintel_cache_length));
        IpIntelRow data = sql.IpIntelCached(Dm.str(address), Dm.num(ipintel_cache_length));
        if (data == null)
            return false;

        var intel = Dm.@new<datum_ip_intel>();
        intel.query_status = "cached";
        intel.result = data.Result;
        intel.date = data.Date;
        intel.address = address;
        IpIntelState.Current.Cached[Dm.str(address)] = intel; // DEVIATION(DV1066): tg built the intel and let it go
        return true;
    }

    // tg: code/controllers/subsystem/ipintel.dm:163
    public static bool ipintel_is_exempt(client player)
    {
        if (player.holder != null || Dm.truthy(GLOB.deadmins[player.ckey]))
            return true;
        object exempt_living_playtime = config.Get(typeof(datum_config_entry_number_ipintel_exempt_playtime_living));
        if (Dm.num(exempt_living_playtime) > 0)
        {
            DmList play_records = player.prefs.exp;
            if (!Dm.truthy(length(play_records)))
            {
                player.set_exp_from_db();
                play_records = player.prefs.exp;
            }
            if (Dm.truthy(length(play_records)) && Dm.num(play_records[EXP_TYPE_LIVING]) > Dm.num(exempt_living_playtime))
                return true;
        }
        return false;
    }

    // tg: code/controllers/subsystem/ipintel.dm:176
    public static bool ipintel_is_whitelisted(object ckey)
        => admin_sql()?.IpIntelWhitelisted(Dm.str(ckey)) == true; // a query that fails is not a whitelist (tg's broken query)

    private static void ipintel_log(object text) => log_access(Dm.str(text));
}

public partial class client
{
    /// Asks whether the connection is a VPN's and refuses it when the config says so.
    // tg: code/controllers/subsystem/ipintel.dm:239
    public virtual async DmTask check_ip_intel()
    {
        if (!ipintel_is_enabled())
            return;
        if (ipintel_is_exempt(this) || ipintel_is_whitelisted(ckey))
            return;

        string intel_state = ipintel_get_address_intel_state(address);
        bool reject_bad_intel = Dm.truthy(config.Get(typeof(datum_config_entry_flag_ipintel_reject_bad)));
        bool reject_unknown_intel = Dm.truthy(config.Get(typeof(datum_config_entry_flag_ipintel_reject_unknown)));
        bool reject_rate_limited = Dm.truthy(config.Get(typeof(datum_config_entry_flag_ipintel_reject_rate_limited)));

        bool connection_rejected = false;
        IpIntelState.Current.Cached.TryGetValue(Dm.str(address), out datum_ip_intel intel);
        switch (intel_state)
        {
            case IPINTEL_BAD_IP:
                log_access(Dm.text("IPINTEL: [] was flagged as a VPN with []% likelihood.", ckey, Dm.num(intel?.result) * 100));
                if (reject_bad_intel)
                {
                    to_chat_immediate(this, span_boldnotice("Your connection has been detected as a VPN."));
                    connection_rejected = true;
                }
                else
                    message_admins(Dm.text("IPINTEL: [] has been flagged as a VPN with []% likelihood.", key_name_admin(this), Dm.num(intel?.result) * 100));
                break;

            case IPINTEL_RATE_LIMITED_DAY:
            case IPINTEL_RATE_LIMITED_MINUTE:
                log_access(Dm.text("IPINTEL: [] was unable to be checked due to the rate limit.", ckey));
                if (reject_rate_limited)
                {
                    to_chat_immediate(this, span_boldnotice("New connections are not being allowed at this time."));
                    connection_rejected = true;
                }
                else
                    message_admins(Dm.text("IPINTEL: [] was unable to be checked due to rate limiting.", key_name_admin(this)));
                break;

            case IPINTEL_UNKNOWN_INTERNAL_ERROR:
            case IPINTEL_UNKNOWN_QUERY_ERROR:
                log_access(Dm.text("IPINTEL: [] unable to be checked due to an error.", ckey));
                if (reject_unknown_intel)
                {
                    to_chat_immediate(this, span_boldnotice("Your connection cannot be processed at this time."));
                    connection_rejected = true;
                }
                else
                    message_admins(Dm.text("IPINTEL: [] was unable to be checked due to an error.", key_name_admin(this)));
                break;
        }

        if (!connection_rejected)
            return;

        DmList contact_where = Dm.list();
        object forum_url = config.Get(typeof(datum_config_entry_string_forumurl));
        if (Dm.truthy(forum_url))
            contact_where.Add(Dm.text("<a href='[]'>Forums</a>", forum_url));
        object appeal_url = config.Get(typeof(datum_config_entry_string_banappeals));
        if (Dm.truthy(appeal_url))
            contact_where.Add(Dm.text("<a href='[]'>Ban Appeals</a>", appeal_url));

        string message_string = "Your connection has been rejected at this time. If you believe this is in error or have any questions please contact an admin";
        if (Dm.truthy(length(contact_where)))
            message_string += Dm.text(" at []", english_list(contact_where));
        else
            message_string += " somehow.";
        message_string += ".";

        to_chat_immediate(this, span_userdanger(message_string));
        qdel(this);
    }
}

// tg: code/controllers/subsystem/ipintel.dm:198  ADMIN_VERB(ipintel_allow, R_BAN, "Whitelist Player VPN", "Allow a player to connect even if they are using a VPN.", ADMIN_CATEGORY_IPINTEL)
public partial class datum_admin_verb_ipintel_allow : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_ipintel_allow), "/datum/admin_verb/ipintel_allow/proc/__avd_do_verb", "ckey", VERB_ARG_TYPE_TEXT, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object ckey = structured_args["ckey"];
        if (!ipintel_is_enabled())
            to_chat(user, "The ipintel system is not currently enabled but you can still edit the whitelists");
        // DEVIATION(DV1066): a ckey is a ckey (the database holds ckeys, 32 characters), and the admin's rights are the verb's
        ckey = Dm.ckey(ckey);
        if (!Dm.truthy(ckey))
            return;
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(user, span_warning("Couldn't connect to the database."));
            return;
        }
        if (ipintel_is_whitelisted(ckey))
        {
            to_chat(user, "Player is already whitelisted.");
            return;
        }

        sql.IpIntelWhitelist(Dm.str(ckey), Dm.str(user.ckey));
        message_admins(Dm.text("IPINTEL: [] has whitelisted '[]'", key_name_admin(user), ckey));
        await DmTask.CompletedTask;
    }
}

// tg: code/controllers/subsystem/ipintel.dm:223  ADMIN_VERB(ipintel_revoke, R_BAN, "Revoke Player VPN Whitelist", "Revoke a player's VPN whitelist.", ADMIN_CATEGORY_IPINTEL)
public partial class datum_admin_verb_ipintel_revoke : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_ipintel_revoke), "/datum/admin_verb/ipintel_revoke/proc/__avd_do_verb", "ckey", VERB_ARG_TYPE_TEXT, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object ckey = structured_args["ckey"];
        if (!ipintel_is_enabled())
            to_chat(user, "The ipintel system is not currently enabled but you can still edit the whitelists");
        ckey = Dm.ckey(ckey);
        if (!Dm.truthy(ckey))
            return;
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(user, span_warning("Couldn't connect to the database."));
            return;
        }
        if (!ipintel_is_whitelisted(ckey))
        {
            to_chat(user, "Player is not whitelisted.");
            return;
        }
        sql.IpIntelRevoke(Dm.str(ckey));
        message_admins(Dm.text("IPINTEL: [] has revoked the VPN whitelist for '[]'", key_name_admin(user), ckey));
        await DmTask.CompletedTask;
    }
}
