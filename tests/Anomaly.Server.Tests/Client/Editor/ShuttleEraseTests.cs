using System.IO;
using Anomaly.Client.Shared.Editor;
using Anomaly.Core.Tg;
using Xunit;

namespace Anomaly.Server.Tests.Client.Editor;

/// <summary>Erasing on a shuttle's map (docs/ai/specs/map-editor.md 5.17): what a tool takes away leaves tg's noop tile, whatever the file's default tile is.</summary>
public sealed class ShuttleEraseTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-shuttle-erase-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private EditorSession Open(string text)
    {
        Directory.CreateDirectory(_folder);
        string file = Path.Combine(_folder, "shuttle" + MapText.Extension);
        File.WriteAllText(file, text);
        return EditorSession.Open(file);
    }

    [Fact]
    public void A_converted_shuttle_whose_default_is_its_hull_erases_to_the_noop_tile()
    {
        // as tg's shuttles are converted: the most common tile, the hull wall, is the file's default
        using EditorSession session = Open("anomaly-map 1\nsize 3 1 1\nchunk 32\ndefault /turf/closed/wall/mineral/titanium | /area/shuttle/arrival\n\n[chunk 1 1 1]\n"
            + "1,1: /turf/template_noop | /area/template_noop\n2,1: /obj/docking_port/mobile/arrivals | /turf/open/floor/mineral/titanium | /area/shuttle/arrival\n");
        MapDocument map = session.Document;
        Assert.True(session.Template);
        Assert.Equal(EditorSession.NewShuttleMembers, map.Empty(1).Text);
        // the wall taken away leaves no part of the shuttle: the noop turf and the noop area
        Assert.Equal(EditorSession.NewShuttleMembers, MapEdits.Remove(map, map[3, 1, 1], 0, map.Empty(1)).Text);
    }

    [Fact]
    public void A_station_erases_to_its_default_tile()
    {
        using EditorSession session = Open("anomaly-map 1\nsize 2 1 1\nchunk 32\ndefault /turf/open/space/basic | /area/space\n\n[chunk 1 1 1]\n"
            + "2,1: /turf/closed/wall | /area/station/hallway\n");
        Assert.False(session.Template);
        Assert.Equal("/turf/open/space/basic | /area/station/hallway", MapEdits.Remove(session.Document, session.Document[2, 1, 1], 0, session.Document.Empty(1)).Text);
    }
}
