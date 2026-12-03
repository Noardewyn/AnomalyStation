using System.IO;
using System.Text.RegularExpressions;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>
/// The guidebook's own pages (docs/ai/specs/guidebook.md, "The port's own features"): the controls list exactly the game's actions and the
/// keys bound to them, under the preset in use with the changed keys marked; the maps list exactly the maps folder's maps; the settings list
/// the Settings window's rows; all of them sit under "This game" and are found by the search.
/// </summary>
public class GuidebookGeneratedTests
{
    private static readonly Regex Row = new(@"\[cell\](.*?)\[/cell\]\[cell\](.*?)\[/cell\]\[cell\](.*?)\[/cell\]", RegexOptions.Compiled);

    // the controls table's rows after its header: (action, keys, the preset's keys)
    private static List<(string Action, string Keys, string Preset)> ControlRows(GuidebookPage page)
    {
        string text = page.Sections.Single().Text;
        return Row.Matches(text).Select(m => (m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value)).Skip(1).ToList();
    }

    [Fact]
    public void Controls_list_every_action_with_the_keys_bound_to_it()
    {
        KeyBindings keys = KeyBindings.Defaults();
        List<(string Action, string Keys, string Preset)> rows = ControlRows(GuidebookGenerated.Controls(keys, ControlPreset.Default));
        PlayAction[] actions = Enum.GetValues<PlayAction>();
        Assert.Equal(actions.Length, rows.Count);
        for (int i = 0; i < actions.Length; i++)
        {
            Assert.Equal(GuidebookData.Escape(KeyBindings.TitleOf(actions[i])), rows[i].Action);
            IReadOnlyList<string> bound = keys.KeysOf(actions[i]);
            Assert.Equal(bound.Count == 0 ? "(unbound)" : string.Join(" / ", bound), rows[i].Keys);
            Assert.Equal("", rows[i].Preset); // nothing changed from the preset
        }
    }

    [Fact]
    public void Controls_name_the_preset_in_use_and_mark_the_keys_changed_from_it()
    {
        KeyBindings keys = KeyBindings.Defaults();
        string restStock = string.Join(" / ", keys.KeysOf(PlayAction.Rest));
        PlayAction? lost = keys.Bind(PlayAction.Rest, "U"); // U leaves the action that had it
        GuidebookPage page = GuidebookGenerated.Controls(keys, ControlPreset.Default);
        string text = page.Sections.Single().Text;
        Assert.Contains("[b]Preset:[/b] SS14-style", text);
        int expectedChanged = lost.HasValue ? 2 : 1;
        Assert.Contains("[b]Changed from the preset:[/b] " + expectedChanged, text);

        List<(string Action, string Keys, string Preset)> rows = ControlRows(page);
        (string _, string restKeys, string restPreset) = rows.Single(r => r.Action == KeyBindings.TitleOf(PlayAction.Rest));
        Assert.Equal("[b]U[/b] (changed)", restKeys);
        Assert.Equal(restStock, restPreset);
        Assert.Equal(expectedChanged, rows.Count(r => r.Keys.EndsWith("(changed)", StringComparison.Ordinal)));
        if (lost.HasValue)
            Assert.Equal("[b](unbound)[/b] (changed)", rows.Single(r => r.Action == GuidebookData.Escape(KeyBindings.TitleOf(lost.Value))).Keys);
    }

    [Fact]
    public void Controls_under_classic_tg_compare_with_classic_tgs_own_keys()
    {
        GuidebookPage stock = GuidebookGenerated.Controls(KeyBindings.ClassicTg(), ControlPreset.ClassicTg);
        Assert.Contains("[b]Preset:[/b] Classic tg", stock.Sections[0].Text);
        Assert.Contains("[b]Changed from the preset:[/b] 0", stock.Sections[0].Text);
        Assert.DoesNotContain("(changed)", stock.Sections[0].Text);

        // the default keys under the Classic tg preset differ wherever Classic tg moved a key
        GuidebookPage mixed = GuidebookGenerated.Controls(KeyBindings.Defaults(), ControlPreset.ClassicTg);
        int differing = Enum.GetValues<PlayAction>().Count(a => GuidebookGenerated.IsChanged(KeyBindings.Defaults(), KeyBindings.ClassicTg(), a));
        Assert.True(differing > 0);
        Assert.Equal(differing, ControlRows(mixed).Count(r => r.Keys.EndsWith("(changed)", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_keys_order_does_not_count_as_a_change()
    {
        KeyBindings stock = KeyBindings.Defaults(), own = KeyBindings.Defaults();
        own.Set(PlayAction.MoveForward, stock.KeysOf(PlayAction.MoveForward).Reverse().ToArray());
        Assert.False(GuidebookGenerated.IsChanged(own, stock, PlayAction.MoveForward));
        own.Set(PlayAction.MoveForward, "W");
        Assert.True(GuidebookGenerated.IsChanged(own, stock, PlayAction.MoveForward));
    }

    private static string MapsFolder =>
        GuidebookGenerated.FindMapsFolder(AppContext.BaseDirectory) ?? throw new InvalidOperationException("no maps/map_jsons above the tests");

    [Fact]
    public void Maps_list_exactly_the_maps_folders_maps_by_their_names()
    {
        // the server's Change Map choices: the map_jsons files by name, in ordinal order (ServerHost.Round.cs ChangeMap)
        string[] served = Directory.GetFiles(Path.Combine(MapsFolder, "map_jsons"), "*.json").Select(Path.GetFileNameWithoutExtension)
            .Order(StringComparer.Ordinal).ToArray();
        List<GuidebookMap> maps = GuidebookGenerated.ReadMaps(MapsFolder);
        Assert.Equal(served, maps.Select(m => m.Id));
        Assert.Contains(new GuidebookMap("metastation", "MetaStation"), maps);

        string text = GuidebookGenerated.Maps(maps).Sections.Single().Text;
        var rows = Regex.Matches(text, @"\[cell\](.*?)\[/cell\]\[cell\](.*?)\[/cell\]").Select(m => (m.Groups[1].Value, m.Groups[2].Value)).Skip(1).ToList();
        Assert.Equal(maps.Select(m => (m.Name, m.Id)), rows);
    }

    [Fact]
    public void A_map_json_without_a_readable_name_is_listed_by_its_file_name()
    {
        string folder = Path.Combine(Path.GetTempPath(), "anomaly-guidebook-maps-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "map_jsons"));
        try
        {
            File.WriteAllText(Path.Combine(folder, "map_jsons", "broken.json"), "{ not json");
            File.WriteAllText(Path.Combine(folder, "map_jsons", "Zeta.json"), "{\"map_name\": \"Zeta [Station]\"}");
            File.WriteAllText(Path.Combine(folder, "map_jsons", "alpha.json"), "{\"version\": 1}");
            Assert.Equal(new[] { new GuidebookMap("Zeta", "Zeta [Station]"), new GuidebookMap("alpha", "alpha"), new GuidebookMap("broken", "broken") },
                GuidebookGenerated.ReadMaps(folder));
            Assert.Contains("[cell]Zeta [lb]Station][/cell]", GuidebookGenerated.Maps(GuidebookGenerated.ReadMaps(folder)).Sections[0].Text); // escaped
            Assert.Empty(GuidebookGenerated.ReadMaps(Path.Combine(folder, "none")));
            Assert.Empty(GuidebookGenerated.ReadMaps(null));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Settings_have_a_section_per_tab_and_group_with_each_rows_name_and_range()
    {
        var settings = new List<GuidebookSetting>
        {
            new("Gameplay", "Camera", "Field of view", "50 deg to 110 deg, in steps of 1"),
            new("Gameplay", "Camera", "Head bob", "on or off"),
            new("Gameplay", "Highlights", "Names", "on or off"),
            new("Controls", "", "Mouse sensitivity", "1 to 60, in steps of 1"),
            new("Controls", "", "Control preset", "SS14-style (default) / Classic TG"),
        };
        GuidebookPage page = GuidebookGenerated.Settings(settings);
        Assert.Equal(new[] { ("Gameplay", 2), ("Camera", 3), ("Highlights", 3), ("Controls", 2) }, page.Sections.Select(s => (s.Heading, s.Level)));
        Assert.Equal("", page.Sections[0].Text);
        Assert.Equal("[table=2][cell]Field of view[/cell][cell]50 deg to 110 deg, in steps of 1[/cell][cell]Head bob[/cell][cell]on or off[/cell][/table]", page.Sections[1].Text);
        Assert.Contains("[cell]Control preset[/cell][cell]SS14-style (default) / Classic TG[/cell]", page.Sections[3].Text);
        Assert.Equal(page.Sections.Count, page.Sections.Select(s => s.Anchor).Distinct().Count());
        Assert.StartsWith(GuidebookGenerated.FootPrefix, page.Foot);
    }

    private static GuidebookData Wiki()
    {
        var index = new GuidebookIndex { Scraped = "2026-12-03", Groups = { "Guides" } };
        index.Pages.Add(new GuidebookPageInfo { Title = "Crowbar", File = "Crowbar", Group = "Guides", Modified = "2026-01-01" });
        var page = new GuidebookPage { Title = "Crowbar", Foot = "From the wiki" };
        page.Sections.Add(new GuidebookSection { Text = "A tool that opens doors." });
        return new GuidebookData(index, new List<GuidebookPage> { page });
    }

    [Fact]
    public void The_games_pages_follow_the_wikis_under_this_game_and_are_searched()
    {
        GuidebookData data = GuidebookGenerated.Add(Wiki(), new[]
        {
            GuidebookGenerated.Controls(KeyBindings.Defaults(), ControlPreset.Default),
            GuidebookGenerated.Maps(new List<GuidebookMap> { new("metastation", "MetaStation") }),
        });
        Assert.Equal(new[] { "Guides", GuidebookGenerated.Group }, data.Index.Groups);
        Assert.Equal(new[] { "Crowbar", "Controls", GuidebookGenerated.MapsTitle }, data.Index.Pages.Select(p => p.Title));
        Assert.False(GuidebookGenerated.IsGenerated(data.Index.Pages[0]));
        Assert.True(GuidebookGenerated.IsGenerated(data.Index.Pages[1]));
        Assert.True(GuidebookGenerated.IsGenerated(data.Index.Pages[2]));

        var search = new GuidebookSearch(data);
        Assert.Equal("Controls", data.Pages[search.Search("controls")[0].Page].Title);
        Assert.Equal("Controls", data.Pages[search.Search("swap hands")[0].Page].Title);
        Assert.Equal(GuidebookGenerated.MapsTitle, data.Pages[search.Search("metastation")[0].Page].Title);
    }

    [Fact]
    public void A_build_ships_the_wiki_folder_that_godot_leaves_unimported()
    {
        // the client reads the pages and pictures from the files (GuidebookWindow): Godot must not import the 4,273 pictures, and the export
        // copies the folder beside the build as it copies the tg icons (godot/tools/export-common.sh, copy_client_data)
        string data = GuidebookSearchTests.DataFolder;
        Assert.True(File.Exists(Path.Combine(data, ".gdignore")));
        string root = Path.GetFullPath(Path.Combine(data, "..", "..", ".."));
        string script = File.ReadAllText(Path.Combine(root, "godot", "tools", "export-common.sh"));
        Assert.Contains("cp -R \"$repo/godot/assets/tg-wiki\" \"$1/assets/tg-wiki\"", script, StringComparison.Ordinal);
        // D345: a build without the non-commercial assets leaves the folder out, as it does tg's non-commercial sounds
        string skip = script.Split('\n').Single(l => l.Contains("ANOMALY_SKIP_NC:-0", StringComparison.Ordinal) && l.Contains("then", StringComparison.Ordinal));
        Assert.Contains("rm -rf", skip, StringComparison.Ordinal);
        Assert.Contains("\"$1/assets/tg-wiki\"", skip, StringComparison.Ordinal);
        Assert.Contains("\"$1/assets/tg/sound-nc\"", skip, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_the_wiki_folder_the_games_own_pages_are_still_there()
    {
        string none = Path.Combine(Path.GetTempPath(), "anomaly-guidebook-none-" + Guid.NewGuid().ToString("N"));
        Assert.False(GuidebookData.Exists(none));
        Assert.False(GuidebookData.Exists(null));
        Assert.True(GuidebookData.Exists(GuidebookSearchTests.DataFolder));
        GuidebookData data = GuidebookGenerated.Add(GuidebookData.Empty(), new[] { GuidebookGenerated.Controls(KeyBindings.Defaults(), ControlPreset.Default) });
        Assert.Equal(new[] { GuidebookGenerated.Group }, data.Index.Groups);
        Assert.Equal("Controls", data.Pages[new GuidebookSearch(data).Search("controls")[0].Page].Title);
    }
}
