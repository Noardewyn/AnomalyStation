using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The client's Shuttle Manipulator and Config/Launch Supplypod windows.</summary>
public class AdminShuttleErtWindowsTests
{
    private readonly TguiLocalState _local = new();
    private readonly List<(string Action, string Params)> _acts = new();

    private TguiContext Context(string @interface, string json)
        => new(1, @interface, "w", 2, UiValue.FromJson(json), (a, p) => _acts.Add((a, p?.ToJson())), _local);

    // the innermost node of a key (a stack item and its button may share one)
    private static UiNode ByKey(UiNode tree, string key) => tree.Walk().Last(n => n.Key == key);

    [Fact]
    public void The_windows_are_registered()
    {
        foreach (string name in new[] { "ShuttleManipulator", "CentcomPodLauncher" })
            Assert.NotNull(TguiInterfaces.Find(name));
    }

    private const string ManipulatorJson = "{\"tabs\":[\"Status\",\"Templates\",\"Modification\"],"
        + "\"templates\":{\"emergency\":{\"port_id\":\"emergency\",\"templates\":[{\"name\":\"Box\",\"shuttle_id\":\"emergency_box\",\"port_id\":\"emergency\",\"description\":\"A box.\",\"admin_notes\":\"\"}]},"
        + "\"cargo\":{\"port_id\":\"cargo\",\"templates\":[{\"name\":\"Kilo\",\"shuttle_id\":\"cargo_kilo\",\"port_id\":\"cargo\",\"description\":\"\",\"admin_notes\":\"Careful.\"}]}},"
        + "\"templates_tabs\":[\"cargo\",\"emergency\"],"
        + "\"selected\":{\"name\":\"Box\",\"shuttle_id\":\"emergency_box\",\"port_id\":\"emergency\",\"description\":\"A box.\",\"admin_notes\":\"\"},"
        + "\"existing_shuttle\":{\"name\":\"Emergency Shuttle\",\"id\":\"emergency\",\"timer\":0,\"timeleft\":\"00:00\",\"can_fast_travel\":0,\"can_fly\":0,\"status\":\"Idle\"},"
        + "\"shuttles\":[{\"name\":\"Emergency Shuttle\",\"id\":\"emergency\",\"timer\":0,\"timeleft\":\"00:00\",\"can_fast_travel\":0,\"can_fly\":0,\"status\":\"Idle\"},"
        + "{\"name\":\"Cargo\",\"id\":\"cargo\",\"timer\":100,\"timeleft\":\"00:20\",\"can_fast_travel\":1,\"can_fly\":1,\"mode\":\"Igniting\",\"status\":\"Igniting\"}]}";

    [Fact]
    public void Shuttle_manipulator_lists_the_shuttles_and_sends_jump_fly_and_fast_travel()
    {
        UiNode tree = ShuttleManipulator.Render(Context("ShuttleManipulator", ManipulatorJson));
        Assert.Contains("Emergency Shuttle", tree.AllText());
        Assert.Contains("Cargo", tree.AllText());
        Assert.Contains("(00:20)", tree.AllText());

        ByKey(tree, "jump:cargo").OnClick();
        Assert.Equal(("jump_to", "{\"type\":\"mobile\",\"id\":\"cargo\"}"), _acts[0]);
        Assert.True(ByKey(tree, "fly:emergency").Disabled);
        ByKey(tree, "fly:cargo").OnClick();
        Assert.Equal(("fly", "{\"id\":\"cargo\"}"), _acts[1]);
        Assert.True(ByKey(tree, "fast_travel:cargo").Disabled == false);
        ByKey(tree, "fast_travel:cargo").OnClick();
        Assert.Equal(("fast_travel", "{\"id\":\"cargo\"}"), _acts[2]);
    }

    [Fact]
    public void Shuttle_manipulator_selects_a_template_and_loads_previews_and_replaces_it()
    {
        ByKey(ShuttleManipulator.Render(Context("ShuttleManipulator", ManipulatorJson)), "tab2").OnClick();
        UiNode templates = ShuttleManipulator.Render(Context("ShuttleManipulator", ManipulatorJson));
        // the first port's templates, then the other port by its tab
        Assert.Contains("Box", templates.AllText());
        ByKey(templates, "port:cargo").OnClick();
        Assert.Contains("Kilo", ShuttleManipulator.Render(Context("ShuttleManipulator", ManipulatorJson)).AllText());
        ByKey(templates, "port:emergency").OnClick();
        UiNode emergency = ShuttleManipulator.Render(Context("ShuttleManipulator", ManipulatorJson));
        Assert.Contains("Box", emergency.AllText());
        Assert.Equal("Selected", ByKey(emergency, "select:emergency_box").Text);
        ByKey(emergency, "select:emergency_box").OnClick();
        Assert.Equal(("select_template", "{\"shuttle_id\":\"emergency_box\"}"), _acts[0]);

        ByKey(emergency, "tab3").OnClick();
        UiNode modification = ShuttleManipulator.Render(Context("ShuttleManipulator", ManipulatorJson));
        Assert.Contains("Existing Shuttle: Emergency Shuttle", modification.AllText());
        foreach (string action in new[] { "load", "preview", "replace" })
        {
            ByKey(modification, action).OnClick();
            Assert.Equal((action, "{\"shuttle_id\":\"emergency_box\"}"), _acts[^1]);
        }
        ByKey(modification, "jump_existing").OnClick();
        Assert.Equal(("jump_to", "{\"type\":\"mobile\",\"id\":\"emergency\"}"), _acts[^1]);

        // no template selected: nothing to modify
        UiNode none = ShuttleManipulator.Render(Context("ShuttleManipulator", "{\"templates\":{},\"selected\":[],\"shuttles\":[]}"));
        Assert.DoesNotContain("Load", none.AllText());
    }

    private const string PodJson = "{\"bayNumber\":\"1\",\"oldArea\":null,\"picking_dropoff_turf\":0,\"customDropoff\":0,\"launchClone\":0,\"launchRandomItem\":0,\"launchChoice\":2,"
        + "\"explosionChoice\":0,\"damageChoice\":0,\"delays\":{\"1\":20,\"2\":4,\"3\":30,\"4\":30},\"rev_delays\":{\"1\":20,\"2\":4,\"3\":30,\"4\":30},\"custom_rev_delay\":0,"
        + "\"styleChoice\":\"standard\",\"effectShrapnel\":0,\"shrapnelType\":\"/obj/projectile/bullet/shrapnel\",\"shrapnelMagnitude\":3,\"effectStun\":0,\"effectBluespace\":1,"
        + "\"effectStealth\":0,\"effectQuiet\":0,\"effectMissile\":0,\"effectCircle\":0,\"effectBurst\":0,\"effectReverse\":0,\"create_sparks\":1,\"reverse_option_list\":{\"Mobs\":1},"
        + "\"effectTarget\":null,\"effectName\":0,\"effectAnnounce\":1,\"giveLauncher\":0,\"fallingSound\":0,\"landingSound\":0,\"openingSound\":0,\"leavingSound\":0,\"soundVolume\":80,"
        + "\"defaultSoundVolume\":80,\"mapRef\":\"admin_supplypod_bay_0x1_map\",\"mapFrom\":\"[0x2]\","
        + "\"podStyles\":[{\"id\":\"standard\",\"title\":\"Standard\",\"icon_state\":\"pod\"},{\"id\":\"bluespace\",\"title\":\"Advanced\",\"icon_state\":\"pod\"}]}";

    [Fact]
    public void Pod_launcher_sends_its_buttons_and_shows_the_pod_state()
    {
        UiNode tree = CentcomPodLauncher.Render(Context("CentcomPodLauncher", PodJson));

        // the state: a random turf of bay 1, the pod stays off (Pod Stays is on when bluespace is 0: here 1), sparks on, the standard style
        Assert.True(ByKey(tree, "launchRandomTurf").Selected);
        Assert.False(ByKey(tree, "launchAll").Selected);
        Assert.True(ByKey(tree, "create_sparks").Selected);
        Assert.False(ByKey(tree, "effectBluespace").Selected);
        Assert.True(ByKey(tree, "effectAnnounce").Selected == false);
        Assert.True(ByKey(tree, "bay:1").Selected);
        Assert.True(ByKey(tree, "style:standard").Selected);
        UiNode map = ByKey(tree, "map:admin_supplypod_bay_0x1_map");
        Assert.Equal("[0x2]", map.MapFrom);

        foreach (string action in new[] { "launchAll", "explosionCustom", "explosionBus", "damageCustom", "damageGib", "effectShrapnel", "effectStun", "effectBurst", "giveLauncher", "clearBay", "resetTiming" })
        {
            ByKey(tree, action).OnClick();
            Assert.Equal(action, _acts[^1].Action);
        }
        ByKey(tree, "bay:3").OnClick();
        Assert.Equal(("switchBay", "{\"bayNumber\":\"3\"}"), _acts[^1]);
        ByKey(tree, "style:bluespace").OnClick();
        Assert.Equal(("setStyle", "{\"style\":\"bluespace\"}"), _acts[^1]);
        ByKey(tree, "tab-pod").OnClick();
        Assert.Equal(("tabSwitch", "{\"tabIndex\":0}"), _acts[^1]);

        // a knob sends its timer and the seconds
        ByKey(tree, "knob:2").OnChange(1.5);
        Assert.Equal(("editTiming", "{\"reverse\":false,\"timer\":\"2\",\"value\":1.5}"), _acts[^1]);
        // a reverse pod shows its options and the reverse delays toggle works
        ByKey(tree, "effectReverse").OnClick();
        Assert.Equal("effectReverse", _acts[^1].Action);
        UiNode reverse = CentcomPodLauncher.Render(Context("CentcomPodLauncher", PodJson.Replace("\"effectReverse\":0", "\"effectReverse\":1")));
        ByKey(reverse, "option:Unanchored").OnClick();
        Assert.Equal(("reverseOption", "{\"reverseOption\":\"Unanchored\"}"), _acts[^1]);
        Assert.True(ByKey(reverse, "option:Mobs").Selected);
        ByKey(reverse, "pickDropoffTurf").OnClick();
        Assert.Equal("pickDropoffTurf", _acts[^1].Action);
    }

    [Fact]
    public void Pod_launcher_saves_a_preset_in_the_window_and_loads_it_back()
    {
        UiNode tree = CentcomPodLauncher.Render(Context("CentcomPodLauncher", PodJson));
        ByKey(tree, "new").OnClick();
        UiNode editing = CentcomPodLauncher.Render(Context("CentcomPodLauncher", PodJson));
        ByKey(editing, "presetName").OnInput("Loud");
        ByKey(CentcomPodLauncher.Render(Context("CentcomPodLauncher", PodJson)), "confirm").OnClick();

        UiNode saved = CentcomPodLauncher.Render(Context("CentcomPodLauncher", PodJson));
        Assert.Contains("Loud", saved.AllText());
        UiNode preset = saved.Walk().First(n => n.Key != null && n.Key.StartsWith("preset:", StringComparison.Ordinal));
        preset.OnDoubleClick();
        Assert.Equal("loadDataFromPreset", _acts[^1].Action);
        Assert.Contains("\"payload\":{", _acts[^1].Params);
        Assert.Contains("\"launchChoice\":2", _acts[^1].Params);

        // a name of blanks saves nothing
        ByKey(saved, "new").OnClick();
        ByKey(CentcomPodLauncher.Render(Context("CentcomPodLauncher", PodJson)), "presetName").OnInput("   ");
        ByKey(CentcomPodLauncher.Render(Context("CentcomPodLauncher", PodJson)), "confirm").OnClick();
        UiNode after = CentcomPodLauncher.Render(Context("CentcomPodLauncher", PodJson));
        Assert.Single(after.Walk(), n => n.Key != null && n.Key.StartsWith("preset:", StringComparison.Ordinal));
        Assert.Equal("#bf4040", CentcomPodLauncher.HueColor(0));
    }
}
