using System.IO;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// What a round keeps for the next one, through the real server with a persistence folder: a player drops money into a piggy bank and
/// frames a photo she took; the round ends, the server reboots into the next round, and the piggy bank and the frame of the same
/// persistence ids find the money and the photo again. The folder holds tg's files: piggy_banks.json, photo_frames.json, the picture
/// log's PNG and its metadata; a painting saved before the reboot is in the next round's catalogue, its PNG beside it.
/// </summary>
public sealed class PersistenceGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-persistence-" + Guid.NewGuid().ToString("N"));

    public PersistenceGameplayTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void In(RealHeadlessWorld w, Action f)
    {
        using (w.World.Enter())
            f();
    }

    private static void RunUntil(RealHeadlessWorld w, Func<bool> until, int maxTicks, string what)
    {
        for (int i = 0; i < maxTicks && !until(); i++)
            w.Run(1);
        Assert.True(until(), what + "\n" + string.Join("\n", w.Err.ToString().Split('\n').Take(12)));
    }

    private static byte[] Png(int width, int height)
    {
        var rgba = new uint[width * height];
        for (int i = 0; i < rgba.Length; i++)
            rgba[i] = 0x996633FFu ^ (uint)(i * 2654435761u & 0xFFFFFF00u);
        return DmPng.Encode(width, height, rgba);
    }

    [Fact]
    public void Money_in_a_piggy_bank_and_a_framed_photo_are_back_in_the_next_round()
    {
        var config = new ServerConfig { Seed = 18580, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, DevCommands = true, PersistenceSavesFolder = _folder };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18580, TimeoutSteps = 8000 }, config, strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var me = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(Second);

        // her piggy bank takes a holochip; her camera's photo goes into the frame
        obj_item_piggy_bank piggy = null;
        float saved = 0;
        obj_item_camera camera = null;
        obj_structure_sign_picture_frame frame = null;
        In(w, () =>
        {
            piggy = Dm.@new<obj_item_piggy_bank_museum>(me.loc); // the museum's, with tg's persistence id
            frame = Dm.@new<obj_structure_sign_picture_frame>(me.loc);
            frame.persistence_id = "alices_frame";
            camera = Dm.@new<obj_item_camera>(me.loc);
            camera.can_customise = FALSE;
            var chip = Dm.@new<obj_item_holochip>(me.loc, 250);
            Waiting.NoSleep(me.put_in_active_hand(chip));
            Assert.Equal(ITEM_INTERACT_SUCCESS, Waiting.NoSleep(piggy.item_interaction(me, chip)));
            saved = Dm.num(piggy.calculate_dosh_amount());
            Waiting.NoSleep(me.put_in_active_hand(camera));
            camera.attempt_picture(locate(me.x + 2, me.y, me.z) as turf, me);
        });
        w.Run(Second);
        Assert.True(alice.Client.TryTakePhotoRequest(out PhotoRequestMessage request), "her client is asked for the shot");
        byte[] png = Png(request.Width, request.Height);
        alice.Client.SendPhoto(request.Id, png);
        w.Run(Second);
        string id = In(w, () =>
        {
            var photo = Dm.each<obj_item_photo>().Single();
            Assert.NotNull(photo.picture.picture_image);
            Waiting.NoSleep(me.dropItemToGround(camera));
            Waiting.NoSleep(me.put_in_active_hand(photo));
            Assert.Equal(ITEM_INTERACT_SUCCESS, Waiting.NoSleep(frame.item_interaction(me, photo)));
            return Dm.str(photo.picture.id);
        });
        Assert.StartsWith("L_", id);
        // a painting in the paintings' catalogue: tg's paintings.json and its PNG in the same folder
        In(w, () =>
        {
            var painting = Dm.@new<datum_painting>();
            painting.md5 = "0123456789abcdef0123456789abcdef";
            painting.title = "Shift Change";
            painting.tags = Dm.list("library");
            painting.width = 11f;
            painting.height = 11f;
            SSpersistent_paintings.paintings.Add(painting);
            DmWorldState.Current.Files.WriteBytes(Dm.text("data/paintings/images/[].png", painting.md5), Png(11, 11));
            SSpersistent_paintings.save_to_file();
        });

        // the round ends (tg's End Round): the round-end callbacks and SSpersistence save; then the reboot into the next round
        In(w, () => SSticker.force_ending = FORCE_END_ROUND);
        RunUntil(w, () => In(w, () => Dm.eq(SSticker.current_state, GAME_STATE_FINISHED)), 30 * Second, "the round ended");
        RunUntil(w, () => File.Exists(Path.Combine(_folder, "RecentMaps.json")), 30 * Second, "SSpersistence saved at the round's end");
        w.Run(2); // a json_database writes its file on the next tick's timer
        Assert.True(File.Exists(Path.Combine(_folder, "piggy_banks.json")), "the piggy banks are in the folder");
        Assert.Contains("museum_piggy", File.ReadAllText(Path.Combine(_folder, "piggy_banks.json")));
        Assert.True(File.Exists(Path.Combine(_folder, "photo_frames.json")), "the frames are in the folder");
        Assert.True(Directory.Exists(Path.Combine(_folder, "picture_logs")), "the photo's log is in the folder");
        Assert.True(File.Exists(Path.Combine(_folder, "paintings.json")), "the paintings are in the folder");
        Assert.True(File.Exists(Path.Combine(_folder, "rounds_since_delamination.txt")), "the counters stay at the folder's root");
        Assert.Contains("data", File.ReadAllText(Path.Combine(_folder, "RecentMaps.json")));
        if (w.Host.Restarts == 0)
            alice.Session.DevCommand("reboot now");
        RunUntil(w, () => w.Host.Restarts == 1, 10 * Second, "the server rebooted into the next round");
        RunUntil(w, () => In(w, () => SSpersistence != null && Dm.truthy(SSpersistence.initialized) && Dm.truthy(SSatoms.initialized)), 60 * Second, "the next round set up");
        w.Run(Second);

        // the next round: the same piggy bank and frame find what she left
        In(w, () =>
        {
            turf spot = locate(5, 5, 1) as turf;
            var piggy2 = Dm.@new<obj_item_piggy_bank_museum>(spot);
            Assert.Equal(saved + piggy2.initial_value, Dm.num(piggy2.calculate_dosh_amount())); // last round's money and this round's

            var frame2 = Dm.@new<obj_structure_sign_picture_frame>(spot);
            frame2.persistence_id = "alices_frame";
            frame2.persistence_load();
            var framed = Assert.IsType<obj_item_photo_old>(frame2.framed);
            Assert.Equal(id, Dm.str(framed.picture.id));
            Assert.Equal(png, DmWorldState.Current.Files.ReadBytes(Dm.str(framed.picture.logpath)));

            var painting = Dm.each<datum_painting>(SSpersistent_paintings.paintings).Single(p => Dm.eq(p.md5, "0123456789abcdef0123456789abcdef"));
            Assert.Equal("Shift Change", Dm.str(painting.title));
            Assert.NotNull(painting.get_icon());
        });
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Theory]
    [InlineData("data/piggy_banks.json", "piggy_banks.json")]
    [InlineData("data/photo_frames.json.savebac", "photo_frames.json.savebac")]
    [InlineData("data/paintings/images/abc.png", "paintings/images/abc.png")]
    [InlineData("data/picture_logs/2026/12/10/round-3/1.png", "picture_logs/2026/12/10/round-3/1.png")]
    [InlineData("data/engravings/prisoner_tattoos.json", "engravings/prisoner_tattoos.json")]
    [InlineData("data/persistence/rounds_since_delamination.txt", "rounds_since_delamination.txt")]
    [InlineData("data/paintings_migration_backup_0.json", "paintings_migration_backup_0.json")]
    [InlineData("data/RandomizedChemRecipes.json", "RandomizedChemRecipes.json")]
    [InlineData("data/custom_outfits.json", "custom_outfits.json")]
    [InlineData("data/player_saves/a/alice/preferences.json", null)]
    [InlineData("data/player_saves/a/alice/scars.sav", null)] // the scars stay with the character's savefiles
    [InlineData("data/logs/round-1/game.log", null)]
    [InlineData("config/config.txt", null)]
    [InlineData("data/other.json", null)]
    public void The_persistence_folder_holds_tgs_persistence_files_and_nothing_else(string path, string inFolder)
        => Assert.Equal(inFolder, PersistenceFiles.FolderPath(path));
}
