// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/map_vote.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. SSmap_vote keeps the map vote's tallies (data/map_vote_cache.json, in the host's persistence folder), picks the
// next map from them and sets it with the map config's MakeNextMap (data/next_map.json), which the host reads when the world
// reboots to build the next round's map. The var block is generated.

// tg: code/controllers/subsystem/map_vote.dm:3  SUBSYSTEM_DEF(map_vote)
public partial class datum_controller_subsystem_map_vote : datum_controller_subsystem
{
    // tg: code/controllers/subsystem/map_vote.dm:1  #define MAP_VOTE_CACHE_LOCATION (file-local)
    public const string MAP_VOTE_CACHE_LOCATION = "data/map_vote_cache.json";

    // The New() that SUBSYSTEM_DEF(map_vote) defines (__DEFINES/MC.dm:93-96), with NEW_SS_GLOBAL(SSmap_vote) (__DEFINES/MC.dm:29)
    // expanded inline (it reads src).
    // tg: code/controllers/subsystem/map_vote.dm:3
    public override async DmTask New(params object[] __extra)
    {
        if (SSmap_vote != this)
        {
            if (SSmap_vote is datum_controller_subsystem_map_vote)
            {
                Recover();
                qdel(SSmap_vote);
            }
            SSmap_vote = this;
        }
        PreInit();
    }

    // tg: code/controllers/subsystem/map_vote.dm:31
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        if (Dm.truthy(Dm.fexists(MAP_VOTE_CACHE_LOCATION)))
        {
            map_vote_cache = json_decode(Dm.file2text(MAP_VOTE_CACHE_LOCATION)) as DmList ?? Dm.list();
            float carryover = Dm.num(config.Get(typeof(datum_config_entry_number_map_vote_tally_carryover_percentage)));
            foreach (object map_id in Dm.each(map_vote_cache))
                map_vote_cache[map_id] = round(Dm.num(map_vote_cache[map_id]) * (carryover / 100));
            sanitize_cache();
        }
        else
            map_vote_cache = Dm.list();
        update_tally_printout();
        return SS_INIT_SUCCESS;
    }

    // tg: code/controllers/subsystem/map_vote.dm:43
    public virtual void write_cache()
    {
        rustg_file_write(json_encode(map_vote_cache), MAP_VOTE_CACHE_LOCATION);
    }

    // tg: code/controllers/subsystem/map_vote.dm:46
    public virtual void sanitize_cache()
    {
        float max = Dm.num(config.Get(typeof(datum_config_entry_number_map_vote_maximum_tallies)));
        foreach (object map_id in Dm.each(map_vote_cache))
        {
            if (!Dm.@in(map_id, config.maplist))
                Dm.remove(ref map_vote_cache, map_id);
            float count = Dm.num(map_vote_cache[map_id]);
            if (count > max)
                map_vote_cache[map_id] = max;
        }
    }

    private float _last_message_at = -1; // the proc's var/static last_message_at

    // tg: code/controllers/subsystem/map_vote.dm:55
    public virtual void send_map_vote_notice(params object[] args)
    {
        if (_last_message_at == world.time)
            message_admins("Call to send_map_vote_notice twice in one game tick. Yell at someone to condense messages.");
        _last_message_at = world.time;

        DmList messages = Dm.list(args);
        to_chat(world, span_purple(boxed_message(I18n.T("Map Vote<br><hr>[]", messages.Join("<br>")))));
    }

    // tg: code/controllers/subsystem/map_vote.dm:64
    public virtual void finalize_map_vote(datum_vote_map_vote map_vote = null)
    {
        if (Dm.truthy(already_voted))
        {
            message_admins("Attempted to finalize a map vote after a map vote has already been finalized.");
            return;
        }
        already_voted = TRUE;

        float flat = Dm.num(config.Get(typeof(datum_config_entry_number_map_vote_flat_bonus)));
        previous_cache = map_vote_cache.Copy();
        foreach (object map_id in Dm.each(map_vote.choices))
        {
            var map = config.maplist[map_id] as datum_map_config;
            map_vote_cache[map_id] = Dm.num(map_vote_cache[map_id]) + (Dm.num(map_vote.choices[map_id]) * map.voteweight) + flat;
        }
        sanitize_cache();
        write_cache();
        update_tally_printout();

        if (Dm.truthy(admin_override))
        {
            send_map_vote_notice(I18n.T("Admin Override is in effect. Map will not be changed."), I18n.T("Tallies are recorded and saved."));
            return;
        }

        object winner = null;
        float winner_amount = 0;
        foreach (object map in Dm.each(map_vote.choices))
        {
            if (!Dm.truthy(winner_amount))
            {
                winner = map;
                winner_amount = Dm.num(map_vote_cache[map]);
                continue;
            }
            if (Dm.num(map_vote_cache[map]) <= winner_amount)
                continue;
            winner = map;
            winner_amount = Dm.num(map_vote_cache[map]);
        }

        if (!Dm.truthy(winner))
            throw Dm.CRASH("assertion failed: No winner found in map vote.", "code/controllers/subsystem/map_vote.dm", 94);
        set_next_map(config.maplist[winner] as datum_map_config);
        DmList messages = Dm.list(I18n.T("Map Selected - []", span_bold(next_map_config.map_name)));
        messages.Add(I18n.T("Tallies at the time of selection:"));
        messages.Add(tally_printout);

        // do not reset tallies if only one map is even possible
        if (Dm.length(map_vote.choices) > 1)
        {
            map_vote_cache[winner] = config.Get(typeof(datum_config_entry_number_map_vote_minimum_tallies));
            write_cache();
            update_tally_printout();
        }
        else
            messages.Add(I18n.T("Only one map was possible, tallies were not reset."));

        send_map_vote_notice(Dm.each(messages).ToArray());
    }

    /// Returns a list of all map options that are invalid for the current population.
    // tg: code/controllers/subsystem/map_vote.dm:111
    public virtual DmList get_valid_map_vote_choices()
    {
        float filter_threshold = 0;
        if (Dm.truthy(SSticker.HasRoundStarted()))
            filter_threshold = Dm.num(get_active_player_count(alive_check: FALSE, afk_check: TRUE, human_check: FALSE));
        else
            filter_threshold = Dm.length(GLOB.clients);

        // Cached because it's called off ui_data, I really don't think this is worth it but whatever
        if (filter_threshold == player_cache && votable_map_cache != null)
            return votable_map_cache.Copy();

        player_cache = filter_threshold;
        DmList pop_valid_maps = Dm.list();
        // Fill in our default choices with all of the maps in our map config, if they are votable and not blocked.
        DmList maps = shuffle(config.maplist) as DmList;
        foreach (object map in Dm.each(maps))
        {
            var possible_config = config.maplist[map] as datum_map_config;
            if (!Dm.truthy(possible_config.votable))
                continue;
            if (possible_config.config_min_users > 0 && filter_threshold < possible_config.config_min_users)
                continue;
            if (possible_config.config_max_users > 0 && filter_threshold > possible_config.config_max_users)
                continue;
            pop_valid_maps.Add(possible_config.map_name);
        }

        // Remove stale (played twice in the past KEEP_ROUNDS_MAP + 1 rounds (including this one as the + 1)) maps
        DmList freshened_valid_maps = Dm.list();
        foreach (object map_name in Dm.each(pop_valid_maps))
        {
            if (Dm.@in(map_name, SSpersistence?.blocked_maps)) // PORT(harness): the toy worlds run without SSpersistence
                continue;
            freshened_valid_maps.Add(map_name);
        }

        // We might stale out all valid maps, in that case just ignore the stale system
        if (Dm.length(freshened_valid_maps) == 0)
        {
            votable_map_cache = pop_valid_maps.Copy();
            return pop_valid_maps;
        }

        votable_map_cache = freshened_valid_maps.Copy();
        return freshened_valid_maps;
    }

    // tg: code/controllers/subsystem/map_vote.dm:150
    public virtual DmList filter_cache_to_valid_maps()
    {
        float connected_players = Dm.length(GLOB.player_list);
        DmList valid_maps = Dm.list();
        foreach (object map_id in Dm.each(map_vote_cache))
        {
            var map = config.maplist[map_id] as datum_map_config;
            if (!Dm.truthy(map.votable))
                continue;
            if (map.config_min_users > 0 && (connected_players < map.config_min_users))
                continue;
            if (map.config_max_users > 0 && (connected_players > map.config_max_users))
                continue;
            valid_maps[map_id] = map_vote_cache[map_id];
        }
        return valid_maps;
    }

    // tg: code/controllers/subsystem/map_vote.dm:165
    public virtual object set_next_map(datum_map_config change_to = null)
    {
        if (!Dm.truthy(change_to.MakeNextMap()))
        {
            message_admins(Dm.text("Failed to set new map with next_map.json for []!", change_to.map_name));
            return FALSE;
        }

        next_map_config = change_to;
        return TRUE;
    }

    // tg: code/controllers/subsystem/map_vote.dm:173
    public virtual void revert_next_map(client user = null)
    {
        if (next_map_config == null)
            return;
        if (previous_cache != null)
        {
            map_vote_cache = previous_cache;
            previous_cache = null;
        }

        already_voted = FALSE;
        admin_override = FALSE;
        next_map_config = null;

        if (user != null)
        {
            message_admins(Dm.text("[] has reverted the next map selection. Voting re-enabled.", key_name_admin(user)));
            log_admin(Dm.text("[] reverted the next map selection.", key_name_admin(user)));
        }
        send_map_vote_notice(I18n.T("Next map reverted. Voting re-enabled."));
    }

    // tg: code/controllers/subsystem/map_vote.dm:191
    public virtual void update_tally_printout()
    {
        DmList data = Dm.list();
        foreach (object map_id in Dm.each(map_vote_cache))
        {
            var map = config.maplist[map_id] as datum_map_config;
            data.Add(Dm.text("[] - []", map.map_name, map_vote_cache[map_id]));
        }
        string tally_msg = span_tooltip(I18n.T("A map's tallies are reset after it wins a vote. "
            + "Otherwise, they are carried over and added onto from the next vote on the next round, "
            + "until it eventually wins and is reset."), I18n.T("Current Tallies"));
        tally_printout = boxed_message(Dm.text("[]<br><hr>[]", tally_msg, data.Join("<br>")));
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/map_vote.dm:3  SUBSYSTEM_DEF(map_vote): GLOBAL_REAL(SSmap_vote, /datum/controller/subsystem/map_vote)
    internal datum_controller_subsystem_map_vote SSmap_vote;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_map_vote SSmap_vote => ref TgState.Current.SSmap_vote;
}
