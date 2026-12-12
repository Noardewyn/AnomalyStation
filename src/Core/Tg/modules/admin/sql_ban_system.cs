// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/sql_ban_system.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// is_banned_from, retrieve_ban_cache and build_ban_cache (:17-180). The server bans of world/IsBanned and the ban creation are the
// host's (ServerHost.Admin.cs: IsBanned, create_ban, unban), and tg's ban panel waits for its port. tg's SQL queries of the ban table are the
// host database's (AdminSqlSeam, rules 13): SSdbcore connecting is a database being installed, a failed query is a null answer. Without
// one (the Core tests, a server without a database) nobody is role banned, as in tg without a database. The host's queries do not
// sleep, so a cache build always ends before the next check and retrieve_ban_cache's wait for a running build never starts.

public static partial class GlobalProcs
{
    /**
     * Checks client ban cache or, if it doesn't exist, queries the DB ban table to see if the player's
     * ckey is banned from at least one of the provided roles.
     *
     * Returns TRUE if the player matches with one or more role bans.
     * Returns FALSE if the player doesn't match with any role bans. Possible errors states also return FALSE.
     *
     * Args:
     * * player_key - Either key or ckey of the player you want to check for role bans.
     * * roles - Accepts either a single role string, or a list of role strings.
     */
    // tg: code/modules/admin/sql_ban_system.dm:17
    public static object is_banned_from(object player_key = null, object roles = null)
    {
        if (!Dm.truthy(player_key))
        {
            stack_trace("Called is_banned_from without specifying a ckey.", "code/modules/admin/sql_ban_system.dm", 19);
            return FALSE;
        }

        // Convert to ckey. This allows is_banned_from to take either key or ckey interchangably,
        // and is officially a feature of the proc.
        string player_ckey = ckey(player_key);

        client player_client = GLOB.directory[player_ckey] as client;

        // If there's a player client, we try to set up their ban cache (if it doesn't already exist) and test from that.
        if (player_client != null)
        {
            // If this isn't a list, the client disconnected while building it.
            if (retrieve_ban_cache(player_client) is not DmList ban_cache)
                return FALSE;

            // If it is a list, check each role.
            if (roles is DmList role_list)
            {
                foreach (object role in Dm.each<object>(role_list))
                {
                    if (Dm.@in(role, ban_cache))
                        return TRUE; //they're banned from at least one role, no need to keep checking
                }

                return FALSE;
            }

            // Otherwise, it's just a single role string. Return if it's in the ban cache.
            return Dm.num(Dm.@in(roles, ban_cache));
        }

        // If there's no player client, we'll ask the database.
        bool must_apply_to_admins = GLOB.admin_datums[player_ckey] != null || Dm.truthy(GLOB.deadmins[player_ckey]);
        var sql_roles = new List<string>();
        if (roles is DmList asked)
        {
            foreach (object role in Dm.each<object>(asked))
                sql_roles.Add(Dm.str(role));
        }
        else
            sql_roles.Add(Dm.str(roles));

        // SELECT 1 FROM ban WHERE ckey = :player_ckey AND role IN (...) AND unbanned_datetime IS NULL
        // AND (expiration_time IS NULL OR expiration_time > NOW()) AND (NOT :must_apply_to_admins OR applies_to_admins = 1)
        bool? banned = admin_sql()?.IsBannedFrom(player_ckey, sql_roles, must_apply_to_admins);

        // If there's an SQL error, return FALSE.
        // If there are any rows, we got a match and they're role banned from at least one role.
        // Otherwise, they're not banned from any roles in the DB.
        return Dm.num(banned == true);
    }

    /// Gets the ban cache of the passed in client
    /// If the cache has not been generated, we start off a query
    /// If we still have a query going for this request, we just sleep until it's received back
    // tg: code/modules/admin/sql_ban_system.dm:125
    public static object retrieve_ban_cache(client player_client = null)
    {
        if (QDELETED(player_client))
            return null;

        if (player_client.ban_cache != null)
            return player_client.ban_cache;

        float config_delay = Dm.num(config.Get(typeof(datum_config_entry_number_blocking_query_timeout))) * SECONDS;
        // If we haven't got a query going right now, or we've timed out on the old query
        if (player_client.ban_cache_start + config_delay < REALTIMEOFDAY())
            return build_ban_cache(player_client);

        // tg: :137-146  the wait cycle (stoplag(2) while another request's build runs): the host's builds never sleep, so none is running here

        // If we have a ban cache, use it. if we've timed out, go ahead and start another query would you?
        // This will update any other sleep loops, so we should only run one at a time
        return player_client.ban_cache ?? build_ban_cache(player_client);
    }

    // tg: code/modules/admin/sql_ban_system.dm:151
    public static object build_ban_cache(client player_client = null)
    {
        IAdminSql sql = admin_sql();
        if (sql == null) // !SSdbcore.Connect()
            return null;
        if (QDELETED(player_client))
            return null;
        float current_time = REALTIMEOFDAY();
        player_client.ban_cache_start = current_time;

        object ckey = player_client.ckey;
        DmList ban_cache = Dm.list();
        bool is_admin = false;
        if (GLOB.admin_datums[ckey] != null || Dm.truthy(GLOB.deadmins[ckey]))
            is_admin = true;
        // SELECT role, applies_to_admins FROM ban WHERE ckey = :ckey AND unbanned_datetime IS NULL
        // AND (expiration_time IS NULL OR expiration_time > NOW())
        var rows = sql.ActiveRoleBans(new[] { Dm.str(ckey) });
        // After we sleep, we check if this was the most recent cache build, and if so we clear our start time
        if (player_client?.ban_cache_start == current_time)
            player_client.ban_cache_start = 0;
        if (rows == null)
            return null;

        foreach ((string _, string role, bool applies_to_admins) in rows)
        {
            if (is_admin && !applies_to_admins)
                continue;
            ban_cache[role] = TRUE;
        }
        if (QDELETED(player_client)) // Disconnected while working with the DB.
            return null;
        player_client.ban_cache = ban_cache;
        return ban_cache;
    }
}
