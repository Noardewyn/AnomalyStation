// Translated from tgstation (snapshot 1d99bd7f): code/datums/votes/map_vote.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the vote for the next round's map, its choices the stations of maps.txt that the population allows
// (SSmap_vote). The var block is generated.

// tg: code/datums/votes/map_vote.dm:1
public partial class datum_vote_map_vote : datum_vote
{
    // tg: code/datums/votes/map_vote.dm:8
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        default_choices = SSmap_vote?.get_valid_map_vote_choices(); // PORT(harness): a test world may run without SSmap_vote
    }

    // tg: code/datums/votes/map_vote.dm:12
    public override async DmTask<object> create_vote(mob vote_creator = null)
    {
        default_choices = SSmap_vote.get_valid_map_vote_choices();
        object result = await base.create_vote(vote_creator);
        if (!Dm.truthy(result))
            return FALSE;

        if (Dm.length(choices) == 1) // Only one choice, no need to vote. Let's just auto-rotate it to the only remaining map because it would just happen anyways.
        {
            var change_me_out = config.maplist[choices[1]] as datum_map_config;
            finalize_vote(choices[1]); // voted by not voting, very sad.
            to_chat(world, span_boldannounce(I18n.T("The map vote has been skipped because there is only one map left to vote for. The map has been changed to [].", change_me_out.map_name)));
            return FALSE;
        }
        if (Dm.length(choices) == 0)
        {
            to_chat(world, span_boldannounce(I18n.T("A map vote was called, but there are no maps to vote for! Players, complain to the admins. Admins, complain to the coders.")));
            return FALSE;
        }

        return TRUE;
    }

    // tg: code/datums/votes/map_vote.dm:30
    public override object toggle_votable()
    {
        Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_allow_vote_map), Dm.truthy(config.Get(typeof(datum_config_entry_flag_allow_vote_map))) ? FALSE : TRUE));
        return null;
    }

    // tg: code/datums/votes/map_vote.dm:33
    public override object is_config_enabled()
    {
        return config.Get(typeof(datum_config_entry_flag_allow_vote_map));
    }

    // tg: code/datums/votes/map_vote.dm:36
    public override object can_be_initiated(object forced = null)
    {
        object result = base.can_be_initiated(forced);
        if (!Dm.eq(result, VOTE_AVAILABLE))
            return result;

        if (SSmap_vote.next_map_config != null)
            return I18n.T("The next map has already been selected.");

        // The below case will be caught in create_vote() if the vote is being forced
        // This ensures proper map rotation if there aren't enough votable maps for whatever reason
        if (Dm.truthy(forced))
            return VOTE_AVAILABLE;

        DmList new_choices = SSmap_vote.get_valid_map_vote_choices();
        float num_choices = Dm.length(new_choices);
        if (num_choices <= 1)
            return num_choices == 1 ? I18n.T("There is only one map to choose from.") : I18n.T("There are no maps to choose from.");

        return VOTE_AVAILABLE;
    }

    // tg: code/datums/votes/map_vote.dm:57
    public override object get_result_text(DmList all_winners = null, object real_winner = null, DmList non_voters = null)
    {
        return null;
    }

    // tg: code/datums/votes/map_vote.dm:60
    public override DmList get_vote_result(DmList non_voters = null)
    {
        // Even if we have default no vote off,
        // if our default map is null for some reason, we shouldn't continue
        if (Dm.truthy(config.Get(typeof(datum_config_entry_flag_default_no_vote))) || config.defaultmap == null)
            return base.get_vote_result(non_voters);

        foreach (object non_voter_ckey in Dm.each(non_voters))
        {
            var non_voter_client = non_voters[non_voter_ckey] as client;
            // Non-voters will have their preferred map voted for automatically.
            object their_preferred_map = non_voter_client?.prefs.read_preference(typeof(datum_preference_choiced_preferred_map));
            // If the non-voter's preferred map is null for some reason, we just use the default map.
            object voting_for = Dm.truthy(their_preferred_map) ? their_preferred_map : config.defaultmap.map_name;

            if (Dm.@in(voting_for, choices))
                choices[voting_for] = Dm.add(choices[voting_for], 1);
        }

        return base.get_vote_result(non_voters);
    }

    // tg: code/datums/votes/map_vote.dm:77
    public override void finalize_vote(object winning_option = null)
    {
        SSmap_vote.finalize_map_vote(this);
    }
}
