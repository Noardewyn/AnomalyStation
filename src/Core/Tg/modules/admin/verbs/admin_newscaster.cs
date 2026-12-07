// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/admin_newscaster.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file but the photos (no picture here has an image to show or to attach, as the newscaster machine's, D104). DEVIATION(DV1010):
// the censor-author button sends "authorCensor" where tg's panel waits for "author_censor", so the panel takes both; the channel's name and
// description and the comment's text from the window are text within the lengths the newscaster machine takes, a comment needs a message
// chosen, and an act needs the admin's right still.

// tg: code/modules/admin/verbs/admin_newscaster.dm:1  ADMIN_VERB(access_news_network, R_ADMIN, "Access Newscaster Network", ...)
public partial class datum_admin_verb_access_news_network : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var new_newspanel = Dm.@new<datum_newspanel>();
        await new_newspanel.ui_interact(user.mob);
    }
}

// tg: code/modules/admin/verbs/admin_newscaster.dm:5
public partial class datum_newspanel : datum
{
    // tg: code/modules/admin/verbs/admin_newscaster.dm:31
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_ADMIN);
    }

    // tg: code/modules/admin/verbs/admin_newscaster.dm:34
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "PhysicalNewscaster");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/verbs/admin_newscaster.dm:40  (its error for a non-admin is the state's: the window never opens for one)
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        await DmTask.CompletedTask;
        return Dm.list();
    }

    // tg: code/modules/admin/verbs/admin_newscaster.dm:46
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        DmList channel_list = Dm.list();
        DmList message_list = Dm.list();

        DmList user_data = Dm.list();
        data["user"] = user_data;
        user_data["name"] = "Centcom Official";
        user_data["job"] = "Official";
        user_data["department"] = "Department of News";

        data["admin_mode"] = TRUE;
        data["security_mode"] = TRUE;
        data["photo_data"] = current_image != null ? TRUE : FALSE;
        data["creating_channel"] = creating_channel;
        data["creating_comment"] = creating_comment;

        //Here is all the UI_data sent about the current wanted issue, as well as making a new one in the UI.
        data["viewing_wanted"] = viewing_wanted;
        data["making_wanted_issue"] = Dm.truthy(GLOB.news_network.wanted_issue?.active) ? FALSE : TRUE;
        data["criminal_name"] = criminal_name;
        data["crime_description"] = crime_description;
        DmList wanted_info = Dm.list();
        if (GLOB.news_network.wanted_issue != null)
        {
            bool has_wanted_issue = GLOB.news_network.wanted_issue.img != null;
            // user << browse_rsc(GLOB.news_network.wanted_issue.img, "wanted_photo.png"): no picture has an image here
            wanted_info = Dm.list(Dm.list(
                Dm.kv("active", GLOB.news_network.wanted_issue.active),
                Dm.kv("criminal", GLOB.news_network.wanted_issue.criminal),
                Dm.kv("crime", GLOB.news_network.wanted_issue.body),
                Dm.kv("author", GLOB.news_network.wanted_issue.scanned_user),
                Dm.kv("image", has_wanted_issue ? "wanted_photo.png" : null)));
        }

        //Code breaking down the channels that have been made on-station thus far. ha
        //Then, breaks down the messages that have been made on those channels.
        foreach (datum_feed_channel channel in Dm.each_cast<datum_feed_channel>(GLOB.news_network.network_channels))
        {
            UNTYPED_LIST_ADD(ref channel_list, Dm.list(
                Dm.kv("name", channel.channel_name),
                Dm.kv("author", channel.author),
                Dm.kv("censored", channel.censored),
                Dm.kv("locked", channel.locked),
                Dm.kv("ID", channel.channel_id)));
        }
        if (current_channel != null)
        {
            foreach (datum_feed_message feed_message in Dm.each_cast<datum_feed_message>(current_channel.messages))
            {
                object photo_id = null;
                DmList comment_list = null;
                if (feed_message.img != null)
                    photo_id = Dm.text("tmp_photo[].png", feed_message.message_id); // browse_rsc: no picture has an image here
                foreach (datum_feed_comment comment_message in Dm.each_cast<datum_feed_comment>(feed_message.comments))
                {
                    comment_list ??= Dm.list();
                    UNTYPED_LIST_ADD(ref comment_list, Dm.list(
                        Dm.kv("auth", comment_message.author),
                        Dm.kv("body", comment_message.body),
                        Dm.kv("time", comment_message.time_stamp)));
                }
                UNTYPED_LIST_ADD(ref message_list, Dm.list(
                    Dm.kv("auth", feed_message.author),
                    Dm.kv("body", feed_message.body),
                    Dm.kv("time", feed_message.time_stamp),
                    Dm.kv("channel_num", feed_message.parent_id),
                    Dm.kv("censored_message", feed_message.body_censor),
                    Dm.kv("censored_author", feed_message.author_censor),
                    Dm.kv("ID", feed_message.message_id),
                    Dm.kv("photo", photo_id),
                    Dm.kv("comments", comment_list)));
            }
        }

        data["viewing_channel"] = current_channel?.channel_id;
        //Here we display all the information about the current channel.
        data["channelName"] = current_channel?.channel_name;
        data["channelAuthor"] = current_channel?.author;

        if (current_channel == null)
        {
            data["channelAuthor"] = "Nanotrasen Inc";
            data["channelDesc"] = "Welcome to Newscaster Net. Interface & News networks Operational.";
            data["channelLocked"] = TRUE;
        }
        else
        {
            data["channelDesc"] = current_channel.channel_desc;
            data["channelLocked"] = current_channel.locked;
            data["channelCensored"] = current_channel.censored;
        }

        //We send all the information about all channels and all messages in existence.
        data["channels"] = channel_list;
        data["messages"] = message_list;
        data["wanted"] = wanted_info;
        return data;
    }

    private static datum_feed_channel channel_by_id(object id) => id == null ? null : GLOB.news_network.network_channels_by_id[Dm.text("[]", id)] as datum_feed_channel;

    private static string bounded(object text, int max) => text is string s && s.Length <= max ? s : null;

    // the message of the current channel with the id
    private datum_feed_message message_by_id(object id)
    {
        if (current_channel == null)
            return null;
        foreach (datum_feed_message iterated_feed_message in Dm.each_cast<datum_feed_message>(current_channel.messages))
        {
            if (Dm.eq(iterated_feed_message.message_id, id))
                return iterated_feed_message;
        }
        return null;
    }

    // tg: code/modules/admin/verbs/admin_newscaster.dm:137
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;

        mob user = ui.user;
        if (!Dm.truthy(check_rights_for(user.client, R_ADMIN)))
            return null;

        switch (Dm.str(action))
        {
            case "setChannel":
            {
                object selected_channel_id = @params["channel"];
                if (selected_channel_id == null)
                    return TRUE;
                datum_feed_channel potential_channel = channel_by_id(selected_channel_id);
                if (potential_channel == null)
                    return TRUE;
                current_channel = potential_channel;
                break;
            }

            case "createStory":
            {
                if (current_channel == null)
                {
                    to_chat(user, "select a channel first!");
                    return TRUE;
                }
                await create_story(user, @params["current"]);
                break;
            }

            case "togglePhoto":
                toggle_photo(user);
                return TRUE;

            case "startCreateChannel":
                start_creating_channel();
                return TRUE;

            case "setChannelName":
            {
                string pre_channel_name = bounded(@params["channeltext"], MAX_NAME_LEN);
                if (!Dm.truthy(pre_channel_name))
                    return TRUE;
                channel_name = pre_channel_name;
                break;
            }

            case "setChannelDesc":
            {
                string pre_channel_desc = bounded(@params["channeldesc"], MAX_BROADCAST_LEN);
                if (!Dm.truthy(pre_channel_desc))
                    return TRUE;
                channel_desc = pre_channel_desc;
                break;
            }

            case "createChannel":
            {
                object locked = @params["lockedmode"];
                await create_channel(user, locked);
                return TRUE;
            }

            case "cancelCreation":
                creating_channel = FALSE;
                creating_comment = FALSE;
                viewing_wanted = FALSE;
                return TRUE;

            case "storyCensor":
                message_by_id(@params["messageID"])?.toggle_censor_body();
                break;

            case "author_censor":
            case "authorCensor":
                message_by_id(@params["messageID"])?.toggle_censor_author();
                break;

            case "channelDNotice":
            {
                object selected_channel_id = @params["channel"];
                if (selected_channel_id == null)
                    return TRUE;
                datum_feed_channel potential_channel = channel_by_id(selected_channel_id);
                if (potential_channel == null)
                    return TRUE;
                current_channel = potential_channel;
                current_channel.toggle_censor_D_class();
                break;
            }

            case "startComment":
            {
                creating_comment = TRUE;
                object commentable_message = @params["messageID"];
                if (!Dm.truthy(commentable_message))
                    return TRUE;
                current_message = message_by_id(commentable_message) ?? current_message;
                return TRUE;
            }

            case "setCommentBody":
            {
                string pre_comment_text = bounded(@params["commenttext"], MAX_BROADCAST_LEN);
                if (!Dm.truthy(pre_comment_text))
                    return TRUE;
                comment_text = pre_comment_text;
                return TRUE;
            }

            case "createComment":
                create_comment(user);
                return TRUE;

            case "toggleWanted":
                viewing_wanted = TRUE;
                return TRUE;

            case "setCriminalName":
            {
                object temp_name = await tgui_input_text(user, "Write the Criminal's Name", "Warrent Alert Handler", "John Doe", max_length: MAX_NAME_LEN, multiline: FALSE);
                if (!Dm.truthy(temp_name))
                    return TRUE;
                criminal_name = temp_name;
                return TRUE;
            }

            case "setCrimeData":
            {
                object temp_desc = await tgui_input_text(user, "Write the Criminal's Crimes", "Warrent Alert Handler", "Unknown", max_length: MAX_BROADCAST_LEN, multiline: TRUE);
                if (!Dm.truthy(temp_desc))
                    return TRUE;
                crime_description = temp_desc;
                return TRUE;
            }

            case "submitWantedIssue":
                if (!Dm.truthy(crime_description) || !Dm.truthy(criminal_name))
                    return TRUE;
                GLOB.news_network.submit_wanted(criminal_name, crime_description, "Centcom Official", current_image, adminMsg: TRUE, newMessage: TRUE);
                current_image = null;
                return TRUE;

            case "clearWantedIssue":
                clear_wanted_issue(user);
                return TRUE;
        }

        return TRUE;
    }

    /**
     * Sends photo data to build the newscaster article.
     */
    // tg: code/modules/admin/verbs/admin_newscaster.dm:270
    public virtual datum_picture send_photo_data()
    {
        return current_image;
    }

    /**
     * This takes a held photograph, and updates the current_image variable with that of the held photograph's image.
     * *user: The mob who is being checked for a held photo object.
     */
    // tg: code/modules/admin/verbs/admin_newscaster.dm:279
    public virtual void attach_photo(mob user = null)
    {
        to_chat(user, "I didn't add this!");
    }

    /**
     * Performs a series of sanity checks before giving the user confirmation to create a new feed_channel using channel_name, and channel_desc.
     * *channel_locked: This variable determines if other users than the author can make comments and new feed_stories on this channel.
     */
    // tg: code/modules/admin/verbs/admin_newscaster.dm:287
    public virtual async DmTask<object> create_channel(mob user = null, object channel_locked = null)
    {
        if (!Dm.truthy(channel_name))
            return null;
        datum_feed_channel potential_channel = GLOB.news_network.network_channels_by_name[channel_name] as datum_feed_channel;
        if (potential_channel != null)
        {
            await tgui_alert(user, "ERROR: Feed channel with that name already exists on the Network.", Dm.list("Okay"));
            return TRUE;
        }
        if (!Dm.truthy(channel_desc))
            return TRUE;
        if (channel_locked == null)
            return TRUE;
        object choice = await tgui_alert(user, "Please confirm feed channel creation", "Network Channel Handler", Dm.list("Confirm", "Cancel"));
        if (Dm.eq(choice, "Confirm"))
        {
            GLOB.news_network.create_feed_channel(channel_name, "Centcom Official", channel_desc, locked: channel_locked);
            // SSblackbox.record_feedback("text", "newscaster_channels", 1, ...): the blackbox (not translated)
        }
        creating_channel = FALSE;
        return null;
    }

    /**
     * Constructs a comment to attach to the currently selected feed_message of choice, assuming that a user can be found and that a message body has been written.
     */
    // tg: code/modules/admin/verbs/admin_newscaster.dm:307
    public virtual object create_comment(mob user = null)
    {
        if (!Dm.truthy(comment_text) || current_message == null)
        {
            creating_comment = FALSE;
            return TRUE;
        }
        var new_feed_comment = Dm.@new<datum_feed_comment>();
        new_feed_comment.author = "Centcom Official";
        new_feed_comment.body = Dm.str(comment_text);
        new_feed_comment.time_stamp = round_timestamp();
        Dm.append(ref current_message.comments, new_feed_comment);
        GLOB.news_network.last_action = Dm.num(GLOB.news_network.last_action) + 1;
        user.log_message(Dm.text("(as an admin) commented on message [] -- []", current_message.return_body(-1), current_message.body), LOG_COMMENT);
        creating_comment = FALSE;
        return null;
    }

    /**
     * This proc performs checks before enabling the creating_channel var on the newscaster, such as preventing a user from having multiple channels,
     * preventing an un-ID'd user from making a channel, and preventing censored authors from making a channel.
     * Otherwise, sets creating_channel to TRUE.
     */
    // tg: code/modules/admin/verbs/admin_newscaster.dm:325  (its list of the existing authors is never read)
    public virtual void start_creating_channel()
    {
        creating_channel = TRUE;
    }

    /**
     * Creates a new feed story to the global newscaster network.
     * Verifies that the message is being written to a real feed_channel, then provides a text input for the feed story to be written into.
     * Finally, it submits the message to the network, is logged globally, and clears all message-specific variables from the machine.
     */
    // tg: code/modules/admin/verbs/admin_newscaster.dm:340
    public virtual async DmTask<object> create_story(mob user = null, object channel_id = null)
    {
        datum_feed_channel potential_channel = channel_by_id(channel_id);
        if (potential_channel == null)
            return null;
        current_channel = potential_channel;

        object temp_message = await tgui_input_text(user, "Write your Feed story", "Network Channel Handler", feed_channel_message, max_length: MAX_BROADCAST_LEN, multiline: TRUE);
        if (length(temp_message) <= 1)
            return TRUE;
        if (Dm.truthy(temp_message))
            feed_channel_message = temp_message;
        GLOB.news_network.submit_article(Dm.text("<font face=\"[]\">[]</font>", PEN_FONT, parsemarkdown(feed_channel_message, user)), "Centcom Official", current_channel.channel_name, send_photo_data(), adminMessage: TRUE, allow_comments: TRUE);
        // SSblackbox.record_feedback("amount", "newscaster_stories", 1): the blackbox (not translated)
        feed_channel_message = "";
        current_image = null;
        return null;
    }

    /**
     * Selects a currently held photo from the user's hand and makes it the current_image held by the newscaster.
     * If a photo is still held in the newscaster, it will otherwise clear it from the machine.
     */
    // tg: code/modules/admin/verbs/admin_newscaster.dm:360
    public virtual object toggle_photo(mob user = null)
    {
        if (current_image != null)
        {
            current_image = null;
            return TRUE;
        }
        attach_photo(user);
        return TRUE;
    }

    // tg: code/modules/admin/verbs/admin_newscaster.dm:368
    public virtual void clear_wanted_issue(mob user = null)
    {
        if (GLOB.news_network.wanted_issue != null)
            GLOB.news_network.wanted_issue.active = FALSE;
    }
}
