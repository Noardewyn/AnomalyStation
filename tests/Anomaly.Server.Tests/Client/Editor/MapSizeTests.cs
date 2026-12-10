using System.IO;
using Anomaly.Client.Shared.Editor;
using Anomaly.Core.Tg;

namespace Anomaly.Server.Tests.Client.Editor;

/// <summary>An open map's size changed in the map editor (docs/ai/specs/map-editor.md 5.26): the levels' traits move with their levels, in one undo step.</summary>
public sealed class MapSizeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "anomaly-size-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void LevelsAddedAboveGetOpenSpaceAndTheirTraitsAndUndoGivesTheMapBack()
    {
        using EditorSession session = EditorSession.New(Path.Combine(_root, "station.as3dmap"), 4, 4, 2);
        MapDocument map = session.Document;
        Assert.Equal("\"" + EditorSession.OpenSpace + "\"", session.LevelTrait(2, "Baseturf"));
        Assert.False(session.Stale);
        Assert.False(session.Settings.RandomDirt); // a new map's grime is the mapper's to place

        session.Resize(west: 0, east: 0, south: 0, north: 0, below: 0, above: 1);
        Assert.Equal(3, map.Levels);
        Assert.True(session.Stale);
        Assert.Equal("\"" + EditorSession.OpenSpace + "\"", session.LevelTrait(3, "Baseturf"));
        Assert.Equal(EditorSession.OpenSpace, MapEdits.TurfOf(map[1, 1, 3]));
        Assert.Equal(EditorSession.OpenSpace, MapEdits.TurfOf(map.Empty(3))); // the new level's empty tile is its base turf

        // a session reopened for the new size keeps the document, its history and the json
        using EditorSession next = session.Reopened();
        Assert.Same(map, next.Document);
        Assert.False(next.Stale);
        Assert.Equal("\"" + EditorSession.OpenSpace + "\"", next.LevelTrait(3, "Baseturf"));

        Assert.True(map.Undo());
        Assert.Equal(2, map.Levels);
        Assert.True(next.Stale);
        Assert.Null(next.LevelTrait(3, "Baseturf"));
        Assert.Equal("\"" + EditorSession.OpenSpace + "\"", next.LevelTrait(2, "Baseturf"));
    }

    [Fact]
    public void ALevelAddedBelowMovesTheTraitsUpAndTheLowestTakenAwayMovesThemDown()
    {
        using EditorSession session = EditorSession.New(Path.Combine(_root, "station.as3dmap"), 4, 4, 2);
        session.Resize(0, 0, 0, 0, below: 1, above: 0);
        Assert.Equal(3, session.Document.Levels);
        Assert.Null(session.LevelTrait(1, "Baseturf"));
        Assert.Null(session.LevelTrait(2, "Baseturf"));
        Assert.Equal("\"" + EditorSession.OpenSpace + "\"", session.LevelTrait(3, "Baseturf"));
        Assert.Equal(EditorSession.OpenSpace, MapEdits.TurfOf(session.Document[1, 1, 3]));

        session.Resize(0, 0, 0, 0, below: -2, above: 0);
        Assert.Equal(1, session.Document.Levels);
        Assert.Equal("\"" + EditorSession.OpenSpace + "\"", session.LevelTrait(1, "Baseturf"));
    }

    [Fact]
    public void ColumnsAddedWestMoveWhatStandsEastAndAShuttleGetsItsNoopTiles()
    {
        using EditorSession shuttle = EditorSession.New(Path.Combine(_root, "shuttle.as3dmap"), 3, 3, 1, EditorSession.NewShuttleMembers);
        MapDocument map = shuttle.Document;
        MapModel floor = map.Model("/turf/open/floor/iron | /area/shuttle");
        map.Edit("floor", new[] { (1, 1, 1, floor) });
        shuttle.Resize(west: 2, east: 0, south: 0, north: 0, below: 0, above: 0);
        Assert.Equal(5, map.Width);
        Assert.Same(floor, map[3, 1, 1]);
        Assert.Equal("/turf/template_noop", MapEdits.TurfOf(map[1, 1, 1]));
        Assert.Null(shuttle.LevelTrait(1, "Baseturf"));
    }
}
