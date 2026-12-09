// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/poll_management.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Collections.Immutable;
using System.Globalization;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the poll datums, the poll list and management panels, the option panel, the saving and deleting of polls and their options,
// and load_poll_data, over the poll tables of the host's database (AdminSqlSeam, rules 13). tg's panels are HTML forms; the port's browse()
// pages carry links only, so each form field is a link that asks for its value (a prompt, a toggle or one of a few choices) and the Submit
// link hands tg's own parse procs the href_list the form would have sent (DEVIATION(DV1064)). What an admin types is html-encoded by the
// prompt, stored so and shown as it is; the rights are checked at every link and again after every prompt. Where a list of the datums is
// searched by a client's text (locate), the datum must be in the list. A poll that is not saved is not offered to the players.

public partial class datum_controller_global_vars
{
    // tg: code/modules/mob/dead/new_player/poll.dm:2  GLOBAL_LIST_EMPTY(polls)  ///All currently running polls held as datums
    public DmList polls;

    // tg: code/modules/mob/dead/new_player/poll.dm:2  (GLOBAL_MANAGED(polls, list()), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalpolls()
    {
        polls = Dm.list();
        Dm.append(ref gvars_datum_init_order, "polls");
        gvars_datum_protected_varlist["polls"] = TRUE; // GLOBAL_PROTECT(polls)
    }

    // tg: code/modules/mob/dead/new_player/poll.dm:6  GLOBAL_LIST_EMPTY(poll_options)  ///All poll option datums of running polls
    public DmList poll_options;

    // tg: code/modules/mob/dead/new_player/poll.dm:6
    public virtual void InitGlobalpoll_options()
    {
        poll_options = Dm.list();
        Dm.append(ref gvars_datum_init_order, "poll_options");
        gvars_datum_protected_varlist["poll_options"] = TRUE; // GLOBAL_PROTECT(poll_options)
    }
}

/// Datum which holds details of a running poll loaded from the database and supplementary info.
// tg: code/modules/admin/poll_management.dm:7
[DmPath("/datum/poll_question")]
public partial class datum_poll_question : datum
{
    /// Reference list of the options for this poll, not used by text response polls.
    public DmList options;
    /// Table id of this poll, will be null until poll has been created.
    public object poll_id;
    /// The type of poll to be created, must be POLLTYPE_OPTION, POLLTYPE_TEXT, POLLTYPE_RATING, POLLTYPE_MULTI or POLLTYPE_IRV.
    public object poll_type;
    /// Count of how many players have voted or responded to this poll.
    public object poll_votes;
    /// Ckey of the poll's original author
    public object created_by;
    /// Date and time the poll opens, timestamp format is YYYY-MM-DD HH:MM:SS.
    public object start_datetime;
    /// Date and time the poll will run until, timestamp format is YYYY-MM-DD HH:MM:SS.
    public object end_datetime;
    /// The title text of the poll, shows up on the list of polls.
    public object question;
    /// Supplementary text displayed only when responding to a poll.
    public object subtitle;
    /// Hides the poll from any client without a holder datum.
    public object admin_only;
    /// The number of responses allowed in a multiple-choice poll, more can be selected but won't be recorded.
    public object options_allowed;
    /// Hint for statbus, not used by the game; Stops the results of a poll from being displayed until the end_datetime is reached.
    public object dont_show;
    /// Allows a player to change their vote to a poll they've already voted on, off by default.
    public object allow_revoting;
    /// Indicates if a poll has been submitted or loaded from the DB so the management panel will open with edit functions.
    public float edit_ready = 0;
    /// Holds duration data when creating or editing a poll and refreshing the poll creation window.
    public object duration;
    /// Holds interval data when creating or editing a poll and refreshing the poll creation window.
    public object interval;
    /// Indicates a poll is set to not start in the future, still visible for editing but not voting on.
    public object future_poll;

    // tg: code/modules/admin/poll_management.dm:9
    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        options = Dm.list();
    }

    // tg: code/modules/admin/poll_management.dm:324  New(id, polltype, starttime, endtime, question, subtitle, adminonly, multiplechoiceoptions, dontshow, allow_revoting, vote_count, creator, future, dbload = FALSE)
    public override async DmTask New(params object[] __extra)
    {
        object A(int i) => i < __extra.Length ? __extra[i] : null;
        poll_id = text2num(A(0));
        poll_type = A(1);
        start_datetime = A(2);
        end_datetime = A(3);
        question = A(4);
        subtitle = A(5);
        admin_only = text2num(A(6));
        options_allowed = text2num(A(7));
        dont_show = text2num(A(8));
        allow_revoting = text2num(A(9));
        poll_votes = text2num(A(10)) ?? 0f;
        created_by = A(11);
        future_poll = text2num(A(12));
        edit_ready = Dm.truthy(A(13)) ? 1 : 0;
        Dm.append(ref GLOB.polls, this);
        await DmTask.CompletedTask;
    }

    // tg: code/modules/admin/poll_management.dm:341
    public override object Destroy(float? force = null)
    {
        Dm.remove(ref GLOB.polls, this);
        return base.Destroy(force);
    }

    // tg: code/__DEFINES/_protect.dm:10 (a client's proc call reaches no poll)
    public override object CanProcCall(object procname = null) => FALSE;

    /// Sets a poll and its associated data as deleted in the database.
    // tg: code/modules/admin/poll_management.dm:352
    public virtual void delete_poll()
    {
        if (!Dm.truthy(check_rights(R_POLL)))
            return;
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }
        // CALL set_poll_deleted(:poll_id)
        if (!Dm.truthy(poll_id) || !sql.DeletePoll((long)Dm.num(poll_id)))
        {
            if (Dm.truthy(poll_id))
                to_chat(usr, span_danger("A SQL error occurred during this operation, check the server logs."), confidential: TRUE);
            else
                qdel(this); // a poll that was never saved has no rows to mark
            return;
        }
        foreach (datum_poll_option option in Dm.each_cast<datum_poll_option>(options.Copy()))
            qdel(option);
        Dm.remove(ref GLOB.polls, this);
        qdel(this);
    }

    /// Inserts or updates a poll question to the database.
    // tg: code/modules/admin/poll_management.dm:381
    public virtual void save_poll_data(object clear_votes = null)
    {
        if (!Dm.truthy(check_rights(R_POLL)))
            return;
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }
        bool new_poll = !Dm.truthy(poll_id);
        if (!Dm.eq(poll_type, POLLTYPE_MULTI))
            options_allowed = null;
        string admin_ckey = Dm.str(created_by);
        string admin_ip = usr.client.address == null ? null : Dm.str(usr.client.address);

        string kn = Dm.str(key_name(usr));
        string kna = Dm.str(key_name_admin(usr));
        long? saved = sql.SavePoll(new PollSave(Dm.truthy(poll_id) ? (long)Dm.num(poll_id) : null, Dm.str(poll_type), start_datetime == null ? null : Dm.str(start_datetime),
            duration == null ? null : Dm.str(duration), interval == null ? null : Dm.str(interval), Dm.str(question), subtitle == null ? null : Dm.str(subtitle),
            Dm.truthy(admin_only), options_allowed == null ? null : (long)Math.Round(Dm.num(options_allowed)), admin_ckey, admin_ip, Dm.truthy(dont_show), Dm.truthy(allow_revoting)));
        if (saved == null)
        {
            to_chat(usr, span_danger("The poll could not be saved: check its times and the length of its texts."), confidential: TRUE);
            return;
        }
        if (!Dm.truthy(poll_id))
            poll_id = (float)saved.Value;

        PollTimesRow times = sql.PollTimes(saved.Value);
        if (times == null)
            return;
        start_datetime = times.Start;
        end_datetime = times.End;
        future_poll = times.Future ? 1f : 0f;
        if (Dm.truthy(clear_votes))
            clear_poll_votes();
        edit_ready = TRUE;
        string msg = Dm.text("has [] server poll. Question: []", Dm.text("[][]", new_poll ? "created a new" : "edited a", Dm.truthy(admin_only) ? " admin only" : ""), question);
        if (Dm.truthy(admin_only))
            log_admin_private(Dm.text("[] []", kn, msg));
        else
            log_admin(Dm.text("[] []", kn, msg));
        message_admins(Dm.text("[] []", kna, msg));
    }

    /// Saves all options of a poll to the database.
    // tg: code/modules/admin/poll_management.dm:446
    public virtual void save_all_options()
    {
        if (admin_sql() == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }
        foreach (datum_poll_option option in Dm.each_cast<datum_poll_option>(options.Copy()))
            option.save_option();
    }

    /// Deletes all votes or text replies for this poll, depending on its type.
    // tg: code/modules/admin/poll_management.dm:458
    public virtual void clear_poll_votes()
    {
        if (!Dm.truthy(check_rights(R_POLL)))
            return;
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }
        if (!Dm.truthy(poll_id) || !sql.ClearPollVotes((long)Dm.num(poll_id), Dm.eq(poll_type, POLLTYPE_TEXT)))
            return;
        poll_votes = 0f;
        to_chat(usr, span_danger(Dm.text("Poll [] cleared.", Dm.eq(poll_type, POLLTYPE_TEXT) ? "responses" : "votes")), confidential: TRUE);
    }
}

/// Datum which holds details of a poll option loaded from the database.
// tg: code/modules/admin/poll_management.dm:49
[DmPath("/datum/poll_option")]
public partial class datum_poll_option : datum
{
    /// Reference to the poll this option belongs to
    public datum_poll_question parent_poll;
    /// Table id of this option, will be null until poll has been created.
    public object option_id;
    /// Description/name of this option
    public object text;
    /// For rating polls, the minimum selectable value allowed; Supported value range is -2147483648 to 2147483647
    public object min_val;
    /// For rating polls, the maximum selectable value allowed; Supported value range is -2147483648 to 2147483647
    public object max_val;
    /// Optional for rating polls, description shown next to the minimum value
    public object desc_min = "";
    /// Optional for rating polls, description shown next to the rounded whole middle value
    public object desc_mid = "";
    /// Optional for rating polls, description shown next to the maximum value
    public object desc_max = "";
    /// Hint for statbus, not used by the game; If this option should be included by default when calculating the resulting percentages of all options for this poll
    public object default_percentage_calc;

    // tg: code/modules/admin/poll_management.dm:614  New(id, text, minval, maxval, descmin, descmid, descmax, default_percentage_calc)
    public override async DmTask New(params object[] __extra)
    {
        object A(int i) => i < __extra.Length ? __extra[i] : null;
        option_id = text2num(A(0));
        text = A(1);
        min_val = text2num(A(2));
        max_val = text2num(A(3));
        desc_min = A(4);
        desc_mid = A(5);
        desc_max = A(6);
        default_percentage_calc = text2num(A(7));
        Dm.append(ref GLOB.poll_options, this);
        await DmTask.CompletedTask;
    }

    // tg: code/modules/admin/poll_management.dm:625
    public override object Destroy(float? force = null)
    {
        if (parent_poll != null)
            Dm.remove(ref parent_poll.options, this);
        parent_poll = null;
        Dm.remove(ref GLOB.poll_options, this);
        return base.Destroy(force);
    }

    // tg: code/__DEFINES/_protect.dm:10
    public override object CanProcCall(object procname = null) => FALSE;

    /// Inserts or updates a poll option to the database.
    // tg: code/modules/admin/poll_management.dm:638
    public virtual void save_option()
    {
        if (!Dm.truthy(check_rights(R_POLL)))
            return;
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }
        if (parent_poll == null || !Dm.truthy(parent_poll.poll_id))
            return;
        bool rating = Dm.eq(parent_poll.poll_type, POLLTYPE_RATING);
        long? saved = sql.SavePollOption(new PollOptionSave(Dm.truthy(option_id) ? (long)Dm.num(option_id) : null, (long)Dm.num(parent_poll.poll_id), Dm.str(text),
            Dm.truthy(default_percentage_calc), rating, min_val == null ? null : (long)Dm.num(min_val), max_val == null ? null : (long)Dm.num(max_val),
            desc_min == null ? null : Dm.str(desc_min), desc_mid == null ? null : Dm.str(desc_mid), desc_max == null ? null : Dm.str(desc_max)));
        if (saved == null)
        {
            to_chat(usr, span_danger("The option could not be saved: check the length of its texts."), confidential: TRUE);
            return;
        }
        if (!Dm.truthy(option_id))
            option_id = (float)saved.Value;
    }

    /// Sets a poll option and its votes as deleted in the database then deletes its datum.
    // tg: code/modules/admin/poll_management.dm:672
    public virtual object delete_option()
    {
        if (!Dm.truthy(check_rights(R_POLL)))
            return null;
        object dot = parent_poll;
        if (Dm.truthy(option_id))
        {
            IAdminSql sql = admin_sql();
            if (sql == null)
            {
                to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
                return dot;
            }
            if (!sql.DeletePollOption((long)Dm.num(option_id)))
                return dot;
        }
        qdel(this);
        return dot;
    }
}

public partial class datum_admins
{
    private const string POLL_DATETIME_HINT = "YYYY-MM-DD HH:MM:SS";
    private static readonly ImmutableArray<string> POLL_FORM_FIELDS = ImmutableArray.Create( "polltype", "question", "optionsallowed", "adminonly", "dontshow", "allowrevoting", "radioduration", "duration", "durationtype",
        "enddatetimetext", "radiostart", "startdatetimetext", "subtitle", "clearvotesedit");
    private static readonly ImmutableArray<string> POLL_OPTION_FIELDS = ImmutableArray.Create("optiontext", "minval", "maxval", "descmintext", "descmidtext", "descmaxtext", "defpercalc");
    private static readonly ImmutableArray<string> POLL_DURATION_UNITS = ImmutableArray.Create("SECOND", "MINUTE", "HOUR", "DAY", "WEEK", "MONTH", "YEAR");

    /// The values typed into the poll panels so far, by form: "new" or the poll's reference for a poll's form, "opt:" and the option's reference (or "new:" and the poll's) for an option's.
    // DEVIATION(DV1064): tg's HTML forms keep their values in the browser
    public DmList poll_forms;

    private DmList poll_form(object key)
    {
        poll_forms ??= Dm.list();
        if (poll_forms[key] is not DmList form)
        {
            // a form for a form's sake is not kept for ever: a draft per poll and option is all the panels ask for
            if (Dm.num(length(poll_forms)) >= 200)
                poll_forms = Dm.list();
            form = Dm.list();
            poll_forms[key] = form;
        }
        return form;
    }

    private static string poll_link(string keys) => Dm.text("byond://?_src_=holder;[];[]", HrefToken(), keys);

    // the value a poll form shows: what was typed, or the poll's own
    private static object poll_form_value(datum_poll_question poll, DmList form, string name)
    {
        if (form != null && Dm.@in(name, form))
            return form[name];
        switch (name)
        {
            case "polltype": return poll?.poll_type ?? POLLTYPE_OPTION;
            case "question": return poll?.question;
            case "optionsallowed": return poll?.options_allowed;
            case "adminonly": return poll?.admin_only;
            case "dontshow": return poll?.dont_show;
            case "allowrevoting": return poll?.allow_revoting;
            case "radioduration": return Dm.truthy(poll?.interval) ? "runfor" : "rununtil";
            case "duration": return Dm.truthy(poll?.interval) ? poll.duration : null;
            case "durationtype": return Dm.truthy(poll?.interval) ? poll.interval : "DAY";
            case "enddatetimetext": return Dm.truthy(poll?.end_datetime) ? poll.end_datetime : POLL_DATETIME_HINT;
            case "radiostart": return Dm.truthy(poll?.start_datetime) ? "startdatetime" : "startnow";
            case "startdatetimetext": return Dm.truthy(poll?.start_datetime) ? poll.start_datetime : POLL_DATETIME_HINT;
            case "subtitle": return poll?.subtitle;
            case "clearvotesedit": return TRUE;
            default: return null;
        }
    }

    // a form field as a link that asks for the value
    private static string poll_field_link(string key, string field, object shown, string value = null)
        => Dm.text("<a href='[]'>[]</a>", poll_link(Dm.text("pollfield=[];pollref=[][]", field, key, value == null ? "" : ";pollvalue=" + value)), Dm.truthy(shown) ? Dm.str(shown) : "(none)");

    private static string poll_radio_link(string key, string field, string value, string label, bool on)
        => Dm.text("<a href='[]'>[][]</a>", poll_link(Dm.text("pollfield=[];pollref=[];pollvalue=[]", field, key, value)), on ? "(x) " : "( ) ", label);

    private static string poll_check_link(string key, string field, string label, bool on)
        => Dm.text("<a href='[]'>[][]</a>", poll_link(Dm.text("pollfield=[];pollref=[]", field, key)), on ? "[x] " : "[ ] ", label);

    /// Shows a list of all current and future polls and buttons to edit or delete them or create a new poll.
    // tg: code/modules/admin/poll_management.dm:73
    public virtual void poll_list_panel()
    {
        DmList output = Dm.list(Dm.text("Current and future polls<br>Note when editing polls or their options changes are not saved until you press Submit Poll.<br><a href='byond://?_src_=holder;[];newpoll=1'>New Poll</a><a href='byond://?_src_=holder;[];reloadpolls=1'>Reload Polls</a><hr>", HrefToken(), HrefToken()));
        foreach (datum_poll_question poll in Dm.each_cast<datum_poll_question>(GLOB.polls))
        {
            output.Add(Dm.text("[]\n\t\t\t<a href='byond://?_src_=holder;[];editpoll=[]'> Edit</a>\n\t\t\t<a href='byond://?_src_=holder;[];deletepoll=[]'> Delete</a>\n\t\t\t", poll.question, HrefToken(), REF(poll), HrefToken(), REF(poll)));
            if (Dm.truthy(poll.subtitle))
                output.Add(Dm.text("<br>[]", poll.subtitle));
            output.Add(Dm.text("<br>[] at [] | Ends at []", Dm.truthy(poll.future_poll) ? "Starts" : "Started", poll.start_datetime, poll.end_datetime));
            if (Dm.truthy(poll.admin_only))
                output.Add(" | Admin only");
            if (Dm.truthy(poll.dont_show))
                output.Add(" | Hidden from tracking until complete");
            output.Add(Dm.text(" | [] players have []<hr style='background:#000000; border:0; height:3px'>", poll.poll_votes, Dm.eq(poll.poll_type, POLLTYPE_TEXT) ? "responded" : "voted"));
        }
        var panel = Dm.@new<datum_browser>(usr, "plpanel", "Poll list Panel", 700, 400);
        panel.set_content(output.Join(""));
        panel.open();
    }

    /// Show the options for creating a poll or editing its parameters along with its linked options.
    // tg: code/modules/admin/poll_management.dm:97
    public virtual void poll_management_panel(datum_poll_question poll = null)
    {
        string key = poll == null ? "new" : Dm.str(REF(poll));
        DmList form = poll_form(key);
        object V(string name) => poll_form_value(poll, form, name);
        string type = Dm.str(V("polltype"));
        string radioduration = Dm.str(V("radioduration"));
        string radiostart = Dm.str(V("radiostart"));
        string durationtype = Dm.str(V("durationtype"));
        DmList output = Dm.list();
        output.Add("Poll type\n\t\t");
        if (poll != null)
            output.Add(Dm.text("[]<br>", type switch { POLLTYPE_TEXT => "Text Reply", POLLTYPE_RATING => "Rating", POLLTYPE_MULTI => "Multiple Choice", POLLTYPE_IRV => "Instant Runoff", _ => "Single Option" }));
        else
            output.Add(Dm.text("<a href='[]'>[]</a><br>", poll_link(Dm.text("pollfield=polltype;pollref=[]", key)), type switch { POLLTYPE_TEXT => "Text Reply", POLLTYPE_RATING => "Rating", POLLTYPE_MULTI => "Multiple Choice", POLLTYPE_IRV => "Instant Runoff", _ => "Single Option" }));
        output.Add(Dm.text("Question: []<br>", poll_field_link(key, "question", V("question"))));
        output.Add(Dm.text("Multiple-choice options allowed: []<br>", poll_field_link(key, "optionsallowed", V("optionsallowed"))));
        output.Add(Dm.text("[] [] []<br>", poll_check_link(key, "adminonly", "Admin only", Dm.truthy(V("adminonly"))),
            poll_check_link(key, "dontshow", "Hide results before completion", Dm.truthy(V("dontshow"))),
            poll_check_link(key, "allowrevoting", "Allow re-voting", Dm.truthy(V("allowrevoting")))));
        output.Add("Duration: ");
        output.Add(Dm.text("[] [] [] [] ", poll_radio_link(key, "radioduration", "runfor", "Run for", radioduration == "runfor"),
            poll_field_link(key, "duration", V("duration")), poll_field_link(key, "durationtype", durationtype switch
            {
                "SECOND" => "Seconds", "MINUTE" => "Minutes", "HOUR" => "Hours", "WEEK" => "Weeks", "MONTH" => "Months", "YEAR" => "Years", _ => "Days",
            }), poll_radio_link(key, "radioduration", "rununtil", "Run until", radioduration != "runfor")));
        output.Add(Dm.text("[]<br>", poll_field_link(key, "enddatetimetext", V("enddatetimetext"))));
        output.Add(Dm.text("Start: [] [] []<br>", poll_radio_link(key, "radiostart", "startnow", "Now", radiostart == "startnow"),
            poll_radio_link(key, "radiostart", "startdatetime", "At datetime", radiostart != "startnow"), poll_field_link(key, "startdatetimetext", V("startdatetimetext"))));
        output.Add(Dm.text("Subtitle (Optional): []<br>", poll_field_link(key, "subtitle", V("subtitle"))));
        int option_count = 0;
        if (poll == null)
        {
            output.Add(Dm.text("<a href='[]'>Initialize Question</a>\n\t\t\t<hr>\n\t\t\tFirst enter the poll question details and press Initialize Question.\n\t\t\t<br>\n\t\t\tThen add poll options and press Submit Poll to save and create the question and options. No options are required for Text Reply polls.\n\t\t\t<br>\n\t\t\t<a href='[]/Guide_to_poll_types'>Which poll type should I use?</a>\n\t\t\t",
                poll_link("pollsubmit=new"), config.Get(typeof(datum_config_entry_string_wikiurl))));
        }
        else
        {
            output.Add(Dm.text("<a href='[]'>Submit poll</a>", poll_link(Dm.text("pollsubmit=[]", key))));
            if (Dm.truthy(poll.edit_ready))
            {
                output.Add(Dm.text(" []<br>", poll_check_link(key, "clearvotesedit", "Clear votes on edit", Dm.truthy(V("clearvotesedit")))));
                if (Dm.eq(poll.poll_type, POLLTYPE_TEXT))
                    output.Add(Dm.text("<a href='byond://?_src_=holder;[];clearpollvotes=[]'>Clear poll responses</a> [] players have responded", HrefToken(), REF(poll), poll.poll_votes));
                else
                    output.Add(Dm.text("<a href='byond://?_src_=holder;[];clearpollvotes=[]'>Clear poll votes</a> [] players have voted", HrefToken(), REF(poll), poll.poll_votes));
            }
            if (!Dm.eq(poll.poll_type, POLLTYPE_TEXT))
            {
                output.Add(Dm.text("<hr><a href='byond://?_src_=holder;[];addpolloption=[]'>Add Option</a><br>", HrefToken(), REF(poll)));
                if (Dm.truthy(length(poll.options)))
                {
                    foreach (datum_poll_option option in Dm.each_cast<datum_poll_option>(poll.options))
                    {
                        option_count++;
                        output.Add(Dm.text("Option []\n\t\t\t\t\t\t<a href='byond://?_src_=holder;[];editpolloption=[];parentpoll=[]'> Edit</a>\n\t\t\t\t\t\t<a href='byond://?_src_=holder;[];deletepolloption=[]'> Delete</a>\n\t\t\t\t\t\t<br>[]\n\t\t\t\t\t\t",
                            option_count, HrefToken(), REF(option), REF(poll), HrefToken(), REF(option), option.text));
                        if (Dm.eq(poll.poll_type, POLLTYPE_RATING))
                            output.Add(Dm.text("<br>Minimum value: [] | Maximum value: []\n\t\t\t\t\t\t\t<br>Minimum description: []\n\t\t\t\t\t\t\t<br>Middle description: []\n\t\t\t\t\t\t\t<br>Maximum description: []\n\t\t\t\t\t\t\t",
                                option.min_val, option.max_val, option.desc_min, option.desc_mid, option.desc_max));
                        output.Add("<hr style='background:#000000; border:0; height:3px'>");
                    }
                }
            }
        }
        var panel = Dm.@new<datum_browser>(usr, "pmpanel", "Poll Management Panel", 780, 640);
        panel.set_content(output.Join(""));
        panel.open();
    }

    /// Processes the form data of the poll management panel.
    /// Reads through returned form data and assigns data to the poll datum, creating a new one if required, before passing it to be saved.
    /// Also does some simple error checking to ensure the poll will be valid before creation.
    // tg: code/modules/admin/poll_management.dm:243
    public virtual void poll_parse_href(DmList href_list = null, datum_poll_question poll = null)
    {
        if (!Dm.truthy(check_rights(R_POLL)))
            return;
        if (admin_sql() == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }
        DmList error_state = Dm.list();
        bool new_poll = false;
        bool clear_votes = false;
        bool submit_ready = false;
        if (poll == null)
        {
            poll = Dm.@new<datum_poll_question>(null, null, null, null, null, null, null, null, null, null, null, usr.client.ckey);
            new_poll = true;
        }
        if (new_poll)
        {
            // DEVIATION(DV1064): only tg's five poll types are made
            if (href_list["polltype"] is string poll_type && (poll_type == POLLTYPE_OPTION || poll_type == POLLTYPE_TEXT || poll_type == POLLTYPE_RATING || poll_type == POLLTYPE_MULTI || poll_type == POLLTYPE_IRV))
                poll.poll_type = poll_type;
            else
                error_state.Add("The poll type is not one of the five.");
        }
        switch (Dm.str(href_list["radioduration"]))
        {
            case "runfor":
                poll.duration = text2num(href_list["duration"]);
                poll.interval = href_list["durationtype"];
                if (!POLL_DURATION_UNITS.Contains(Dm.str(poll.interval)))
                {
                    error_state.Add("The duration's unit is not one of the seven.");
                    poll.interval = null;
                }
                break;
            case "rununtil":
                if (!Dm.eq(href_list["enddatetimetext"], POLL_DATETIME_HINT))
                {
                    poll.duration = href_list["enddatetimetext"];
                    poll.interval = null; // DEVIATION(DV1064): a poll that ran for a time and now runs until one forgets the unit
                    if (new_poll)
                        poll.end_datetime = poll.duration;
                }
                break;
        }
        if (!Dm.truthy(poll.duration))
            error_state.Add("No duration was provided.");
        switch (Dm.str(href_list["radiostart"]))
        {
            case "startnow":
                poll.start_datetime = null;
                break;
            case "startdatetime":
                if (Dm.truthy(href_list["startdatetimetext"]) && !Dm.eq(href_list["startdatetimetext"], POLL_DATETIME_HINT))
                    poll.start_datetime = href_list["startdatetimetext"];
                else
                    error_state.Add("Start datetime was selected but none was provided.");
                break;
        }
        if (Dm.truthy(href_list["question"]))
            poll.question = href_list["question"];
        else
            error_state.Add("No question was provided.");
        poll.subtitle = href_list["subtitle"];
        poll.admin_only = Dm.truthy(href_list["adminonly"]) ? TRUE : FALSE;
        poll.dont_show = Dm.truthy(href_list["dontshow"]) ? TRUE : FALSE;
        poll.allow_revoting = Dm.truthy(href_list["allowrevoting"]) ? TRUE : FALSE;
        if (Dm.truthy(href_list["clearvotesedit"]))
            clear_votes = true;
        if (Dm.truthy(href_list["submitpoll"]))
            submit_ready = true;
        if (Dm.eq(poll.poll_type, POLLTYPE_MULTI))
        {
            if (Dm.truthy(text2num(href_list["optionsallowed"])))
            {
                poll.options_allowed = text2num(href_list["optionsallowed"]);
                if (Dm.eq(poll.options_allowed, 1))
                    error_state.Add("Multiple choice polls require more than one option allowed, use a standard option poll for singlular voting.");
                if (Dm.num(poll.options_allowed) < 0)
                    error_state.Add("Multiple choice options allowed cannot be negative.");
                // DEVIATION(DV1064): the column holds a small integer
                if (!(Dm.num(poll.options_allowed) <= 99))
                    error_state.Add("Multiple choice options allowed cannot be more than 99.");
            }
            else
                error_state.Add("Multiple choice poll was selected but no number of allowed options was provided.");
        }
        if (submit_ready && !Dm.eq(poll.poll_type, POLLTYPE_TEXT) && !Dm.truthy(length(poll.options)))
            error_state.Add("This poll type requires at least one option.");
        if (Dm.truthy(length(error_state)))
        {
            if (Dm.truthy(poll.edit_ready))
                to_chat(usr, span_danger(Dm.text("Not all edits were applied because the following errors were present:\n[]", error_state.Join("\n"))), confidential: TRUE);
            else
            {
                to_chat(usr, span_danger(Dm.text("Poll not [] because the following errors were present:\n[]", new_poll ? "initialized" : "submitted", error_state.Join("\n"))), confidential: TRUE);
                if (new_poll)
                    qdel(poll);
            }
            return;
        }
        if (submit_ready)
        {
            bool db = Dm.truthy(poll.edit_ready); //if the poll is new it will need its options inserted for the first time
            poll.save_poll_data(clear_votes ? TRUE : null);
            if (!db && Dm.truthy(poll.poll_id))
                poll.save_all_options();
        }
        poll_management_panel(poll);
    }

    /// Show the options for creating a poll option or editing its parameters.
    // tg: code/modules/admin/poll_management.dm:482
    public virtual void poll_option_panel(datum_poll_question poll = null, datum_poll_option option = null)
    {
        if (poll == null)
            return;
        string key = option == null ? Dm.text("new:[]", REF(poll)) : Dm.text("opt:[]", REF(option));
        DmList form = poll_form(key);
        object V(string name)
        {
            if (Dm.@in(name, form))
                return form[name];
            return name switch
            {
                "optiontext" => option?.text,
                "minval" => option?.min_val,
                "maxval" => option?.max_val,
                "descmintext" => option?.desc_min,
                "descmidtext" => option?.desc_mid,
                "descmaxtext" => option?.desc_max,
                "defpercalc" => option?.default_percentage_calc,
                _ => null,
            };
        }
        string F(string name, object shown) => Dm.text("<a href='[]'>[]</a>", poll_link(Dm.text("polloptionfield=[];optkey=[];pollref=[]", name, key, REF(poll))), Dm.truthy(shown) || Dm.eq(shown, 0) ? Dm.str(shown) : "(none)");
        DmList output = Dm.list(Dm.text("Option for poll []\n\t\t<br>Text: []<br>\n\t\t", poll.question, F("optiontext", V("optiontext"))));
        if (Dm.eq(poll.poll_type, POLLTYPE_RATING))
            output.Add(Dm.text("Minimum value: [] Maximum Value: []<br>Minimum description: []<br>Middle description: []<br>Maximum description: []<br>",
                F("minval", V("minval")), F("maxval", V("maxval")), F("descmintext", V("descmintext")), F("descmidtext", V("descmidtext")), F("descmaxtext", V("descmaxtext"))));
        output.Add(Dm.text("<a href='[]'>[][]</a><br>\n\t\t<a href='[]'>[]</a>",
            poll_link(Dm.text("polloptionfield=defpercalc;optkey=[];pollref=[]", key, REF(poll))), Dm.truthy(V("defpercalc")) ? "[x] " : "[ ] ", "Include option in poll's results percentage calculation",
            poll_link(Dm.text("polloptionsubmit=[];optkey=[]", REF(poll), key)), option == null ? "Add option" : "Save option"));
        int panel_height = 180;
        if (Dm.eq(poll.poll_type, POLLTYPE_RATING))
            panel_height = 320;
        var panel = Dm.@new<datum_browser>(usr, "popanel", "Poll Option Panel", 370, panel_height);
        panel.set_content(output.Join(""));
        panel.open();
    }

    /// Processes the form data of the poll option panel.
    /// Reads through returned form data and assigns data to the option datum, creating a new one if required, before passing it to be saved.
    /// Also does some simple error checking to ensure the option will be valid before creation.
    // tg: code/modules/admin/poll_management.dm:540
    public virtual void poll_option_parse_href(DmList href_list = null, datum_poll_question poll = null, datum_poll_option option = null)
    {
        if (!Dm.truthy(check_rights(R_POLL)))
            return;
        if (poll == null)
            return;
        if (admin_sql() == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }
        DmList error_state = Dm.list();
        bool new_option = false;
        if (option == null)
        {
            option = Dm.@new<datum_poll_option>();
            new_option = true;
        }
        if (Dm.truthy(href_list["optiontext"]))
            option.text = href_list["optiontext"];
        else
            error_state.Add("No option text was provided.");
        option.default_percentage_calc = Dm.truthy(href_list["defpercalc"]) ? TRUE : FALSE;
        if (Dm.eq(poll.poll_type, POLLTYPE_RATING))
        {
            object value_in_range = text2num(href_list["minval"]);
            if (Dm.truthy(href_list["minval"]))
            {
                if (value_in_range != null && ISINRANGE(Dm.num(value_in_range), -2147483647, 2147483647))
                    option.min_val = value_in_range;
                else
                    error_state.Add("Minimum value out of range.");
            }
            else
                error_state.Add("No minimum value was provided.");
            value_in_range = text2num(href_list["maxval"]);
            if (Dm.truthy(href_list["maxval"]))
            {
                if (value_in_range != null && ISINRANGE(Dm.num(value_in_range), -2147483647, 2147483647))
                {
                    if (option.min_val != null && Dm.num(value_in_range) < Dm.num(option.min_val))
                        error_state.Add("Maximum value is less than minimum value.");
                    else
                        option.max_val = value_in_range;
                }
                else
                    error_state.Add("Maximum value out of range.");
            }
            else
                error_state.Add("No maximum value was provided.");
            if (Dm.truthy(href_list["descmincheck"]))
            {
                if (Dm.truthy(href_list["descmintext"]))
                    option.desc_min = href_list["descmintext"];
                else
                    error_state.Add("Minimum value description was selected but not provided.");
            }
            else
                option.desc_min = null;
            if (Dm.truthy(href_list["descmidcheck"]))
            {
                if (Dm.truthy(href_list["descmidtext"]))
                    option.desc_mid = href_list["descmidtext"];
                else
                    error_state.Add("Middle value description was selected but not provided.");
            }
            else
                option.desc_mid = null;
            if (Dm.truthy(href_list["descmaxcheck"]))
            {
                if (Dm.truthy(href_list["descmaxtext"]))
                    option.desc_max = href_list["descmaxtext"];
                else
                    error_state.Add("Maximum value description was selected but not provided.");
            }
            else
                option.desc_max = null;
        }
        if (Dm.truthy(length(error_state)))
        {
            if (new_option)
            {
                to_chat(usr, span_danger(Dm.text("Option not added because the following errors were present:\n[]", error_state.Join("\n"))), confidential: TRUE);
                qdel(option);
            }
            else
                to_chat(usr, span_danger(Dm.text("Not all edits were applied because the following errors were present:\n[]", error_state.Join("\n"))), confidential: TRUE);
            return;
        }
        if (new_option)
        {
            poll.options.Add(option);
            option.parent_poll = poll;
        }
        if (Dm.truthy(poll.edit_ready))
            option.save_option();
        poll_management_panel(poll);
    }

    // the poll or option a link names, which must be one the lists hold
    private static datum_poll_question poll_of(object reference) => Dm.locate_ref(reference) is datum_poll_question poll && Dm.@in(poll, GLOB.polls) ? poll : null;

    private static datum_poll_option poll_option_of(object reference) => Dm.locate_ref(reference) is datum_poll_option option && Dm.@in(option, GLOB.poll_options) ? option : null;

    /// Whether a Topic's keys are the poll panels'.
    // tg: code/modules/admin/topic.dm:1283
    public static bool is_poll_href(DmList href_list)
    {
        foreach (string key in new[] { "reloadpolls", "newpoll", "editpoll", "deletepoll", "initializepoll", "submitpoll", "clearpollvotes", "addpolloption", "editpolloption", "deletepolloption", "submitoption", "pollfield", "pollsubmit", "polloptionfield", "polloptionsubmit" })
            if (Dm.truthy(href_list[key]))
                return true;
        return false;
    }

    /// The poll panels' links (tg's topic.dm:1283-1330 and the links that stand for tg's forms). An admin who is deadmined or lacks R_POLL is refused here and again where a prompt is answered.
    // tg: code/modules/admin/topic.dm:1283
    public virtual async DmTask poll_topic(DmList href_list)
    {
        if (!Dm.truthy(check_rights(R_POLL)))
            return;
        if (Dm.truthy(href_list["reloadpolls"]))
        {
            foreach (datum_poll_question old in Dm.each_cast<datum_poll_question>(GLOB.polls.Copy()))
                qdel(old);
            GLOB.polls = Dm.list();
            GLOB.poll_options = Dm.list();
            load_poll_data();
            poll_list_panel();
        }
        else if (Dm.truthy(href_list["newpoll"]))
            poll_management_panel();
        else if (Dm.truthy(href_list["editpoll"]))
        {
            datum_poll_question poll = poll_of(href_list["editpoll"]);
            if (poll != null)
                poll_management_panel(poll);
        }
        else if (Dm.truthy(href_list["deletepoll"]))
        {
            datum_poll_question poll = poll_of(href_list["deletepoll"]);
            poll?.delete_poll();
            poll_list_panel();
        }
        else if (Dm.truthy(href_list["initializepoll"]))
            poll_parse_href(href_list);
        else if (Dm.truthy(href_list["submitpoll"]))
        {
            datum_poll_question poll = poll_of(href_list["submitpoll"]);
            if (poll != null)
                poll_parse_href(href_list, poll);
        }
        else if (Dm.truthy(href_list["clearpollvotes"]))
        {
            datum_poll_question poll = poll_of(href_list["clearpollvotes"]);
            if (poll != null)
            {
                poll.clear_poll_votes();
                poll_management_panel(poll);
            }
        }
        else if (Dm.truthy(href_list["addpolloption"]))
            poll_option_panel(poll_of(href_list["addpolloption"]));
        else if (Dm.truthy(href_list["editpolloption"]))
        {
            datum_poll_option option = poll_option_of(href_list["editpolloption"]);
            datum_poll_question poll = poll_of(href_list["parentpoll"]);
            if (option != null && poll != null && option.parent_poll == poll)
                poll_option_panel(poll, option);
        }
        else if (Dm.truthy(href_list["deletepolloption"]))
        {
            datum_poll_option option = poll_option_of(href_list["deletepolloption"]);
            if (option != null && option.delete_option() is datum_poll_question poll)
                poll_management_panel(poll);
        }
        else if (Dm.truthy(href_list["submitoption"]))
        {
            datum_poll_option option = poll_option_of(href_list["submitoption"]);
            datum_poll_question poll = poll_of(href_list["submitoptionpoll"]);
            poll_option_parse_href(href_list, poll, option != null && option.parent_poll == poll ? option : null);
        }
        else if (Dm.truthy(href_list["pollfield"]))
            await poll_field_edit(href_list);
        else if (Dm.truthy(href_list["pollsubmit"]))
        {
            // the Initialize Question and Submit poll links: the form's values as tg's form would send them
            bool is_new = Dm.eq(href_list["pollsubmit"], "new");
            datum_poll_question poll = is_new ? null : poll_of(href_list["pollsubmit"]);
            if (!is_new && poll == null)
                return;
            DmList form = poll_form(is_new ? "new" : Dm.str(REF(poll)));
            DmList sent = Dm.list();
            object V(string name) => poll_form_value(poll, form, name);
            sent["polltype"] = V("polltype");
            sent["question"] = V("question");
            sent["optionsallowed"] = V("optionsallowed");
            foreach (string flag in new[] { "adminonly", "dontshow", "allowrevoting", "clearvotesedit" })
                if (Dm.truthy(V(flag)))
                    sent[flag] = 1;
            sent["radioduration"] = V("radioduration");
            sent["duration"] = V("duration");
            sent["durationtype"] = V("durationtype");
            sent["enddatetimetext"] = V("enddatetimetext");
            sent["radiostart"] = V("radiostart");
            sent["startdatetimetext"] = V("startdatetimetext");
            sent["subtitle"] = V("subtitle");
            if (is_new)
                sent["initializepoll"] = 1;
            else
                sent["submitpoll"] = REF(poll);
            float polls_before = Dm.num(length(GLOB.polls));
            poll_parse_href(sent, poll);
            if (is_new && Dm.num(length(GLOB.polls)) > polls_before)
                Dm.remove(ref poll_forms, "new"); // the draft is spent once the poll is initialized
        }
        else if (Dm.truthy(href_list["polloptionfield"]))
            await poll_option_field_edit(href_list);
        else if (Dm.truthy(href_list["polloptionsubmit"]))
        {
            datum_poll_question poll = poll_of(href_list["polloptionsubmit"]);
            string key = Dm.str(href_list["optkey"]);
            if (poll == null || !(key.StartsWith("new:", StringComparison.Ordinal) && Dm.eq(key.Substring(4), REF(poll)) || key.StartsWith("opt:", StringComparison.Ordinal)))
                return;
            datum_poll_option option = key.StartsWith("opt:", StringComparison.Ordinal) ? poll_option_of(key.Substring(4)) : null;
            if (key.StartsWith("opt:", StringComparison.Ordinal) && (option == null || option.parent_poll != poll))
                return;
            DmList form = poll_form(key);
            DmList sent = Dm.list();
            string[] names = { "optiontext", "minval", "maxval", "descmintext", "descmidtext", "descmaxtext", "defpercalc" };
            foreach (string name in names)
            {
                object value = Dm.@in(name, form) ? form[name] : name switch
                {
                    "optiontext" => option?.text,
                    "minval" => option?.min_val,
                    "maxval" => option?.max_val,
                    "descmintext" => option?.desc_min,
                    "descmidtext" => option?.desc_mid,
                    "descmaxtext" => option?.desc_max,
                    _ => option?.default_percentage_calc,
                };
                if (Dm.truthy(value) || Dm.eq(value, 0) && (name == "minval" || name == "maxval"))
                    sent[name] = value is float number ? number.ToString(CultureInfo.InvariantCulture) : value;
            }
            // a description that has text is a description that is selected
            foreach (string which in new[] { "min", "mid", "max" })
                if (Dm.truthy(sent["desc" + which + "text"]))
                    sent["desc" + which + "check"] = 1;
            if (!Dm.@in("defpercalc", form) && option == null)
                sent["defpercalc"] = 1; // a new option counts in the percentages unless it is unchecked (the table's default)
            float before = Dm.num(length(poll.options));
            poll_option_parse_href(sent, poll, option);
            if (option != null || Dm.num(length(poll.options)) > before)
                Dm.remove(ref poll_forms, key); // the draft is spent once the option is in
        }
    }

    // a poll form field: the link names it, the value is asked for (or flipped, or one of a few choices)
    private async DmTask poll_field_edit(DmList href_list)
    {
        string field = Dm.str(href_list["pollfield"]);
        if (!POLL_FORM_FIELDS.Contains(field))
            return;
        bool is_new = Dm.eq(href_list["pollref"], "new");
        datum_poll_question poll = is_new ? null : poll_of(href_list["pollref"]);
        if (!is_new && poll == null)
            return;
        string key = is_new ? "new" : Dm.str(REF(poll));
        DmList form = poll_form(key);
        mob user = usr;
        object current = poll_form_value(poll, form, field);
        object entered;
        switch (field)
        {
            case "polltype":
                if (!is_new)
                    return; // the type is fixed once the poll exists (the select is disabled)
                entered = await tgui_input_list(user, "Poll type", "Poll", Dm.list("Single Option", "Text Reply", "Rating", "Multiple Choice", "Instant Runoff"));
                if (entered == null)
                    return;
                entered = Dm.str(entered) switch { "Text Reply" => POLLTYPE_TEXT, "Rating" => POLLTYPE_RATING, "Multiple Choice" => POLLTYPE_MULTI, "Instant Runoff" => POLLTYPE_IRV, _ => POLLTYPE_OPTION };
                break;
            case "adminonly":
            case "dontshow":
            case "allowrevoting":
            case "clearvotesedit":
                entered = Dm.truthy(current) ? FALSE : TRUE;
                break;
            case "radioduration":
                entered = Dm.eq(href_list["pollvalue"], "runfor") ? "runfor" : "rununtil";
                break;
            case "radiostart":
                entered = Dm.eq(href_list["pollvalue"], "startnow") ? "startnow" : "startdatetime";
                break;
            case "durationtype":
                entered = await tgui_input_list(user, "Duration unit", "Poll", Dm.list("Seconds", "Minutes", "Hours", "Days", "Weeks", "Months", "Years"));
                if (entered == null)
                    return;
                entered = Dm.str(entered).ToUpperInvariant().TrimEnd('S');
                break;
            default:
                entered = await tgui_input_text(user, Dm.text("[]:", field switch
                {
                    "question" => "Question",
                    "optionsallowed" => "Multiple-choice options allowed",
                    "duration" => "Run for",
                    "enddatetimetext" => "Run until (YYYY-MM-DD HH:MM:SS)",
                    "startdatetimetext" => "Start at (YYYY-MM-DD HH:MM:SS)",
                    _ => "Subtitle (optional)",
                }), "Poll", Dm.truthy(current) ? html_decode(Dm.str(current)) : null, field is "question" or "subtitle" ? 255 : 32, field == "subtitle", null, null, null);
                if (entered == null)
                    return;
                break;
        }
        // the admin who answered is still allowed to
        if (!Dm.truthy(check_rights(R_POLL)) || !ReferenceEquals(user, usr) && !Dm.truthy(check_rights_for(user?.client, R_POLL)))
            return;
        if (poll != null && !Dm.@in(poll, GLOB.polls))
            return;
        form[field] = entered;
        poll_management_panel(poll);
    }

    // a poll option form field
    private async DmTask poll_option_field_edit(DmList href_list)
    {
        string field = Dm.str(href_list["polloptionfield"]);
        if (!POLL_OPTION_FIELDS.Contains(field))
            return;
        datum_poll_question poll = poll_of(href_list["pollref"]);
        string key = Dm.str(href_list["optkey"]);
        if (poll == null)
            return;
        datum_poll_option option = null;
        if (key.StartsWith("opt:", StringComparison.Ordinal))
        {
            option = poll_option_of(key.Substring(4));
            if (option == null || option.parent_poll != poll)
                return;
        }
        else if (!(key.StartsWith("new:", StringComparison.Ordinal) && Dm.eq(key.Substring(4), REF(poll))))
            return;
        DmList form = poll_form(key);
        mob user = usr;
        object entered;
        if (field == "defpercalc")
        {
            object current = Dm.@in(field, form) ? form[field] : option?.default_percentage_calc;
            entered = Dm.truthy(current) ? FALSE : TRUE;
        }
        else
        {
            // the form and the option keep the text encoded, so the prompt starts from what was typed and encodes it again on the way back
            object kept = Dm.@in(field, form) ? form[field] : field switch
            {
                "optiontext" => option?.text,
                "minval" => option?.min_val,
                "maxval" => option?.max_val,
                "descmintext" => option?.desc_min,
                "descmidtext" => option?.desc_mid,
                _ => option?.desc_max,
            };
            entered = await tgui_input_text(user, Dm.text("[]:", field switch
            {
                "optiontext" => "Option text",
                "minval" => "Minimum value",
                "maxval" => "Maximum value",
                "descmintext" => "Minimum description (empty for none)",
                "descmidtext" => "Middle description (empty for none)",
                _ => "Maximum description (empty for none)",
            }), "Poll option", kept == null ? null : html_decode(Dm.str(kept)), field == "optiontext" ? 255 : 32, field == "optiontext", null, null, null);
            if (entered == null)
                return;
        }
        if (!Dm.truthy(check_rights(R_POLL)) || !Dm.@in(poll, GLOB.polls) || key.StartsWith("opt:", StringComparison.Ordinal) && !Dm.@in(option, GLOB.poll_options))
            return;
        form[field] = entered;
        poll_option_panel(poll, option);
    }
}

public static partial class GlobalProcs
{
    /// Loads all current and future server polls and their options to store both as datums.
    // tg: code/modules/admin/poll_management.dm:694
    public static void load_poll_data()
    {
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }
        List<PollQuestionRow> rows = sql.LoadPolls();
        if (rows == null)
            return;
        string S(long number) => number.ToString(CultureInfo.InvariantCulture);
        string B(bool flag) => flag ? "1" : "0";
        List<long> poll_ids = new();
        foreach (PollQuestionRow row in rows)
        {
            Dm.@new<datum_poll_question>(S(row.Id), row.Type, row.Start, row.End, row.Question, row.Subtitle, B(row.AdminOnly), row.OptionsAllowed == null ? null : S(row.OptionsAllowed.Value),
                B(row.DontShow), B(row.AllowRevoting), S(row.Votes), row.CreatorKey, B(row.Future), TRUE);
            poll_ids.Add(row.Id);
        }
        if (poll_ids.Count == 0)
            return;
        List<PollOptionRow> options = sql.LoadPollOptions(poll_ids);
        if (options == null)
            return;
        foreach (PollOptionRow row in options)
        {
            var option = Dm.@new<datum_poll_option>(S(row.Id), row.Text, row.Min == null ? null : S(row.Min.Value), row.Max == null ? null : S(row.Max.Value), row.DescMin, row.DescMid, row.DescMax, B(row.DefaultPercentageCalc));
            float option_poll_id = row.PollId;
            foreach (datum_poll_question poll in Dm.each_cast<datum_poll_question>(GLOB.polls))
            {
                if (Dm.eq(poll.poll_id, option_poll_id))
                {
                    poll.options.Add(option);
                    option.parent_poll = poll;
                }
            }
        }
    }
}

// tg: code/modules/admin/admin_verbs.dm:164  ADMIN_VERB(poll_panel, R_POLL, "Server Poll Management", "View and manage polls.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_poll_panel : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        user.holder.poll_list_panel();
        // BLACKBOX_LOG_ADMIN_VERB("Server Poll Management")
        SSblackbox.record_feedback("tally", "admin_verb", 1, "Server Poll Management");
        await DmTask.CompletedTask;
    }
}
