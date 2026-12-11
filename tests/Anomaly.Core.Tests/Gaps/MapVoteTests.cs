using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The map rotation and the map vote: tg's maps.txt read by loadmaplist into config.maplist (each map's json and map file at tg's paths),
/// the vote's choices by the population and the recent maps, the tallies (votes times the map's weight, the flat bonus, the winner's reset)
/// kept in data/map_vote_cache.json for the next round, the winner written to data/next_map.json, the non-voters given to the default map,
/// the one-choice vote that rotates without voting, the revert, and the restart vote that reverts a chosen map.
/// </summary>
public class MapVoteTests
{
    private const string MapsTxt = """
        This file contains a list of maps for use in map rotation.
        # a comment
        map alpha
        	default
        	votable
        endmap
        map beta
        	minplayers 1
        	voteweight 2
        	votable
        endmap
        map gamma
        	maxplayers 0
        endmap
        map delta
        	votable
        	disabled
        endmap
        map missing
        	votable
        endmap
        """;

    private static string Json(string name) => "{\"version\": 1, \"map_name\": \"" + name + "\", \"map_path\": \"map_files/" + name + "\", \"map_file\": \"" + name + ".dmm\"}";

    // maps.txt and the maps it names (but "missing") in the world's files, as the host puts them there
    private static void Maps(World w)
    {
        IDmFileSystem files = DmWorldState.Of(w).Files;
        files.WriteText("config/maps.txt", MapsTxt);
        foreach (string name in new[] { "Alpha", "Beta", "Gamma", "Delta" })
        {
            files.WriteText("_maps/map_jsons/" + name.ToLowerInvariant() + ".json", Json(name));
            files.WriteText("_maps/map_files/" + name + "/" + name + ".dmm", "map");
        }
    }

    private static AudioRoom Room(ulong seed, IDmFileSystem files = null)
    {
        var r = new AudioRoom(16, 11, seed: seed, configure: w =>
        {
            if (files != null)
                DmWorldState.Of(w).Files = files;
            Maps(w);
        });
        r.Step(Second);
        return r;
    }

    private static IDmFileSystem Files(AudioRoom r) => r.In(() => DmWorldState.Current.Files);

    private static datum_vote_map_vote StartVote()
    {
        Assert.True(Dm.truthy(Waiting.NoSleep(SSvote.initiate_vote(typeof(datum_vote_map_vote), vote_initiator_name: "Map Rotation", forced: TRUE))), "the map vote starts");
        return Assert.IsType<datum_vote_map_vote>(SSvote.current_vote);
    }

    [Fact]
    public void Maps_txt_gives_the_rotation_its_maps_with_their_settings_and_the_default_map()
    {
        var r = Room(18640);
        r.In(() =>
        {
            Assert.Equal(new object[] { "Alpha", "Beta", "Gamma" }, config.maplist.CopyItems());
            var beta = (datum_map_config)config.maplist["Beta"];
            Assert.Equal(1f, beta.config_min_users);
            Assert.Equal(2f, beta.voteweight);
            Assert.True(Dm.truthy(beta.votable));
            Assert.False(Dm.truthy(((datum_map_config)config.maplist["Gamma"]).votable));
            Assert.Same(config.maplist["Alpha"], config.defaultmap);
            Assert.Equal("_maps/map_jsons/beta.json", beta.config_filename);

            // the preferred map preference offers the default and the votable maps
            var preferred = (datum_preference_choiced_preferred_map)GLOB.preference_entries[typeof(datum_preference_choiced_preferred_map)];
            Assert.Equal(new object[] { "", "Alpha", "Beta" }, preferred.init_possible_values().CopyItems());
            var names = (DmList)((DmList)preferred.compile_constant_data())[CHOICED_PREFERENCE_DISPLAY_NAMES];
            Assert.Equal("Default (Alpha)", names[""]);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_choices_are_the_votable_maps_the_population_allows_without_the_recent_ones()
    {
        var r = Room(18641);
        r.In(() =>
        {
            // nobody on: beta wants a player
            Assert.Equal(new object[] { "Alpha" }, SSmap_vote.get_valid_map_vote_choices().CopyItems());
            // alpha was played in the recent rounds: but it is the only map, so the stale rule is ignored
            SSpersistence.blocked_maps = Dm.list("Alpha");
            SSmap_vote.player_cache = -1;
            Assert.Equal(new object[] { "Alpha" }, SSmap_vote.get_valid_map_vote_choices().CopyItems());
        });
        r.Join(4, 4, "alice");
        r.In(() =>
        {
            SSpersistence.blocked_maps = Dm.list();
            Assert.Equal(new[] { "Alpha", "Beta" }, SSmap_vote.get_valid_map_vote_choices().CopyItems().Select(Dm.str).Order(StringComparer.Ordinal));
            SSpersistence.blocked_maps = Dm.list("Alpha");
            SSmap_vote.player_cache = -1;
            Assert.Equal(new object[] { "Beta" }, SSmap_vote.get_valid_map_vote_choices().CopyItems());
            // the shuttle's forced vote may start with any number of maps
            Assert.Equal(VOTE_AVAILABLE, ((datum_vote)SSvote.possible_votes["Map"]).can_be_initiated(TRUE));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_winner_is_the_map_with_the_most_tallies_and_becomes_the_next_map()
    {
        var r = Room(18642);
        mob_living_carbon_human alice = r.Join(4, 4, "alice");
        r.In(() =>
        {
            SSpersistence.blocked_maps = Dm.list();
            datum_vote_map_vote vote = StartVote();
            Assert.Equal(new[] { "Alpha", "Beta" }, vote.choices.CopyItems().Select(Dm.str).Order(StringComparer.Ordinal));
            Assert.Null(vote.get_result_text(Dm.list(), null, Dm.list()));

            // alice does not vote: tg gives a non-voter's vote to her preferred map, the default map without one
            vote.choices["Alpha"] = 1f;
            vote.choices["Beta"] = 2f;
            Assert.Empty(vote.get_vote_result(Dm.list(Dm.kv(alice.client.ckey, alice.client))).CopyItems()); // tg's map vote picks no winner itself
            Assert.Equal(2f, vote.choices["Alpha"]);

            vote.finalize_vote(null);
            // alpha 2 votes x 1 + the flat 5 = 7; beta 2 x 2 + 5 = 9 wins, and its tallies go back to the minimum
            Assert.Equal(7f, Dm.num(SSmap_vote.map_vote_cache["Alpha"]));
            Assert.Equal(1f, Dm.num(SSmap_vote.map_vote_cache["Beta"]));
            Assert.Equal("Beta", SSmap_vote.next_map_config.map_name);
            Assert.Equal(Json("Beta"), Dm.str(file2text(PATH_TO_NEXT_MAP_JSON)));
            Assert.Contains("Alpha - 7", SSmap_vote.tally_printout);
            Assert.Equal("The next map has already been selected.", vote.can_be_initiated(TRUE));

            // the vote is finalized once
            vote.finalize_vote(null);
            Assert.Equal(1f, Dm.num(SSmap_vote.map_vote_cache["Beta"]));

            // the tally verb shows them to a player
            alice.client.map_vote_tally_count();
        });
        r.Step(2);
        Assert.True(r.In(() => Dm.truthy(fexists(datum_controller_subsystem_map_vote.MAP_VOTE_CACHE_LOCATION))), "the tallies are kept");

        // the next round reads the tallies back (all of them carried over, as tg ships it)
        var next = Room(18643, Files(r));
        next.In(() =>
        {
            Assert.Equal(7f, Dm.num(SSmap_vote.map_vote_cache["Alpha"]));
            Assert.Equal(1f, Dm.num(SSmap_vote.map_vote_cache["Beta"]));
            Assert.Null(SSmap_vote.next_map_config);
        });
        r.AssertNoRuntimes();
        next.AssertNoRuntimes();
    }

    [Fact]
    public void A_vote_with_one_map_left_rotates_to_it_without_voting()
    {
        var r = Room(18644);
        r.In(() =>
        {
            Assert.False(Dm.truthy(Waiting.NoSleep(SSvote.initiate_vote(typeof(datum_vote_map_vote), vote_initiator_name: "Map Rotation", forced: TRUE))));
            Assert.Null(SSvote.current_vote);
            Assert.Equal("Alpha", SSmap_vote.next_map_config.map_name);
            Assert.Equal(5f, Dm.num(SSmap_vote.map_vote_cache["Alpha"])); // no votes, the flat bonus, kept: only one map was possible
            Assert.Equal(Json("Alpha"), Dm.str(file2text(PATH_TO_NEXT_MAP_JSON)));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_reverted_selection_restores_the_tallies_and_a_passed_restart_vote_reverts_it()
    {
        var r = Room(18645);
        r.Join(4, 4, "alice");
        r.In(() =>
        {
            SSpersistence.blocked_maps = Dm.list();
            datum_vote_map_vote vote = StartVote();
            vote.choices["Beta"] = 3f;
            vote.finalize_vote(null);
            Assert.Equal("Beta", SSmap_vote.next_map_config.map_name);
            SSmap_vote.revert_next_map();
            Assert.Null(SSmap_vote.next_map_config);
            Assert.False(Dm.truthy(SSmap_vote.already_voted));
            Assert.Equal(0, Dm.length(SSmap_vote.map_vote_cache)); // the tallies before the vote

            // chosen again, then a restart vote passes: the next map is reset as the round ends
            vote = StartVote();
            vote.choices["Alpha"] = 1f;
            vote.finalize_vote(null);
            Assert.NotNull(SSmap_vote.next_map_config);
            var restart = (datum_vote_restart_vote)SSvote.possible_votes["Restart"];
            restart.finalize_vote("Restart Round");
            Assert.Null(SSmap_vote.next_map_config);
            Assert.True(Dm.eq(SSticker.force_ending, FORCE_END_ROUND), "the round ends");
        });
        r.AssertNoRuntimes();
    }
}
