using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// The port's own window (DV912) for tg's individual player panel (code/modules/admin/verbs/admingame.dm:4, show_player_panel): the
// same lines and links as tg's page, each link sends its name (and a mute, transformation or related-accounts kind) and the server
// builds the href for tg's holder Topic from the panel's mob.

public static class PlayerPanel
{
    private static readonly (string Text, int Type)[] Mutes =
    {
        ("IC", 1), ("OOC", 2), ("PRAY", 4), ("ADMINHELP", 8), ("WEBREQ", 32), ("DEADCHAT", 16),
    };

    public static UiNode Render(TguiContext c)
    {
        UiValue d = c.Data;
        if (d.Truthy("gone"))
            return c.Window(550, 540, "Player Panel", new UiNode(UiKind.Box) { Key = "gone", Text = "You seem to be selecting a mob that doesn't exist anymore." });

        var lines = new List<UiNode>();
        bool client = d.Truthy("has_client");
        bool newplayer = d.Truthy("newplayer");

        UiNode Text(string key, string text, bool bold = false, string color = null) =>
            new UiNode(UiKind.Box) { Key = key, Text = text, Bold = bold, Color = color };

        UiNode Link(string id, string text, string action, string color = null, params (string Key, object Value)[] extra) =>
            new UiNode(UiKind.Button) { Key = id, Text = text, Color = color, OnClick = () => c.Act(action, extra) };

        void Row(string key, params UiNode[] parts)
        {
            var items = new List<UiNode>();
            for (int i = 0; i < parts.Length; i++)
                items.Add(new UiNode(UiKind.StackItem) { Key = key + "-" + i }.With(parts[i]));
            lines.Add(new UiNode(UiKind.Stack) { Key = key, Align = "center", Wrap = true }.With(items));
        }

        // header: the name, the client, the rank and playtime links, Heal, Find Updated Panel
        var header = new List<UiNode> { Text("hdr-a", "Options panel for"), Text("hdr-name", d.Str("name"), bold: true) };
        if (client)
        {
            header.Add(Text("hdr-b", "played by"));
            header.Add(Text("hdr-client", d.Str("client_name"), bold: true));
            header.Add(Link("editrights", d.Str("rank"), "editrights"));
            if (d.Str("exp").Length > 0)
                header.Add(Link("playtime", d.Str("exp"), "getplaytimewindow"));
        }
        if (newplayer)
            header.Add(Text("hdr-new", "Hasn't Entered Game", bold: true));
        else
            header.Add(Link("revive", "Heal", "revive"));
        Row("header", header.ToArray());

        if (d.Str("ckey").Length > 0)
            Row("find", Link("ppbyckey", "Find Updated Panel", "ppbyckey"));

        if (client)
        {
            lines.Add(Text("first-seen", "First Seen: " + d.Str("first_seen")));
            lines.Add(Text("registered", "Byond account registered on: " + d.Str("account_registered")));
            Row("centcom", Text("centcom-label", "CentCom Galactic Ban DB:", bold: true),
                d.Truthy("centcom") ? Link("centcomlookup", "Search", "centcomlookup") : Text("centcom-off", "Disabled"));
            Row("related", Text("related-label", "Show related accounts by:", bold: true),
                Link("related-cid", "CID", "showrelatedacc", null, ("kind", "cid")), Link("related-ip", "IP", "showrelatedacc", null, ("kind", "ip")));
            lines.Add(Text("byond-version", "Byond version: " + d.Str("byond_version")));
        }

        // VV - TP/SKILLS or Init Mind - BP - PM - SM - HM - FLW - LOGS
        var tools = new List<UiNode> { Link("vv", "VV", "vv") };
        if (d.Truthy("has_mind"))
        {
            tools.Add(Link("tp", "TP", "traitor"));
            tools.Add(Link("skills", "SKILLS", "skill"));
        }
        else
            tools.Add(Link("initmind", "Init Mind", "initmind"));
        if (d.Truthy("cyborg"))
            tools.Add(Link("bp", "BP", "borgpanel"));
        tools.Add(Link("pm", "PM", "pm"));
        tools.Add(Link("sm", "SM", "subtlemessage"));
        if (d.Truthy("human_mind"))
            tools.Add(Link("hm", "HM", "HeadsetMessage"));
        tools.Add(Link("flw", "FLW", "adminplayerobservefollow"));
        tools.Add(Link("logs", "LOGS", "individuallog"));
        Row("tools", tools.ToArray());

        lines.Add(Text("mob-type", "Mob type = " + d.Str("mob_type"), bold: true));
        if (client)
            lines.Add(Text("old-names", "Old names: " + (d.Str("old_names").Length > 0 ? d.Str("old_names") : "None?!"), bold: false));

        // Kick | Ban | Notes | Prison | Send back to Lobby, then the mute toggles
        var moderation = new List<UiNode> { Link("kick", "Kick", "boot2"), Link("ban", "Ban", "newbankey"), Link("notes", "Notes | Messages | Watchlist", "showmessageckey") };
        if (client)
        {
            moderation.Add(Link("prison", "Prison", "sendtoprison"));
            moderation.Add(Link("lobby", "Send back to Lobby", "sendbacktolobby"));
        }
        Row("moderation", moderation.ToArray());

        if (client)
        {
            double muted = d.Num("muted");
            var mutes = new List<UiNode> { Text("mute-label", "Mute:", bold: true) };
            foreach ((string text, int type) in Mutes)
                mutes.Add(Link("mute-" + text, text, "mute", ((int)muted & type) != 0 ? "red" : "blue", ("mute_type", type)));
            mutes.Add(Link("mute-all", "toggle all", "mute", ((int)muted & 16777215) != 0 ? "red" : "blue", ("mute_type", 16777215)));
            Row("mutes", mutes.ToArray());
        }

        Row("travel", Link("jumpto", "Jump to", "jumpto"), Link("getmob", "Get", "getmob"), Link("sendmob", "Send To", "sendmob"));
        Row("messages", Link("traitor", "Traitor panel", "traitor"), Link("narrateto", "Narrate to", "narrateto"),
            Link("subtle", "Subtle message", "subtlemessage"), Link("playsoundto", "Play sound to", "playsoundto"),
            Link("languagemenu", "Language Menu", "languagemenu"), Link("rpreminder", "Roleplay Reminder", "rpreminder"));

        if (client)
        {
            if (!newplayer)
            {
                lines.Add(Text("transform-label", "Transformation:", bold: true));
                Row("transform",
                    d.Truthy("observer") ? Text("is-ghost", "Ghost", bold: true) : Link("make-ghost", "Make Ghost", "simplemake", null, ("kind", "observer")),
                    d.Truthy("human") ? Text("is-human", "Human", bold: true) : Link("make-human", "Make Human", "simplemake", null, ("kind", "human")),
                    d.Truthy("monkey") ? Text("is-monkey", "Monkey", bold: true) : Link("make-monkey", "Make Monkey", "simplemake", null, ("kind", "monkey")),
                    d.Truthy("cyborg") ? Text("is-cyborg", "Cyborg", bold: true) : Link("make-cyborg", "Make Cyborg", "simplemake", null, ("kind", "robot")),
                    d.Truthy("ai") ? Text("is-ai", "AI", bold: true) : Link("make-ai", "Make AI", "makeai"));
            }

            lines.Add(Text("other-label", "Other actions:", bold: true));
            var other = new List<UiNode>();
            if (!newplayer)
            {
                other.Add(Link("forcespeech", "Forcesay", "forcespeech"));
                other.Add(Link("applyquirks", "Apply Client Quirks", "applyquirks"));
                other.Add(Link("tdome1", "Thunderdome 1", "tdome1"));
                other.Add(Link("tdome2", "Thunderdome 2", "tdome2"));
                other.Add(Link("tdomeadmin", "Thunderdome Admin", "tdomeadmin"));
                other.Add(Link("tdomeobserve", "Thunderdome Observer", "tdomeobserve"));
            }
            other.Add(Link("admincommend", "Commend Behavior", "admincommend"));
            Row("other", other.ToArray());
        }

        return c.Window(550, 540, d.Str("title"),
            new UiNode(UiKind.Section) { Key = "panel", Fill = true, Scrollable = true }.With(lines));
    }
}
