using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// NtOS's image files (image_file.dm): a photo scanned into a PDA becomes a PNG file, which waits for the picture's image while the
/// photographer's client renders it; the file manager copies it to a disk and prints it on photo paper, the photo's own picture when it is
/// printed whole or a white printout with the image laid on it at an offset (file_browser.dm). The camera app takes, saves and prints a
/// picture (camera.dm), the messenger attaches a stored photo (messenger_program.dm:308), the restock tracker lists the vending machines that need a restock (restock_tracker.dm), and a record made from a
/// photo shows the photo in the records console's preview (records.dm:137).
/// </summary>
public class NtosImageFileTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(12, 9, seed: seed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.In(() => (get_area(locate(4, 4, 1)) as area).requires_power = FALSE);
        r.Step(Second);
        return (r, bob);
    }

    private static object Act(AudioRoom r, mob user, datum_computer_file_program program, string action, params (string Key, object Value)[] args) => Act(r, user, program, null, action, args);

    // tg's NtOS app acts come through the computer's open window: an app whose ui_act calls its parent needs one (the camera)
    private static object Act(AudioRoom r, mob user, datum_computer_file_program program, datum_tgui ui, string action, params (string Key, object Value)[] args) => r.In(() =>
    {
        DmList @params = Dm.list();
        foreach (var (key, value) in args)
            @params[key] = value;
        World w = World.Current;
        object caller = w.usr;
        w.usr = user;
        try
        {
            return Waiting.NoSleep(program.ui_act(action, @params, ui));
        }
        finally
        {
            w.usr = caller;
        }
    });

    private static T Install<T>(AudioRoom r, obj_item_modular_computer computer) where T : datum_computer_file_program => r.In(() =>
    {
        T app = Dm.each<T>(computer.stored_files).FirstOrDefault();
        if (app != null)
            return app;
        app = Dm.@new<T>();
        Assert.True(Dm.truthy(computer.store_file(app)));
        return app;
    });

    private static byte[] Png(int width, int height)
    {
        var rgba = new uint[width * height];
        for (int i = 0; i < rgba.Length; i++)
            rgba[i] = 0x204080FFu + (uint)(i % 5 << 24);
        return DmPng.Encode(width, height, rgba);
    }

    private static (int W, int H, uint[] Rgba) Pixels(icon image)
    {
        string path = Dm.str((image.dm_file as DmResource)?.Path);
        Assert.True(DmWorldState.Current.RuntimeResources.TryGetValue(path, out byte[] png), path + " is a runtime PNG");
        return DmPng.Decode(png);
    }

    private static (obj_item_photo Photo, PhotoRequest Request) Shoot(AudioRoom r, mob_living_carbon_human who, int x, int y)
    {
        var camera = r.In(() => Dm.@new<obj_item_camera>(who.loc));
        var before = r.In(() => Dm.each<obj_item_photo>().ToList());
        r.In(() =>
        {
            camera.can_customise = FALSE;
            Waiting.NoSleep(who.put_in_active_hand(camera));
            who.client.dm_photo_requests.Clear();
        });
        r.Command(() => camera.attempt_picture(locate(x, y, 1), who));
        r.Step(Second);
        return r.In(() =>
        {
            Assert.Single(who.client.dm_photo_requests);
            var photo = Dm.each<obj_item_photo>().Single(p => !before.Contains(p));
            qdel(camera);
            return (photo, who.client.dm_photo_requests[0]);
        });
    }

    [Fact]
    public void AScannedPhotoWaitsForItsImageThenGoesToADiskAndPrintsAsTheSamePicture()
    {
        var (r, bob) = Room(16201);
        var (photo, request) = Shoot(r, bob, 6, 4);
        var pda = r.In(() => Dm.@new<obj_item_modular_computer_pda_crew_assistant>(bob.loc));
        var files = Install<datum_computer_file_program_filemanager>(r, pda);

        // the photo is scanned before its image came: the file takes tg's name now and waits for the image
        Assert.Equal(ITEM_INTERACT_SUCCESS, r.In(() => Waiting.NoSleep(pda.item_interaction(bob, photo))));
        var file = r.In(() => Dm.each<datum_computer_file_image>(pda.stored_files).Single());
        r.In(() =>
        {
            Assert.Null(file.stored_icon);
            Assert.StartsWith(Dm.str(photo.picture.picture_name) + " (", Dm.str(file.filename));
            Assert.Same(photo.picture, file.source_photo_or_painting);
            Assert.Null(file.get_image_ref());
        });

        // a print of an image still coming is refused
        r.In(() => pda.stored_paper = 5);
        Act(r, bob, files, "PRG_print", ("name", r.In(() => file.filename)), ("width", 192), ("height", 192), ("offsetX", 0), ("offsetY", 0), ("typepath", "/obj/item/photo"));
        Assert.Equal(5f, r.In(() => Dm.num(pda.stored_paper)));

        r.In(() =>
        {
            Assert.Null(PhotoSeam.Develop(bob.client, request.Id, Png(192, 192)));
            Assert.Same(photo.picture.picture_image, file.stored_icon);
            Assert.NotNull(file.image_name);
            Assert.NotNull(file.ref_appearance);
            Assert.Equal(photo.picture.picture_image.dm_resource(), file.get_image_ref());
            Assert.Null(photo.picture.dm_awaiting_files);
        });

        // the file manager copies it to a disk and prints it from there: printed whole, the photo is the source's own picture
        var disk = r.In(() => Dm.@new<obj_item_disk_computer>(pda));
        r.In(() => pda.inserted_disk = disk);
        Act(r, bob, files, "PRG_copytousb", ("name", r.In(() => file.filename)));
        var copy = r.In(() => Dm.each<datum_computer_file_image>(disk.stored_files).Single());
        r.In(() =>
        {
            Assert.NotSame(file, copy);
            Assert.Same(file.stored_icon, copy.stored_icon);
            Assert.Same(photo.picture, copy.source_photo_or_painting);
        });

        // only the print type's own item: canvas paper for a photo size is refused
        Act(r, bob, files, "PRG_usbprint", ("name", r.In(() => copy.filename)), ("width", 192), ("height", 192), ("offsetX", 0), ("offsetY", 0), ("typepath", "/obj/item/canvas"));
        Assert.Equal(5f, r.In(() => Dm.num(pda.stored_paper)));

        var before = r.In(() => Dm.each<obj_item_photo>().ToList());
        Act(r, bob, files, "PRG_usbprint", ("name", r.In(() => copy.filename)), ("width", 192), ("height", 192), ("offsetX", 0), ("offsetY", 0), ("typepath", "/obj/item/photo"));
        r.In(() =>
        {
            Assert.Equal(4f, Dm.num(pda.stored_paper));
            var printed = Dm.each<obj_item_photo>().Single(p => !before.Contains(p));
            Assert.Same(photo.picture, printed.picture);
            Assert.True(Dm.truthy(bob.is_holding(printed)));
        });
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/machines/printer.ogg");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void APrintOnLargerPaperIsAWhitePrintoutWithTheImageAtItsOffset()
    {
        var (r, bob) = Room(16202);
        var (photo, request) = Shoot(r, bob, 6, 4);
        r.In(() => Assert.Null(PhotoSeam.Develop(bob.client, request.Id, Png(192, 192))));
        var pda = r.In(() => Dm.@new<obj_item_modular_computer_pda_crew_assistant>(bob.loc));
        var files = Install<datum_computer_file_program_filemanager>(r, pda);
        r.In(() => Waiting.NoSleep(pda.item_interaction(bob, photo)));
        var file = r.In(() => Dm.each<datum_computer_file_image>(pda.stored_files).Single());
        r.In(() => pda.stored_paper = 3);

        // the window's print types: canvases at their size and photo paper at each focal length (1, 3, 5, 7 m at 64 pixels a metre)
        r.In(() =>
        {
            DmList data = Waiting.NoSleep(files.ui_static_data(bob)) as DmList;
            var types = Dm.each<DmList>(data["printTypes"] as DmList).ToList();
            Assert.Contains(types, t => Dm.eq(t["displayText"], "Photo Paper (5m focal length)") && Dm.eq(t["width"], 320));
            Assert.DoesNotContain(types, t => Dm.str(t["displayText"]).StartsWith("Canvas (", StringComparison.Ordinal)); // a console's only
        });

        // an offset outside the paper is refused
        Act(r, bob, files, "PRG_print", ("name", r.In(() => file.filename)), ("width", 320), ("height", 320), ("offsetX", 200), ("offsetY", 0), ("typepath", "/obj/item/photo"));
        Assert.Equal(3f, r.In(() => Dm.num(pda.stored_paper)));

        var before = r.In(() => Dm.each<obj_item_photo>().ToList());
        Act(r, bob, files, "PRG_print", ("name", r.In(() => file.filename)), ("width", 320), ("height", 320), ("offsetX", 64), ("offsetY", 32), ("typepath", "/obj/item/photo"));
        r.In(() =>
        {
            Assert.Equal(2f, Dm.num(pda.stored_paper));
            var printed = Dm.each<obj_item_photo>().Single(p => !before.Contains(p));
            Assert.NotSame(photo.picture, printed.picture);
            Assert.Same(printed.picture, file.source_photo_or_painting); // tg: the file now backs the printout's picture
            Assert.Equal(Dm.str(file.filename), Dm.str(printed.picture.picture_name));
            Assert.Equal("A printout of a digital image.", Dm.str(printed.picture.picture_desc));
            Assert.Equal((160f, 160f), (Dm.num(printed.picture.psize_x), Dm.num(printed.picture.psize_y))); // 5 tiles at tg's 32 pixels
            var (w, h, paper) = Pixels(printed.picture.picture_image);
            var (_, _, source) = Pixels(photo.picture.picture_image);
            Assert.Equal((320, 320), (w, h));
            Assert.Equal(0xFFFFFFFFu, paper[0]); // white paper at the top left
            Assert.Equal(0xFFFFFFFFu, paper[319 * w + 10]); // and under the image's lower left (it starts 32 pixels up)
            // the image's lower left pixel lands 64 right and 32 up: the paper's row 287 from the top is the image's bottom row
            Assert.Equal(source[191 * 192 + 0], paper[287 * w + 64]);
            Assert.Equal(source[0 * 192 + 191], paper[(287 - 191) * w + 64 + 191]);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheCameraAppTakesAPictureSavesItAndPrintsIt()
    {
        var (r, bob) = Room(16203);
        var pda = r.In(() => Dm.@new<obj_item_modular_computer_pda_crew_assistant>(bob.loc));
        var camera = Install<datum_computer_file_program_maintenance_camera>(r, pda);
        r.In(() =>
        {
            Assert.IsType<obj_item_camera_app>(camera.internal_camera);
            pda.max_capacity = 1000; // room for the picture beside the PDA's own apps
            Waiting.NoSleep(bob.put_in_active_hand(pda));
            bob.client.dm_photo_requests.Clear();
        });
        r.Command(() => camera.take_picture(bob, locate(6, 4, 1) as turf));
        r.Step(Second);
        var request = r.In(() => Assert.Single(bob.client.dm_photo_requests));
        r.In(() =>
        {
            Assert.NotNull(camera.internal_picture);
            Assert.Equal(2f, Dm.num(camera.picture_number)); // tg counts from 1, the next picture's number
            DmList data = Waiting.NoSleep(camera.ui_data(bob)) as DmList;
            Assert.Null(data["photo"]); // the image is still coming
            Assert.Equal("3x3", Dm.str(data["size"]));
        });

        datum_tgui ui = r.In(() => Dm.@new<datum_tgui>(bob, pda, "NtosCamera"));
        Act(r, bob, camera, ui, "setName", ("value", "The bar"));
        object saved = Act(r, bob, camera, ui, "savePhoto");
        var file = r.In(() => Dm.each<datum_computer_file_image>(pda.stored_files).SingleOrDefault());
        Assert.True(file != null, "savePhoto returned " + saved + "; files: " + r.In(() => string.Join(", ", Dm.each<datum_computer_file>(pda.stored_files).Select(f => Dm.str(f.filename))))
            + "; used " + r.In(() => pda.used_capacity) + " of " + r.In(() => pda.max_capacity));
        r.In(() =>
        {
            // the file is named by the picture's own name (or photoN); tg commits the edited name only when the file could not be stored,
            // so the name waits for the print
            string expected = Dm.truthy(camera.internal_picture.picture_name) ? Dm.str(camera.internal_picture.picture_name) : "photo2";
            Assert.StartsWith(expected + " (", Dm.str(file.filename));
            Assert.Equal(1f, camera.can_edit_metadata);
        });
        r.In(() => Assert.Null(PhotoSeam.Develop(bob.client, request.Id, Png(192, 192))));
        r.In(() =>
        {
            Assert.Same(camera.internal_picture.picture_image, file.stored_icon);
            DmList data = Waiting.NoSleep(camera.ui_data(bob)) as DmList;
            Assert.Equal(camera.internal_picture.picture_image.dm_resource(), data["photo"]);
        });

        r.In(() => pda.stored_paper = 2);
        var before = r.In(() => Dm.each<obj_item_photo>().ToList());
        Act(r, bob, camera, ui, "printPhoto");
        r.In(() =>
        {
            var printed = Dm.each<obj_item_photo>().Single(p => !before.Contains(p));
            Assert.Same(camera.internal_picture, printed.picture);
            Assert.Equal("The bar", Dm.str(printed.picture.picture_name));
            Assert.Equal(1f, Dm.num(pda.stored_paper));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheRestockTrackerListsTheVendorsThatNeedARestockOrHoldCredits()
    {
        var (r, bob) = Room(16204);
        var pda = r.In(() => Dm.@new<obj_item_modular_computer_pda_crew_assistant>(bob.loc));
        var tracker = Install<datum_computer_file_program_restock_tracker>(r, pda);
        var snacks = r.In(() => Dm.@new<obj_machinery_vending_snack>(locate(8, 6, 1)));
        var cola = r.In(() => Dm.@new<obj_machinery_vending_cola>(locate(9, 6, 1)));
        r.Step(2);

        DmList Listed() => r.In(() => (Waiting.NoSleep(tracker.ui_data(bob)) as DmList)["vending_list"] as DmList);
        Assert.Equal(0, r.In(() => Dm.length(Listed()))); // both are full and hold nothing

        r.In(() =>
        {
            var record = Dm.each_cast<datum_data_vending_product>(snacks.product_records).First(p => p.max_amount > 0);
            record.amount = 0;
            cola.credits_contained = 25;
        });
        var listed = Listed();
        r.In(() =>
        {
            Assert.Equal(2, Dm.length(listed));
            DmList snackRow = Dm.each<DmList>(listed).Single(x => Dm.eq(x["name"], snacks.name));
            DmList total = snacks.total_stock(contrabrand: FALSE);
            Assert.Equal(Dm.num(total[1]) / Dm.num(total[2]) * 100, Dm.num(snackRow["percentage"]), 3);
            Assert.True(Dm.num(snackRow["percentage"]) < 100);
            Assert.Equal(get_area_name(snacks), snackRow["location"]);
            DmList colaRow = Dm.each<DmList>(listed).Single(x => Dm.eq(x["name"], cola.name));
            Assert.Equal(25f, Dm.num(colaRow["credits"]));
            Assert.Equal(100f, Dm.num(colaRow["percentage"]));
            Assert.Equal(new[] { 1f, 2f }, Dm.each<DmList>(listed).Select(x => Dm.num(x["id"])).OrderBy(x => x));
        });

        // a free vendor is never listed
        r.In(() => snacks.all_products_free = TRUE);
        Assert.Equal(1, r.In(() => Dm.length(Listed())));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheMessengerAttachesAStoredPhotoByItsImage()
    {
        var (r, bob) = Room(16207);
        var (photo, request) = Shoot(r, bob, 6, 4);
        r.In(() => Assert.Null(PhotoSeam.Develop(bob.client, request.Id, Png(192, 192))));
        var pda = r.In(() => Dm.@new<obj_item_modular_computer_pda_crew_assistant>(bob.loc));
        var messenger = Install<datum_computer_file_program_messenger>(r, pda);
        r.In(() => Waiting.NoSleep(pda.item_interaction(bob, photo)));
        var file = r.In(() => Dm.each<datum_computer_file_image>(pda.stored_files).Single());
        string path = r.In(() => photo.picture.picture_image.dm_resource());

        r.In(() =>
        {
            DmList data = Waiting.NoSleep(messenger.ui_data(bob)) as DmList;
            DmList stored = Assert.Single(Dm.each<DmList>(data["stored_photos"] as DmList));
            Assert.Equal(Dm.num(file.uid), Dm.num(stored["uid"]));
            Assert.Equal(path, stored["path"]); // tg's asset url: the image's resource
            Assert.Null(data["selected_photo_path"]);
        });
        Act(r, bob, messenger, "PDA_selectPhoto", ("uid", r.In(() => Dm.text("[]", file.uid))));
        r.In(() =>
        {
            Assert.Equal(file.image_name, messenger.selected_image);
            Assert.Equal(path, (Waiting.NoSleep(messenger.ui_data(bob)) as DmList)["selected_photo_path"]);
            // a message carries the photo's asset name; its window shows the image, and a rigged message's fake photo none
            var message = Dm.@new<datum_pda_message>("look", FALSE, "00:10", messenger.selected_image, FALSE);
            Assert.Equal(path, message.get_ui_data(bob)["photo_path"]);
            var fake = Dm.@new<datum_pda_message>("boom", FALSE, "00:10", ">:3c", FALSE);
            Assert.Null(fake.get_ui_data(bob)["photo_path"]);
        });
        Act(r, bob, messenger, "PDA_clearPhoto");
        Assert.Null(r.In(() => messenger.selected_image));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ARecordMadeFromAPhotoShowsThePhotoInItsPreviewAtATilesSize()
    {
        var (r, bob) = Room(16206);
        var (photo, request) = Shoot(r, bob, 6, 4);
        r.In(() =>
        {
            Assert.Null(PhotoSeam.Develop(bob.client, request.Id, Png(192, 192)));
            // tg's records.dm:156: the record's appearance is the photo's image
            var record = Dm.@new<datum_record_crew>(Dm.named("name", "Mister Photo"), Dm.named("character_appearance", photo.picture.picture_image));
            icon look = Assert.IsType<icon>(obj_machinery_computer_records.dm_preview_look(record.character_appearance));
            Assert.NotSame(photo.picture.picture_image, look);
            string recipe = Uri.UnescapeDataString(Uri.UnescapeDataString(look.dm_resource()));
            Assert.Contains(Dm.str((photo.picture.picture_image.dm_file as DmResource)?.Path), recipe);
            Assert.Contains(",s,32,32", recipe); // Scale(32, 32): a tile's 32 pixels
            // the record's photo (make_photo) keeps the image itself
            Assert.Same(photo.picture.picture_image, (record.get_front_photo() as obj_item_photo).picture.picture_image);
            // a crew member's appearance is the preview as it is
            var appearance = Dm.@new<mutable_appearance>(bob);
            Assert.Same(appearance, obj_machinery_computer_records.dm_preview_look(appearance));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheTypesMadeLiveAreCreatedAndDestroyedCleanly()
    {
        var (r, bob) = Room(16205);
        var pda = r.In(() => Dm.@new<obj_item_modular_computer_pda_crew_assistant>(bob.loc));
        foreach (Type type in new[]
        {
            typeof(datum_computer_file_program_restock_tracker), typeof(datum_computer_file_program_betting), typeof(datum_computer_file_program_nanopaint),
            typeof(datum_computer_file_program_maintenance_camera), typeof(datum_computer_file_data_paint_project), typeof(datum_computer_file_image),
        })
        {
            Assert.False(type.IsDefined(typeof(DmInertAttribute), inherit: false), type.Name + " is live");
            var file = r.In(() => (datum_computer_file)Dm.@new(type));
            r.In(() => Assert.True(Dm.truthy(pda.store_file(file)), type.Name + " is stored"));
            r.Step(2);
            r.In(() =>
            {
                Assert.True(Dm.truthy(pda.remove_file(file)), type.Name + " is removed");
                qdel(file);
            });
            r.Step(2);
        }
        var bet = r.In(() => Dm.@new<datum_active_bet>(bob, "Will the shuttle be called?", "Probably", Dm.list("Yes", "No")));
        r.In(() => Assert.Contains(bet, Dm.each<datum_active_bet>(GLOB.active_bets).ToList()));
        r.In(() => qdel(bet));
        r.In(() => Assert.DoesNotContain(bet, Dm.each<datum_active_bet>(GLOB.active_bets).ToList()));

        // the camera app's circuit component installs its app in the PDA it is put in
        var component = r.In(() => Dm.@new<obj_item_circuit_component_mod_program_camera>(locate(5, 4, 1)));
        r.Step(2);
        Assert.False(r.In(() => InertSeam.IsInert(component)), "the camera app's circuit component is live");
        r.In(() =>
        {
            Waiting.NoSleep(component.register_shell(pda));
            Assert.Same(Dm.locate<datum_computer_file_program_maintenance_camera>(pda.stored_files), component.associated_program);
            Waiting.NoSleep(component.unregister_shell(pda));
            qdel(component);
        });
        r.Step(2);
        r.AssertNoRuntimes();
    }
}
