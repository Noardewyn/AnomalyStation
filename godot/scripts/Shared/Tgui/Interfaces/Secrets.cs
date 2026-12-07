using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/Secrets.jsx: the Secrets Panel, from /datum/secrets_menu's
// ui_data (secrets.dm:36): the four tabs with every button of tg's. The layout is one column of buttons for a tab (tg's rows of
// fixed-width buttons); a button whose system the server has not translated answers with a message to the admin. Original copyright
// and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class Secrets
{
    private const int Debugging = 1, Helpful = 2, Fun = 3, FunForYou = 4;

    // tg: Secrets.jsx:16 TAB2NAME
    private static (string Title, string Blurb, double Gauge) TabInfo(int tab) => tab switch
    {
        Debugging => ("Debugging", "Where useless shit goes to die", 5),
        Fun => ("Fun", "How I ran an \"\"\"event\"\"\"", 75),
        FunForYou => ("Only Fun For You", "How I spent my last day adminning", 95),
        _ => ("Helpful", "Where fuckwits put logging", 25),
    };

    // the buttons of each tab as (action, text, icon), in tg's order
    private static (string Action, string Text, string Icon)[] Buttons(int tab) => tab switch
    {
        // tg: Secrets.jsx:41
        Debugging => new[]
        {
            ("maint_access_engiebrig", "Change all maintenance doors to engie/brig access only", "question"),
            ("maint_access_brig", "Change all maintenance doors to brig access only", "question"),
            ("infinite_sec", "Remove cap on security officers", "question"),
        },
        // tg: Secrets.jsx:92
        Fun => new[]
        {
            ("makeNerd", "Make N.E.R.D.", "robot"), ("ctf_instagib", "CTF Instagib Mode", "flag"), ("mass_heal", "Mass Heal everyone", "plus"),
            ("power", "All areas powered", "bolt"), ("unpower", "All areas unpowered", "moon"), ("quickpower", "recharge SMESs", "plug"),
            ("anon_name", "Anonymous Names", "user-ninja"), ("tripleAI", "Triple AI mode", "robot"), ("onlyone", "THERE CAN ONLY BE-", "bullhorn"),
            ("guns", "Summon Guns", "grin-beam-sweat"), ("magic", "Summon Magic", "magic"), ("events", "Summon Events", "meteor"),
            ("eagles", "Egalitarian Station", "hammer"), ("send_shuttle_back", "Send Shuttle Back", "house"), ("ore_vents", "Tap Ore Vents", "oil-well"),
            ("customportal", "Custom Portal Storm", "bullseye"), ("changebombcap", "Change Bomb Cap", "bomb"), ("department_cooldown_override", "Dpt Order Cooldown", "dollar-sign"),
        },
        // tg: Secrets.jsx:342
        FunForYou => new[]
        {
            ("antag_all", "Everyone is the antag", "user-secret"), ("massbraindamage", "Everyone gets brain damage", "brain"),
            ("allspecies", "Change everyone's species", "hand-lizard"), ("monkey", "Change everyone to monkeys", "paw"),
            ("floorlava", "The floor is lava! (DANGEROUS: extremely lame)", "fire"), ("anime", "Chinese Cartoons! (DANGEROUS: no going back, also fuck you)", "fire"),
            ("masspurrbation", "Mass Purrbation", "cat"), ("massremovepurrbation", "Cure Purrbation", "user"),
            ("cascade", "CASCAAADE", "explosion"), ("meteormode", "Toggle Meteor Mode", "burst"),
            ("massimmerse", "Fully Immerse Everyone", "flushed"), ("unmassimmerse", "Shatter the Immersion", "sync-alt"),
            ("towerOfBabel", "Tower of Babel", "comment-slash"), ("cureTowerOfBabel", "Undo Tower of Babel", "comment"),
        },
        // tg: Secrets.jsx:107
        _ => new[]
        {
            ("clear_virus", "Cure all diseases", "plus"), ("virus", "Trigger Outbreak", "biohazard"), ("fix_gravity", "Fix station gravity", "plane-slash"),
            ("blackout", "Break all lights", "grin-beam-sweat"), ("whiteout", "Fix all lights", "magic"),
            ("list_bombers", "List Bombers", "bomb"), ("list_signalers", "List Signalers", "signal"), ("list_lawchanges", "List laws", "robot"),
            ("manifest", "Show Manifest", "address-book"), ("dna", "Show DNA", "dna"), ("fingerprints", "Show Fingerprints", "fingerprint"),
            ("ctfbutton", "Toggle CTF", "flag"), ("tdomereset", "Reset Thunderdome", "sync-alt"),
            ("set_name", "Rename Station", "pencil-alt"), ("reset_name", "Default Station Name", "eraser"),
            ("moveferry", "Move the CentCom ferry", "ship"), ("togglearrivals", "Toggle the arrivals shuttle", "plane-arrival"), ("movelaborshuttle", "Move the labor shuttle", "truck"),
        },
    };

    // tg: Secrets.jsx:531
    public static UiNode Render(TguiContext c)
    {
        bool isFunmin = c.Data.Truthy("is_funmin");
        bool isDebugger = c.Data.Truthy("is_debugger");
        int tabIndex = c.UseState("tabIndex", Helpful);
        (string title, string blurb, double gauge) = TabInfo(tabIndex);

        UiNode TabButton(int index, string text, string icon, bool disabled) => new UiNode(UiKind.Button)
        {
            Key = text,
            Text = text,
            Icon = icon,
            Disabled = disabled,
            Selected = tabIndex == index,
            OnClick = () => c.SetState("tabIndex", index),
        };

        UiNode Act(string action, string text, string icon) => new UiNode(UiKind.StackItem) { Key = action }.With(
            new UiNode(UiKind.Button) { Key = action, Text = text, Icon = icon, Fluid = true, Color = tabIndex == Debugging ? "average" : null, OnClick = () => c.Act(action) });

        var rows = new List<UiNode>();
        foreach ((string action, string text, string icon) in Buttons(tabIndex))
            rows.Add(Act(action, text, icon));

        // tg's theme="admin": the kit's default theme
        return c.Window(500, 520, "Secrets Panel",
            new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "head" }.With(
                    new UiNode(UiKind.Section)
                    {
                        Title = "Secrets",
                        Buttons = new UiNode(UiKind.Fragment).With(
                            new UiNode(UiKind.Button) { Key = "admin_log", Text = "Admin Log", Icon = "address-card", OnClick = () => c.Act("admin_log") },
                            new UiNode(UiKind.Button) { Key = "show_admins", Text = "Show Admins", Icon = "eye", OnClick = () => c.Act("show_admins") }),
                    }.With(
                        new UiNode(UiKind.NoticeBox) { Color = "black", Text = "\"The first rule of adminbuse is: you don't talk about the adminbuse.\"" },
                        new UiNode(UiKind.Stack) { Key = "tabs" }.With(
                            new UiNode(UiKind.StackItem) { Key = "debugging" }.With(TabButton(Debugging, "Debugging", "glasses", !isDebugger)),
                            new UiNode(UiKind.StackItem) { Key = "helpful" }.With(TabButton(Helpful, "Helpful", "check-circle", false)),
                            new UiNode(UiKind.StackItem) { Key = "fun" }.With(TabButton(Fun, "Fun", "smile", !isFunmin)),
                            new UiNode(UiKind.StackItem) { Key = "funforyou" }.With(TabButton(FunForYou, "Only Fun For You", "smile-wink", !isFunmin)),
                            new UiNode(UiKind.StackItem) { Key = "gauge" }.With(
                                new UiNode(UiKind.LabeledControls).With(
                                    new UiNode(UiKind.LabeledControl) { Label = "Chances of admin complaint", MinWidth = "66px" }.With(
                                        new UiNode(UiKind.RoundGauge)
                                        {
                                            Key = "complaint",
                                            Size = 2,
                                            Value = gauge,
                                            MinValue = 0,
                                            MaxValue = 100,
                                            AlertAfter = 70,
                                            Ranges = new[] { ("good", -2.0, 25.0), ("average", 25.0, 75.0), ("bad", 75.0, 100.0) },
                                            Format = value => value.ToString("0") + "%",
                                        })))))),
                new UiNode(UiKind.StackItem) { Key = "tab", Grow = 1 }.With(
                    new UiNode(UiKind.Section) { Title = title + " Or: " + blurb, Fill = true, Scrollable = true }.With(
                        new UiNode(UiKind.Stack) { Vertical = true }.With(rows)))));
    }
}
