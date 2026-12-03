using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.Client.Render;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The hung missing poster through the real server with a headless client (effects/wanted_poster.dm:51-80): the poster's paper with
/// the crew record's front photo and the header's letters blended into one icon, as tg does, reaches the client as one iconops recipe
/// that fits a resource (Limits.MaxResourceBytes), and with the converted icons the client draws it. No new runtime.
/// </summary>
public class WantedPosterGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private sealed class Tables(ReplicaWorld replica) : IAppearanceSource
    {
        public bool TryGetAppearance(TableRef reference, out AppearanceEntry entry) => replica.TryGetAppearance(reference, out entry);
        public string ResolveString(TableRef reference) => replica.ResolveString(reference);
        public string ResolveResource(TableRef reference) => replica.ResolveResource(reference);
    }

    [Fact]
    public void A_missing_poster_hung_in_view_reaches_the_client_with_the_records_photo()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 17721, TimeoutSteps = 4000 }, strict: false);
        RealHeadlessWorld.Player p = w.Join("Carrie");
        var me = (mob_living_carbon_human)w.MobOf(p);
        ReplicaWorld replica = p.Session.Replica;
        w.Run(Second);
        int bootRuntimes = w.World.RuntimeErrorCount;
        int bootOverflows = w.Replicator.TableOverflows;

        obj_structure_sign_poster_wanted structure;
        string recipe;
        using (w.World.Enter())
        {
            datum_record_crew record = Dm.each<datum_record_crew>(GLOB.manifest.general).FirstOrDefault(x => Dm.eq(x.name, me.real_name));
            if (record == null)
            {
                me.mind.set_assigned_role(SSjob.get_job_type(typeof(datum_job_assistant)) as datum_job);
                GLOB.manifest.inject(me);
                record = Dm.each<datum_record_crew>(GLOB.manifest.general).Single(x => Dm.eq(x.name, me.real_name));
            }
            var mugshot = (obj_item_photo)record.get_front_photo();
            // security.dm:437, the console's missing poster; hung two tiles north of the player
            var poster = Dm.@new<obj_item_poster_wanted_missing>(null, null, mugshot.picture.picture_image, "Carrie", "Last seen in the bar.", "Missing");
            structure = (obj_structure_sign_poster_wanted)poster.poster_structure;
            Waiting.NoSleep(structure.forceMove(locate(me.x, me.y + 2, me.z)));
            recipe = (structure.icon as icon)?.dm_resource();
        }
        output.WriteLine("the poster's recipe: " + recipe.Length + " bytes");
        Assert.StartsWith("iconops:icons/obj/poster_wanted.dmi|", recipe, StringComparison.Ordinal);
        Assert.Contains("bodyparts", recipe, StringComparison.Ordinal);
        Assert.True(System.Text.Encoding.UTF8.GetByteCount(recipe) <= Limits.MaxResourceBytes, recipe.Length + " bytes");
        w.Run(Second);

        // the client has the hung poster with the whole recipe as its icon; nothing overflowed the tables
        Assert.True(replica.TryGet(structure.dm_id, out ReplicaEntity seen));
        Assert.True(replica.TryGetAppearance(seen.State.Appearance, out AppearanceEntry look));
        Assert.Equal(recipe, replica.ResolveResource(look.Icon));
        Assert.Equal(bootOverflows, w.Replicator.TableOverflows);

        string iconRoot = Anomaly.Server.Tests.M3Maps.I1d.MetaPictureTests.IconRoot();
        if (iconRoot == null)
            output.WriteLine("no converted icons (tools/Anomaly.Tools.Icons): the poster is not drawn");
        else
        {
            var compositor = new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(iconRoot)));
            Assert.True(compositor.TryCompose(new Tables(replica), seen.State.Appearance, ByondDir.South, 0, out ComposedRaster drawn), string.Join("; ", compositor.Library.Problems));
            Assert.Empty(compositor.Library.Problems);
            Assert.True(drawn.Image.Width > 0 && drawn.Image.Height > 0);
            if (Environment.GetEnvironmentVariable("ANOMALY_POSTER_PICTURE") is { } path)
                File.WriteAllBytes(path, PngEncoder.Encode(drawn.Image, 6, 8, 0, false));
        }
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }
}
