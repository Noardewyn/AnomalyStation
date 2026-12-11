using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.Tg.Boot;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Interface;

/// <summary>
/// SStitle (controllers/subsystem/title.dm): the round's title screen is one of the server's config title screens as tg picks them (not
/// "exclude", a map title only on its map), a PNG becoming the runtime image the clients draw, else tg's default title; the last round's
/// title is kept over the reboot for the splash.
/// </summary>
public class TitleScreenTests
{
    private static byte[] Png(uint rgba) => DmPng.Encode(2, 2, [rgba, rgba, rgba, rgba]);

    private static BootPieces Boot(ulong seed, string mapName, params (string Name, byte[] Bytes)[] images)
    {
        var w = new BootPieces(seed, notTranslatedThrows: false);
        foreach ((string name, byte[] bytes) in images)
            ((IDmFileSystem)w.Files).WriteBytes("config/title_screens/images/" + name, bytes);
        w.LoadConfig();
        Dm.@new<datum_controller_subsystem_mapping>();
        SSmapping.current_map = Dm.@new<datum_map_config>();
        SSmapping.current_map.map_name = mapName;
        return w;
    }

    private static datum_controller_subsystem_title Title()
    {
        var title = Dm.@new<datum_controller_subsystem_title>();
        Waiting.NoSleep(title.Initialize());
        return title;
    }

    [Fact]
    public void A_config_title_is_the_rounds_title_and_reaches_the_clients_as_a_runtime_image()
    {
        using BootPieces w = Boot(19169, "Box Station",
            ("station.png", Png(0xff0000ff)), ("exclude", []), ("Other Station+night.png", Png(0x00ff00ff)));
        datum_controller_subsystem_title title = Title();

        Assert.Same(title, SStitle);
        Assert.Equal("config/title_screens/images/station.png", title.file_path); // exclude and another map's title are never picked
        string path = title_screen_path();
        Assert.StartsWith(icon.RuntimePrefix, path);
        Assert.Equal(Png(0xff0000ff), DmWorldState.Current.RuntimeResources[path]);
        Assert.Equal(2f, title.icon.Width());
        Assert.Empty(w.Runtimes);
    }

    [Fact]
    public void A_map_title_is_picked_on_its_map_and_without_titles_tgs_default_is_drawn()
    {
        using (BootPieces w = Boot(19170, "Box Station", ("exclude", []), ("box station+dusk.png", Png(0x0000ffff))))
        {
            Assert.Equal("config/title_screens/images/box station+dusk.png", Title().file_path); // the map's name matched case-blind
            Assert.Empty(w.Runtimes);
        }
        using (BootPieces w = Boot(19171, "Box Station", ("exclude", []), ("blank.png", Png(0))))
        {
            datum_controller_subsystem_title title = Title();
            Assert.Equal("icons/runtime/default_title.dmi", title.file_path);
            Assert.Equal("icons/runtime/default_title.dmi", title_screen_path());
            Assert.Empty(w.Runtimes);
        }
    }

    [Fact]
    public void The_rounds_title_is_written_at_shutdown_and_read_once_by_the_next()
    {
        using BootPieces w = Boot(19172, "Box Station", ("station.png", Png(0xff0000ff)));
        datum_controller_subsystem_title title = Title();
        Waiting.NoSleep(title.Shutdown());
        Assert.Equal("config/title_screens/images/station.png", w.Files.ReadText("data/previous_title.dat"));

        var next = Dm.@new<datum_controller_subsystem_title>(); // a new SStitle takes the old one's over (Recover)
        Assert.Equal(title.file_path, next.file_path);
        next.file_path = null;
        Waiting.NoSleep(next.Initialize());
        Assert.False(w.Files.Exists("data/previous_title.dat"));
        Assert.Empty(w.Runtimes);
    }
}
