// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/dead/new_player/poll.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Globalization;
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the player's poll list, the five poll types' pages and their voting, over the poll tables of the host's database
// (AdminSqlSeam, rules 13). DEVIATION(DV1064): the port's browse() pages carry links only, so tg's forms are links: an option poll's option
// is a vote on a click, a text poll asks for the reply in a prompt, and a rating, multiple choice or instant runoff ballot is built with links
// (a rating, a tick, a move up or down) that the mob remembers until the Submit link sends it to vote_on_poll_handler as the form's
// href_list. The IRV page's drag and drop has no counterpart. A rating's choices are bounded (100 a option), a ballot names each option once,
// and every option a ballot names must be one of the poll's.
// A reply is encoded when it is stored, whatever its way in, and an address is the text of the player's (IPv6 too). The world's boot asks the
// seam for the polls, so a replay is tied to the build that recorded it, as the world's other code is: a log written before the polls were
// ported lacks that first recorded answer and its later ones shift.

public partial class mob_dead_new_player
{
    private const int POLL_RATING_CHOICES = 100;
    private const int POLL_REPLY_MAX = 2048;

    /// The ballots under way, by the poll's reference: a rating's choices, a multiple choice poll's ticks, an IRV poll's order.
    // DEVIATION(DV1064): tg's browser forms keep them
    public DmList poll_ballots;

    private static string html_skeleton(string title, string body)
        => Dm.text("<!DOCTYPE html><html><head><meta http-equiv='Content-Type' content='text/html; charset=UTF-8'><meta http-equiv='X-UA-Compatible' content='IE=edge'><title>[]</title></head><body>[]</body></html>", title, body);

    private string poll_link(string keys) => Dm.text("byond://?src=[];[]", REF(this), keys);

    // a poll the player may see: saved, and for an admin only poll an admin's
    private bool poll_listed(datum_poll_question poll)
        => Dm.truthy(poll.poll_id) && !(Dm.truthy(poll.admin_only) && client?.holder == null) && !Dm.truthy(poll.future_poll);

    private datum_poll_question poll_listed_ref(object reference)
        => Dm.locate_ref(reference) is datum_poll_question poll && Dm.@in(poll, GLOB.polls) && poll_listed(poll) ? poll : null;

    /// Shows a list of currently running polls a player can vote/has voted on
    // tg: code/modules/mob/dead/new_player/poll.dm:12
    public virtual void handle_player_polling()
    {
        if (client == null)
            return;
        DmList output = Dm.list("<div align='center'><B>Player polls</B><hr><table>");
        string rs = Dm.str(REF(this));
        foreach (datum_poll_question poll in Dm.each_cast<datum_poll_question>(GLOB.polls))
        {
            if (!poll_listed(poll))
                continue;
            output.Add(Dm.text("<tr bgcolor='#e2e2e2'><td><a href='byond://?src=[];viewpoll=[]'><b>[]</b></a></td></tr>", rs, REF(poll), poll.question));
        }
        output.Add("</table>");
        ClientSeam.Browse(this, html_skeleton("Player polls", output.Join("")), "window=playerpolllist;size=500x300"); // src << browse(HTML_SKELETON(...), ...)
    }

    /// Redirects a player to the correct poll window based on poll type.
    // tg: code/modules/mob/dead/new_player/poll.dm:28
    public virtual void poll_player(datum_poll_question poll = null)
    {
        if (poll == null)
            return;
        if (admin_sql() == null)
        {
            to_chat(this, span_danger("Failed to establish database connection."));
            return;
        }
        if (!poll_listed(poll))
            return;
        switch (Dm.str(poll.poll_type))
        {
            case POLLTYPE_OPTION:
                poll_player_option(poll);
                break;
            case POLLTYPE_TEXT:
                poll_player_text(poll);
                break;
            case POLLTYPE_RATING:
                poll_player_rating(poll);
                break;
            case POLLTYPE_MULTI:
                poll_player_multi(poll);
                break;
            case POLLTYPE_IRV:
                poll_player_irv(poll);
                break;
        }
    }

    private string poll_header(datum_poll_question poll, string runs)
    {
        DmList output = Dm.list(Dm.text("<div align='center'><B>Player poll</B><hr><b>Question: []</b><br>", poll.question));
        if (Dm.truthy(poll.subtitle))
            output.Add(Dm.text("[]<br>", poll.subtitle));
        output.Add(runs);
        return output.Join("");
    }

    private string poll_runs(datum_poll_question poll, string what = "Poll runs")
    {
        string text = Dm.text("<font size='2'>[] from <b>[]</b> until <b>[]</b></font><br>", what, poll.start_datetime, poll.end_datetime);
        if (Dm.truthy(poll.allow_revoting))
            text += "<font size='2'>Revoting is enabled.</font>";
        return text;
    }

    // the ballot of a poll: made when it is first asked for
    private DmList poll_ballot(datum_poll_question poll)
    {
        poll_ballots ??= Dm.list();
        if (poll_ballots[REF(poll)] is not DmList ballot)
        {
            if (Dm.num(length(poll_ballots)) >= 100)
                poll_ballots = Dm.list();
            ballot = Dm.list();
            poll_ballots[REF(poll)] = ballot;
        }
        return ballot;
    }

    private void poll_show(string title, string body, string size)
        => ClientSeam.Browse(this, html_skeleton(title, body), Dm.text("window=playerpoll;size=[]", size));

    /// Shows voting window for an option type poll, listing its options and relevant details.
    /// If already voted on, the option a player voted for is pre-selected.
    // tg: code/modules/mob/dead/new_player/poll.dm:53
    public virtual void poll_player_option(datum_poll_question poll)
    {
        List<PollVoteRow> votes = admin_sql().PollVotes((long)Dm.num(poll.poll_id), ckey);
        if (votes == null)
            return;
        long voted_option_id = votes.Count > 0 ? votes[0].OptionId : 0;
        DmList output = Dm.list(poll_header(poll, poll_runs(poll)));
        bool can_vote = voted_option_id == 0 || Dm.truthy(poll.allow_revoting);
        output.Add("<table><tr><td>");
        foreach (datum_poll_option option in Dm.each_cast<datum_poll_option>(poll.options))
        {
            // a radio button: with a link to vote for it while the vote may be given or changed
            string mark = voted_option_id != 0 && Dm.eq(voted_option_id, option.option_id) ? "(x) " : "( ) ";
            if (can_vote)
                output.Add(Dm.text("<a href='[]'>[][]</a><br>", poll_link(Dm.text("votepollref=[];voteoptionref=[]", REF(poll), REF(option))), mark, option.text));
            else
                output.Add(Dm.text("[][]<br>", mark, option.text));
        }
        output.Add("</table></div>");
        poll_show("Player poll", output.Join(""), "500x250");
    }

    /// Shows voting window for a text response type poll, listing its relevant details.
    /// If already responded to, the saved response of a player is shown.
    // tg: code/modules/mob/dead/new_player/poll.dm:88
    public virtual void poll_player_text(datum_poll_question poll)
    {
        string reply_text = admin_sql().PollTextReply((long)Dm.num(poll.poll_id), ckey) ?? "";
        DmList output = Dm.list(poll_header(poll, poll_runs(poll, "Feedback gathering runs")));
        if (reply_text.Length == 0 || Dm.truthy(poll.allow_revoting))
            output.Add(Dm.text("<font size='2'>Please provide feedback below. You can use any letters of the English alphabet, numbers and the symbols: . , ! ? : ; -</font><br>[]<p><a href='[]'>Write a reply</a>",
                reply_text, poll_link(Dm.text("pollreply=[]", REF(poll)))));
        else
            output.Add(reply_text);
        output.Add("</div>");
        poll_show("Player poll", output.Join(""), "500x500");
    }

    /// Shows voting window for a rating type poll, listing its options and relevant details.
    /// If already voted on, the options a player voted for are pre-selected.
    // tg: code/modules/mob/dead/new_player/poll.dm:127
    public virtual void poll_player_rating(datum_poll_question poll)
    {
        List<PollVoteRow> votes = admin_sql().PollVotes((long)Dm.num(poll.poll_id), ckey);
        if (votes == null)
            return;
        DmList voted_ratings = Dm.list();
        foreach (PollVoteRow vote in votes)
            voted_ratings[vote.OptionId.ToString(CultureInfo.InvariantCulture)] = vote.Rating == null ? null : (float)vote.Rating.Value;
        bool can_vote = votes.Count == 0 || Dm.truthy(poll.allow_revoting);
        DmList ballot = poll_ballot(poll);
        DmList output = Dm.list(poll_header(poll, poll_runs(poll)));
        foreach (datum_poll_option option in Dm.each_cast<datum_poll_option>(poll.options))
        {
            long min = (long)Dm.num(option.min_val);
            long max = (long)Dm.num(option.max_val);
            long mid_val = (long)Math.Floor((max + min) / 2.0);
            object voted = voted_ratings[Dm.str(option.option_id)];
            object chosen = can_vote && Dm.@in(REF(option), ballot) ? ballot[REF(option)] : voted;
            output.Add(Dm.text("<br>[]: ", option.text));
            long shown = 0;
            for (long rating = min; rating <= max && shown < POLL_RATING_CHOICES; rating++, shown++)
            {
                string label = Dm.str(rating);
                if (Dm.truthy(option.desc_min) && rating == min)
                    label += Dm.text(" ([])", option.desc_min);
                else if (Dm.truthy(option.desc_mid) && rating == mid_val)
                    label += Dm.text(" ([])", option.desc_mid);
                else if (Dm.truthy(option.desc_max) && rating == max)
                    label += Dm.text(" ([])", option.desc_max);
                string selected = chosen != null && Dm.num(chosen) == rating ? "(x) " : "( ) ";
                if (can_vote)
                    output.Add(Dm.text("<a href='[]'>[][]</a> ", poll_link(Dm.text("pollrate=[];rateopt=[];rating=[]", REF(poll), REF(option), rating)), selected, label));
                else
                    output.Add(Dm.text("[][] ", selected, label));
            }
        }
        if (can_vote)
            output.Add(Dm.text("<p><a href='[]'>Submit</a>", poll_link(Dm.text("pollsubmit=[]", REF(poll)))));
        output.Add("</div>");
        poll_show("Player poll", output.Join(""), "500x500");
    }

    /// Shows voting window for a multiple choice type poll, listing its options and relevant details.
    /// If already voted on, the options a player voted for are pre-selected.
    // tg: code/modules/mob/dead/new_player/poll.dm:178
    public virtual void poll_player_multi(datum_poll_question poll)
    {
        List<PollVoteRow> votes = admin_sql().PollVotes((long)Dm.num(poll.poll_id), ckey);
        if (votes == null)
            return;
        bool can_vote = votes.Count == 0 || Dm.truthy(poll.allow_revoting);
        DmList ballot = poll_ballot(poll);
        DmList output = Dm.list(poll_header(poll, Dm.text("You can select up to [] options. If you select more, the first [] will be saved.<br>[]", poll.options_allowed, poll.options_allowed, poll_runs(poll))));
        output.Add("<table><tr><td>");
        foreach (datum_poll_option option in Dm.each_cast<datum_poll_option>(poll.options))
        {
            bool voted_for = votes.Any(v => Dm.eq(v.OptionId, option.option_id));
            bool ticked = !can_vote ? voted_for : Dm.@in(REF(option), ballot) ? Dm.truthy(ballot[REF(option)]) : voted_for;
            string box = ticked ? "[x] " : "[ ] ";
            if (can_vote)
                output.Add(Dm.text("<a href='[]'>[][]</a><br>", poll_link(Dm.text("pollmulti=[];multiopt=[]", REF(poll), REF(option))), box, option.text));
            else
                output.Add(Dm.text("[][]<br>", box, option.text));
        }
        output.Add("</table>");
        if (can_vote)
            output.Add(Dm.text("<p><a href='[]'>Vote</a>", poll_link(Dm.text("pollsubmit=[]", REF(poll)))));
        output.Add("</div>");
        poll_show("Player poll", output.Join(""), "500x300");
    }

    /// Shows voting window for an IRV type poll, listing its options and relevant details.
    /// If already voted on, the options are sorted how a player voted for them, otherwise they are randomly shuffled.
    // tg: code/modules/mob/dead/new_player/poll.dm:225
    public virtual void poll_player_irv(datum_poll_question poll)
    {
        List<PollVoteRow> votes = admin_sql().PollVotes((long)Dm.num(poll.poll_id), ckey);
        if (votes == null)
            return;
        bool can_vote = votes.Count == 0 || Dm.truthy(poll.allow_revoting);
        DmList ballot = poll_ballot(poll);
        DmList prepared_options = Dm.list();
        if (can_vote && Dm.truthy(length(ballot)))
        {
            // the order under way
            foreach (object reference in Dm.each(ballot))
                if (Dm.locate_ref(reference) is datum_poll_option under_way && Dm.@in(under_way, poll.options))
                    prepared_options.Add(under_way);
        }
        else
        {
            //if they've already voted we use the order they voted in plus a shuffle of any options they haven't voted for, if any
            if (votes.Count > 0)
            {
                DmList option_copy = poll.options.Copy();
                foreach (PollVoteRow vote in votes)
                {
                    foreach (datum_poll_option option in Dm.each_cast<datum_poll_option>(option_copy.Copy()))
                    {
                        if (Dm.eq(option.option_id, vote.OptionId))
                        {
                            prepared_options.Add(option);
                            Dm.remove(ref option_copy, option);
                        }
                    }
                }
                foreach (datum_poll_option option in Dm.each_cast<datum_poll_option>(shuffle(option_copy)))
                    prepared_options.Add(option);
            }
            //otherwise just shuffle the options
            else
                prepared_options = shuffle(poll.options) as DmList ?? Dm.list();
            if (can_vote)
            {
                ballot.Cut();
                foreach (datum_poll_option option in Dm.each_cast<datum_poll_option>(prepared_options))
                    ballot.Add(Dm.str(REF(option)));
            }
        }
        DmList output = Dm.list(poll_header(poll, poll_runs(poll)));
        output.Add("Please sort the options in the order of <b>most preferred</b> to <b>least preferred</b><br></div>");
        output.Add("<div id='ballot' class='center'><b><center>Most Preferred</center></b><ol id='sortable' class='rankings' style='padding:0px'>");
        foreach (datum_poll_option option in Dm.each_cast<datum_poll_option>(prepared_options))
        {
            output.Add(Dm.text("<li optionref='[]' class='ranking'> []", REF(option), option.text));
            if (can_vote)
                output.Add(Dm.text(" <a href='[]'>[up]</a> <a href='[]'>[down]</a>",
                    poll_link(Dm.text("pollirv=[];irvopt=[];irvdir=up", REF(poll), REF(option))), poll_link(Dm.text("pollirv=[];irvopt=[];irvdir=down", REF(poll), REF(option)))));
            output.Add("</li>\n");
        }
        output.Add("</ol><b><center>Least Preferred</center></b><br>");
        if (can_vote)
            output.Add(Dm.text("<p><a href='[]'>Vote</a>", poll_link(Dm.text("pollsubmit=[]", REF(poll)))));
        output.Add("</div>");
        poll_show("Player poll", output.Join(""), "500x500");
    }

    /// Runs some poll validation before a vote is processed.
    /// Checks a player is who they claim to be and that a poll is actually still running.
    /// Also loads the vote_id to pass onto single-option and text polls.
    /// Increments the vote count when successful.
    // tg: code/modules/mob/dead/new_player/poll.dm:303
    public virtual void vote_on_poll_handler(datum_poll_question poll = null, DmList href_list = null)
    {
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(this, span_danger("Failed to establish database connection."));
            return;
        }
        if (poll == null || href_list == null || client == null)
            return;
        if (Dm.truthy(IsAdminAdvancedProcCall()))
        {
            usr.log_message(Dm.text("attempted to rig the vote by voting as [].", key), LOG_ADMIN);
            message_admins(Dm.text("[] attempted to rig the vote by voting as [].", key_name_admin(usr), key));
            to_chat(usr, span_danger(Dm.text("You don't seem to be [].", key)));
            to_chat(this, span_danger("Something went horribly wrong processing your vote. Please contact an administrator, they should have gotten a message about this."));
            return;
        }
        string admin_rank;
        if (client.holder != null)
            admin_rank = Dm.str(client.holder.rank_names());
        else
        {
            if (Dm.truthy(poll.admin_only))
                return;
            admin_rank = "Player";
        }
        bool text = Dm.eq(poll.poll_type, POLLTYPE_TEXT);
        if (!Dm.truthy(poll.poll_id))
        {
            to_chat(usr, span_danger("Selected poll is not open."));
            return;
        }
        long sql_poll_id = (long)Dm.num(poll.poll_id);
        PollVoteState state = sql.ValidatePollVote(sql_poll_id, Dm.str(ckey), text);
        if (state == null)
            return;
        //triple state return: no row returned if poll isn't running, null if no vote found, otherwise returns the vote id
        long? vote_id = state.VoteId; //only used for option and text polls to save needing another query
        if (state.Open)
        {
            if (vote_id != null && !Dm.truthy(poll.allow_revoting))
            {
                to_chat(usr, span_danger("Poll revoting is disabled and you've already replied to this poll."));
                return;
            }
        }
        else
        {
            to_chat(usr, span_danger("Selected poll is not open."));
            return;
        }
        bool vote_success = false;
        switch (Dm.str(poll.poll_type))
        {
            case POLLTYPE_OPTION:
                vote_success = vote_on_poll_option(poll, href_list, admin_rank, sql_poll_id, vote_id);
                break;
            case POLLTYPE_TEXT:
                vote_success = vote_on_poll_text(href_list, admin_rank, sql_poll_id, vote_id);
                break;
            case POLLTYPE_RATING:
                vote_success = vote_on_poll_rating(poll, href_list, admin_rank, sql_poll_id);
                break;
            case POLLTYPE_MULTI:
                vote_success = vote_on_poll_multi(poll, href_list, admin_rank, sql_poll_id);
                break;
            case POLLTYPE_IRV:
                vote_success = vote_on_poll_irv(poll, href_list, admin_rank, sql_poll_id);
                break;
        }
        if (vote_success)
        {
            if (vote_id == null)
                poll.poll_votes = Dm.num(poll.poll_votes) + 1;
            if (poll_ballots != null)
                Dm.remove(ref poll_ballots, REF(poll)); // the ballot is cast
            to_chat(usr, span_notice("Vote successful."));
        }
    }

    // the option a vote names: one of the poll's
    private static datum_poll_option poll_option_voted(datum_poll_question poll, object reference)
        => Dm.locate_ref(reference) is datum_poll_option option && Dm.@in(option, poll.options) && Dm.truthy(option.option_id) ? option : null;

    // a write the database refused is told to the player (tg's vote just fails)
    private bool poll_saved(bool saved)
    {
        if (!saved)
            to_chat(this, span_danger("Your vote could not be saved."));
        return saved;
    }

    private string client_address() => client?.address == null ? null : Dm.str(client.address);

    /// Processes vote form data and saves results to the database for an option type poll.
    // tg: code/modules/mob/dead/new_player/poll.dm:366
    public virtual bool vote_on_poll_option(datum_poll_question poll, DmList href_list, object admin_rank, object sql_poll_id, long? vote_id)
    {
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(this, span_danger("Failed to establish database connection."));
            return false;
        }
        if (Dm.truthy(IsAdminAdvancedProcCall()))
            return false;
        datum_poll_option option = poll_option_voted(poll, href_list["voteoptionref"]);
        if (option == null)
        {
            to_chat(this, span_danger("No option was selected."));
            return false;
        }
        return poll_saved(sql.SavePollVotes(new[] { new PollVoteSave(vote_id, (long)Dm.num(sql_poll_id), (long)Dm.num(option.option_id), Dm.str(ckey), client_address(), Dm.str(admin_rank), null) }));
    }

    /// Processes response form data and saves results to the database for a text response type poll.
    // tg: code/modules/mob/dead/new_player/poll.dm:396
    public virtual bool vote_on_poll_text(DmList href_list, object admin_rank, object sql_poll_id, long? vote_id)
    {
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(this, span_danger("Failed to establish database connection."));
            return false;
        }
        if (Dm.truthy(IsAdminAdvancedProcCall()))
            return false;
        // a reply is encoded here whatever its way in (a forged Topic or the prompt), so every stored reply is shown as it was typed
        object reply_text = href_list["replytext"] == null ? null : html_encode(Dm.str(href_list["replytext"]));
        if (!Dm.truthy(reply_text) || Dm.num(length(reply_text)) > POLL_REPLY_MAX)
        {
            to_chat(this, span_danger("The text you entered was blank or too long. Please correct the text and submit again."));
            return false;
        }
        return poll_saved(sql.SavePollReply(vote_id, (long)Dm.num(sql_poll_id), Dm.str(ckey), client_address(), Dm.str(reply_text), Dm.str(admin_rank)));
    }

    // the keys of a ballot's form after src and votepollref (tg's href_list.Cut(1,3))
    private static IEnumerable<object> poll_form_keys(DmList href_list)
    {
        foreach (object key in Dm.each(href_list))
            if (!Dm.eq(key, "src") && !Dm.eq(key, "votepollref"))
                yield return key;
    }

    /// Processes vote form data and saves results to the database for a rating type poll.
    // tg: code/modules/mob/dead/new_player/poll.dm:423
    public virtual bool vote_on_poll_rating(datum_poll_question poll, DmList href_list, object admin_rank, object sql_poll_id)
    {
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(this, span_danger("Failed to establish database connection."));
            return false;
        }
        if (Dm.truthy(IsAdminAdvancedProcCall()))
            return false;
        long poll_id = (long)Dm.num(sql_poll_id);
        List<PollVoteRow> existing = sql.PollVotes(poll_id, Dm.str(ckey));
        if (existing == null)
            return false;
        var votes = new Dictionary<long, long>();
        foreach (PollVoteRow vote in existing)
            votes[vote.OptionId] = vote.Id;

        var sql_votes = new List<PollVoteSave>();
        foreach (object h in poll_form_keys(href_list))
        {
            datum_poll_option option = poll_option_voted(poll, h);
            if (option == null)
                continue;
            object rating = text2num(href_list[h]);
            // DEVIATION(DV1064): a rating outside the option's range is not recorded
            if (rating == null || !(Dm.num(rating) >= Dm.num(option.min_val) && Dm.num(rating) <= Dm.num(option.max_val)))
                continue;
            long option_id = (long)Dm.num(option.option_id);
            sql_votes.Add(new PollVoteSave(votes.TryGetValue(option_id, out long vote_id) ? vote_id : null, poll_id, option_id, Dm.str(ckey), client_address(), Dm.str(admin_rank), (long)Dm.num(rating)));
        }
        if (sql_votes.Count == 0)
        {
            to_chat(this, span_danger("No ratings were selected."));
            return false;
        }
        return poll_saved(sql.SavePollVotes(sql_votes));
    }

    /// Processes vote form data and saves results to the database for a multiple choice type poll.
    // tg: code/modules/mob/dead/new_player/poll.dm:469
    public virtual bool vote_on_poll_multi(datum_poll_question poll, DmList href_list, object admin_rank, object sql_poll_id)
    {
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(this, span_danger("Failed to establish database connection."));
            return false;
        }
        if (Dm.truthy(IsAdminAdvancedProcCall()))
            return false;
        var keys = poll_form_keys(href_list).ToList();
        if (keys.Count == 0)
        {
            to_chat(this, span_danger("No options were selected."));
            return false; // DEVIATION(DV1064): tg goes on and runs into its own form's first two keys
        }
        long poll_id = (long)Dm.num(sql_poll_id);
        var sql_votes = new List<PollVoteSave>();
        float vote_count = 0;
        var chosen = new HashSet<long>();
        foreach (object h in keys)
        {
            if (Dm.truthy(poll.options_allowed) && vote_count == Dm.num(poll.options_allowed))
            {
                to_chat(this, span_danger(Dm.text("Allowed option count exceeded, only the first [] selected options have been saved.", poll.options_allowed)));
                break;
            }
            datum_poll_option option = poll_option_voted(poll, h);
            if (option == null || !chosen.Add((long)Dm.num(option.option_id)))
                continue;
            vote_count++;
            sql_votes.Add(new PollVoteSave(null, poll_id, (long)Dm.num(option.option_id), Dm.str(ckey), client_address(), Dm.str(admin_rank), null));
        }
        if (sql_votes.Count == 0)
        {
            to_chat(this, span_danger("No options were selected."));
            return false;
        }
        /*with revoting and poll editing possible there can be an edge case where a poll is changed to allow less multiple choice options than a user has already voted on
        rather than trying to calculate which options should be updated and which deleted, we just delete all of a user's votes and re-insert as needed*/
        if (!poll_saved(sql.DeletePlayerPollVotes(poll_id, Dm.str(ckey))))
            return false;
        return poll_saved(sql.SavePollVotes(sql_votes));
    }

    /// Processes vote form data and saves results to the database for an IRV type poll.
    // tg: code/modules/mob/dead/new_player/poll.dm:520
    public virtual bool vote_on_poll_irv(datum_poll_question poll, DmList href_list, object admin_rank, object sql_poll_id)
    {
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(this, span_danger("Failed to establish database connection."));
            return false;
        }
        if (Dm.truthy(IsAdminAdvancedProcCall()))
            return false;
        DmList votelist = splittext(Dm.str(href_list["IRVdata"]), ",");
        if (!Dm.truthy(length(votelist)))
        {
            to_chat(this, span_danger("No ordering data found. Please try again or contact an administrator."));
            return false;
        }

        long poll_id = (long)Dm.num(sql_poll_id);
        var sql_votes = new List<PollVoteSave>();
        DmList option_copy = poll.options.Copy();
        foreach (object o in Dm.each(votelist))
        {
            // DEVIATION(DV1064): an option is ranked once, and a ballot has no more places than the poll has options
            datum_poll_option option = Dm.locate_ref(o) as datum_poll_option;
            if (option == null || !Dm.@in(option, option_copy) || !Dm.truthy(option.option_id))
            {
                to_chat(this, span_warning("invalid votes were trimmed from your ballot, please revote ."));
                continue;
            }
            Dm.remove(ref option_copy, option);
            sql_votes.Add(new PollVoteSave(null, poll_id, (long)Dm.num(option.option_id), Dm.str(ckey), client_address(), Dm.str(admin_rank), null));
        }
        if (sql_votes.Count == 0)
            return false;
        //IRV results are calculated based on id order, we delete all of a user's votes to avoid potential errors caused by revoting and option editing
        if (!poll_saved(sql.DeletePlayerPollVotes(poll_id, Dm.str(ckey))))
            return false;
        return poll_saved(sql.SavePollVotes(sql_votes));
    }

    /// The poll links of the lobby mob's Topic: the list's, a page's and the links that stand for the forms' fields.
    // tg: code/modules/mob/dead/new_player/new_player.dm:57
    public virtual async DmTask poll_topic(DmList href_list)
    {
        if (Dm.truthy(href_list["viewpoll"]))
        {
            poll_player(poll_listed_ref(href_list["viewpoll"]));
            return;
        }
        if (Dm.truthy(href_list["votepollref"]))
        {
            vote_on_poll_handler(poll_listed_ref(href_list["votepollref"]), href_list);
            return;
        }
        if (Dm.truthy(href_list["pollreply"]))
        {
            datum_poll_question poll = poll_listed_ref(href_list["pollreply"]);
            if (poll == null || !Dm.eq(poll.poll_type, POLLTYPE_TEXT))
                return;
            object reply = await tgui_input_text(this, "Your reply:", Dm.text("Poll: []", poll.question), null, POLL_REPLY_MAX, TRUE, encode: FALSE);
            if (!Dm.truthy(reply) || client == null || !Dm.@in(poll, GLOB.polls))
                return;
            vote_on_poll_handler(poll, Dm.list(Dm.kv("src", REF(this)), Dm.kv("votepollref", REF(poll)), Dm.kv("replytext", reply)));
            poll_player(poll);
            return;
        }
        if (Dm.truthy(href_list["pollrate"]))
        {
            datum_poll_question poll = poll_listed_ref(href_list["pollrate"]);
            datum_poll_option option = poll == null || !Dm.eq(poll.poll_type, POLLTYPE_RATING) ? null : poll_option_voted(poll, href_list["rateopt"]);
            object rating = text2num(href_list["rating"]);
            if (option == null || rating == null || !(Dm.num(rating) >= Dm.num(option.min_val) && Dm.num(rating) <= Dm.num(option.max_val)))
                return;
            poll_ballot(poll)[REF(option)] = rating;
            poll_player(poll);
            return;
        }
        if (Dm.truthy(href_list["pollmulti"]))
        {
            datum_poll_question poll = poll_listed_ref(href_list["pollmulti"]);
            datum_poll_option option = poll == null || !Dm.eq(poll.poll_type, POLLTYPE_MULTI) ? null : poll_option_voted(poll, href_list["multiopt"]);
            if (option == null)
                return;
            DmList ballot = poll_ballot(poll);
            if (!Dm.@in("init", ballot))
            {
                ballot["init"] = TRUE;
                // the first time the ticks are the player's own vote
                foreach (PollVoteRow vote in admin_sql().PollVotes((long)Dm.num(poll.poll_id), Dm.str(ckey)) ?? new List<PollVoteRow>())
                    foreach (datum_poll_option other in Dm.each_cast<datum_poll_option>(poll.options))
                        if (Dm.eq(other.option_id, vote.OptionId))
                            ballot[REF(other)] = TRUE;
            }
            ballot[REF(option)] = Dm.truthy(ballot[REF(option)]) ? FALSE : TRUE;
            poll_player(poll);
            return;
        }
        if (Dm.truthy(href_list["pollirv"]))
        {
            datum_poll_question poll = poll_listed_ref(href_list["pollirv"]);
            datum_poll_option option = poll == null || !Dm.eq(poll.poll_type, POLLTYPE_IRV) ? null : poll_option_voted(poll, href_list["irvopt"]);
            if (option == null)
                return;
            DmList ballot = poll_ballot(poll);
            float at = 0;
            float index = 0;
            foreach (object reference in Dm.each(ballot))
            {
                index++;
                if (Dm.eq(reference, REF(option)))
                    at = index;
            }
            if (at == 0)
                return;
            float to = Dm.eq(href_list["irvdir"], "up") ? at - 1 : at + 1;
            if (to < 1 || to > Dm.num(length(ballot)))
                return;
            DmList order = Dm.list();
            foreach (object reference in Dm.each(ballot))
                order.Add(reference);
            object swapped = order[to];
            order[to] = order[at];
            order[at] = swapped;
            ballot.Cut();
            foreach (object reference in Dm.each(order))
                ballot.Add(reference);
            poll_player(poll);
            return;
        }
        if (Dm.truthy(href_list["pollsubmit"]))
        {
            datum_poll_question poll = poll_listed_ref(href_list["pollsubmit"]);
            if (poll == null)
                return;
            DmList ballot = poll_ballot(poll);
            DmList sent = Dm.list(Dm.kv("src", REF(this)), Dm.kv("votepollref", REF(poll)));
            switch (Dm.str(poll.poll_type))
            {
                case POLLTYPE_RATING:
                    foreach (datum_poll_option option in Dm.each_cast<datum_poll_option>(poll.options))
                        if (Dm.@in(REF(option), ballot))
                            sent[REF(option)] = ballot[REF(option)];
                    break;
                case POLLTYPE_MULTI:
                    foreach (datum_poll_option option in Dm.each_cast<datum_poll_option>(poll.options))
                        if (Dm.truthy(ballot[REF(option)]))
                            sent[REF(option)] = option.option_id;
                    break;
                case POLLTYPE_IRV:
                    sent["IRVdata"] = ballot.Join(",");
                    break;
                default:
                    return;
            }
            vote_on_poll_handler(poll, sent);
            poll_player(poll);
        }
        await DmTask.CompletedTask;
    }

    /// Whether a Topic's keys are the polls'.
    public static bool is_poll_href(DmList href_list)
    {
        foreach (string key in new[] { "viewpoll", "votepollref", "pollreply", "pollrate", "pollmulti", "pollirv", "pollsubmit" })
            if (Dm.truthy(href_list[key]))
                return true;
        return false;
    }
}
