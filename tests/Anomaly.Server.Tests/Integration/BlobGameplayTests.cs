using Anomaly.Client.Shared;
using Anomaly.Client.Shared.World;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The blob B1 (docs/ai/specs/blob.md section 4) through the real server on MetaStation. An overmind of replicating foam is made at
/// one of Meta's blobstart landmarks and its core placed there (tg's forced placement), as the "Blob" ruleset will do once B3 makes it
/// live. A crewman standing in view sees the blob tiles appear around the core, tinted by the strain's colour; he breaks one with a
/// crowbar (brute damage, tg's attackblob sound) and burns one with a lit welder (burn damage, the welder sound); and the Biohazard
/// Alert reaches him in chat with tg's outbreak5 announcer sound once the blob is big enough.
/// </summary>
public class BlobGameplayTests
{
    private const int Second = 20;

    // tg announces at 75 counted tiles (OVERMIND_ANNOUNCEMENT_MIN_SIZE) or 10 minutes after the placement. The core's own growth
    // reaches 4 tiles out (pulse_area: the blobs within its expand range of 3 grow onto their neighbours), but 75 tiles would take
    // many minutes; the test lowers the size threshold only so that it runs quickly, in about a minute of the core's growth.
    private const int TestAnnouncementSize = 8;

    private readonly ITestOutputHelper _output;

    public BlobGameplayTests(ITestOutputHelper output) => _output = output;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    // An open floor the crewman can stand on: no wall, nothing dense (but the crewman himself), no blob.
    private static bool Clear(turf t, mob me = null) => t is turf_open_floor && !Dm.truthy(t.density)
        && !Dm.each_cast<atom>(t.contents).Any(a => a != me && (Dm.truthy(a.density) || a is obj_structure_blob));

    private static List<ReplicaEntity> SeenBlobs(ReplicaWorld replica)
        => replica.Entities.Where(e => e.TypePath.StartsWith("/obj/structure/blob/", StringComparison.Ordinal)).ToList();

    private static bool Click(RealHeadlessWorld w, RealHeadlessWorld.Player p, atom target)
    {
        bool sent = p.Session.Click(new ClickTarget(TargetKind.Entity, target.dm_id, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None);
        w.Run(Second);
        return sent;
    }

    private static obj_item Hand(RealHeadlessWorld w, mob_living_carbon_human me, string typePath)
    {
        using (w.World.Enter())
        {
            foreach (object held in Dm.each(me.held_items.Copy()))
            {
                if (held is obj_item old)
                    qdel(old);
            }
            var item = Dm.@new(DmTypes.FromPath(typePath), me.loc) as obj_item;
            Assert.True(Dm.truthy(Waiting.NoSleep(me.put_in_hands(item))));
            return item;
        }
    }

    // A blob tile the client sees, with a clear floor beside it (a cardinal step) for the crewman to stand on, another than `except`
    // when there is one. Not the core, and not a normal blob next to it, which the core may turn into a strong one (reinforce_area)
    // while the crewman swings.
    private static (obj_structure_blob Blob, turf Spot) Reachable(RealHeadlessWorld w, ReplicaWorld replica, mob_eye_blob om, mob me, obj_structure_blob except = null, bool normalOnly = false)
        => In(w, () =>
        {
            var seen = SeenBlobs(replica).Select(e => e.Id).ToHashSet();
            var tiles = Dm.each<obj_structure_blob>(om.all_blobs).Where(b => b is not obj_structure_blob_special && (!normalOnly || b is obj_structure_blob_normal) && seen.Contains(b.dm_id) && !(b is obj_structure_blob_normal && get_dist(b, om.blob_core) <= 1)).OrderBy(b => b == except).ToList();
            foreach (obj_structure_blob b in tiles)
            {
                foreach (float dir in new float[] { Dm.NORTH, Dm.SOUTH, Dm.EAST, Dm.WEST })
                {
                    if (get_step(b, dir) is turf t && Clear(t, me))
                        return (b, t);
                }
            }
            return (null, null);
        });

    [MetaServerFact]
    public void On_MetaStation_the_crew_see_a_blob_spread_break_it_with_a_crowbar_burn_it_with_a_welder_and_hear_the_biohazard_alert()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 913, TimeoutSteps = 60000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
        RealHeadlessWorld.Player p = w.Join("Crew");
        var me = (mob_living_carbon_human)w.MobOf(p);
        ReplicaWorld replica = p.Session.Replica;
        var chat = new List<string>();
        p.Client.ServerTextReceived += t => chat.Add(t.Html);
        var heard = new List<(long Tick, SoundEvent E)>();
        replica.SoundsReceived += events => heard.AddRange(events.Select(e => (w.Ticks, e)));
        List<SoundEvent> Plays(string file, long from) => heard.Where(h => h.Tick >= from && h.E.Kind == SoundKind.Play && h.E.File != null && h.E.File.Contains(file, StringComparison.Ordinal)).Select(h => h.E).ToList();
        w.Run(4 * Second);
        // Meta's boot reaches code of later milestones (strict: false); from here on every runtime is kept
        var runtimes = new List<Exception>();
        Action<Exception> previous = w.World.RuntimeErrorSink;
        w.World.RuntimeErrorSink = e => { runtimes.Add(e); previous?.Invoke(e); };

        // The test hook: a blobstart with a clear floor five tiles off in view of it; the crewman stands there, the overmind is made
        // on the landmark and its core placed.
        (turf start, turf watch) = In(w, () =>
        {
            foreach (turf s in Dm.each<turf>(GLOB.blobstart))
            {
                foreach (turf t in Dm.each<turf>(range(5, s)))
                {
                    if (get_dist(s, t) == 5 && Clear(t) && Dm.@in(s, view(7, t)))
                        return (s, t);
                }
            }
            return ((turf)null, (turf)null);
        });
        Assert.NotNull(start);
        _output.WriteLine($"blobstart ({In(w, () => start.x)},{In(w, () => start.y)}), the crewman at ({In(w, () => watch.x)},{In(w, () => watch.y)})");
        In(w, () => Waiting.NoSleep(me.forceMove(watch)));
        mob_eye_blob om = In(w, () =>
        {
            var eye = Dm.@new<mob_eye_blob>(start);
            Waiting.NoSleep(eye.set_strain(typeof(datum_blobstrain_reagent_replicating_foam)));
            Waiting.NoSleep(eye.place_blob_core(BLOB_FORCE_PLACEMENT, Dm.TRUE));
            eye.announcement_size = TestAnnouncementSize;
            return eye;
        });
        Assert.NotNull(In(w, () => om.blob_core));
        w.Run(Second);
        Assert.Single(SeenBlobs(replica)); // the core

        // The core grows the blob: the client sees new tiles appear, each tinted by the strain's colour (#7B5A57).
        long growFrom = w.Ticks;
        for (int i = 0; i < 180 && SeenBlobs(replica).Count < 6; i++)
            w.Run(Second);
        List<ReplicaEntity> seen = SeenBlobs(replica);
        _output.WriteLine($"the client sees {seen.Count} blob structures after {(w.Ticks - growFrom) / Second} s; the server has {In(w, () => om.all_blobs.len)}");
        foreach (ReplicaEntity e in seen)
        {
            Assert.True(replica.TryGetAppearance(e.State.Appearance, out AppearanceEntry look));
            _output.WriteLine($"  {e.TypePath} at ({e.State.X},{e.State.Y}): {replica.ResolveString(look.IconState)}, colour {look.Rgba:X8}");
        }
        List<ReplicaEntity> grown = seen.Where(e => e.TypePath != "/obj/structure/blob/special/core").ToList();
        Assert.True(grown.Count >= 5, "the client sees the blob spread");
        foreach (ReplicaEntity e in grown)
        {
            Assert.True(replica.TryGetAppearance(e.State.Appearance, out AppearanceEntry look));
            Assert.Equal(0x7B5A57FFu, look.Rgba);
        }

        p.Session.ToggleCombatMode();
        w.Run(Second);

        // A crowbar: brute damage (doubled by replicating foam) and tg's attackblob sound; the crewman keeps hitting a normal blob
        // (25 health, 2.5 a hit) until it breaks, and the client sees it gone.
        // (the blob grows on until there is a normal blob two tiles or more from the core, which the core cannot reinforce)
        (obj_structure_blob hit, turf hitSpot) = Reachable(w, replica, om, me, normalOnly: true);
        for (int i = 0; i < 120 && hit == null; i++)
        {
            w.Run(Second);
            (hit, hitSpot) = Reachable(w, replica, om, me, normalOnly: true);
        }
        Assert.NotNull(hit);
        var hitId = In(w, () => hit.dm_id);
        In(w, () => Waiting.NoSleep(me.forceMove(hitSpot)));
        Hand(w, me, "/obj/item/crowbar");
        w.Run(Second);
        float before = In(w, () => Dm.num(hit.get_integrity()));
        long crowbarFrom = w.Ticks;
        Assert.True(Click(w, p, hit));
        float after = In(w, () => QDELETED(hit) ? 0 : Dm.num(hit.get_integrity()));
        _output.WriteLine($"crowbar: {before} -> {after}");
        Assert.True(after < before, "the crowbar damaged the blob");
        Assert.NotEmpty(Plays("sound/effects/blob/attackblob.ogg", crowbarFrom));
        int swings = 1;
        for (; swings < 40 && !In(w, () => QDELETED(hit)); swings++)
            Click(w, p, hit);
        _output.WriteLine($"the crowbar broke the blob in {swings} swings");
        Assert.True(In(w, () => QDELETED(hit)), "the crowbar broke the blob");
        w.Run(Second);
        Assert.DoesNotContain(SeenBlobs(replica), e => e.Id == hitId);

        // A lit welder: burn damage and the welder sound.
        (obj_structure_blob burnt, turf burnSpot) = Reachable(w, replica, om, me, hit);
        Assert.NotNull(burnt);
        In(w, () => Waiting.NoSleep(me.forceMove(burnSpot)));
        var welder = (obj_item_weldingtool)Hand(w, me, "/obj/item/weldingtool");
        In(w, () => Waiting.NoSleep(welder.attack_self(me)));
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(welder.welding)), "the welder is lit");
        before = In(w, () => Dm.num(burnt.get_integrity()));
        long welderFrom = w.Ticks;
        Assert.True(Click(w, p, burnt));
        after = In(w, () => QDELETED(burnt) ? 0 : Dm.num(burnt.get_integrity()));
        _output.WriteLine($"welder: {before} -> {after}");
        Assert.True(after < before, "the welder burnt the blob");
        Assert.NotEmpty(Plays("sound/items/tools/welder.ogg", welderFrom));
        // the crewman steps back to his watch spot, five tiles from the core, past the 4 tiles its own growth reaches; beside the blob
        // its growth would strike him down before the alert
        In(w, () => Waiting.NoSleep(me.forceMove(watch)));

        // The Biohazard Alert: once the blob counts the test's size, at the overmind's next process (SSobj, every 2 s).
        for (int i = 0; i < 180 && !In(w, () => Dm.truthy(om.has_announced)); i++)
            w.Run(Second);
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(om.has_announced)), "the alert came");
        Assert.Contains(chat, t => t.Contains("Biohazard Alert", StringComparison.Ordinal));
        Assert.Contains(chat, t => t.Contains("Confirmed outbreak of level 5 biohazard aboard", StringComparison.Ordinal));
        Assert.NotEmpty(Plays("outbreak5", growFrom));
        Assert.True(In(w, () => Dm.truthy(SSshuttle.shuttle_purchase_requirements_met[SHUTTLE_UNLOCK_TOMBSTONE])));
        // tg's own runtime only: a blob that reaches the crewman exposes him to its reagent, which has no holder, so the base
        // expose_mob raises at holder.chem_temp (reagents.dm:140) and _reagent.cs reports it and goes on, as DM does
        foreach (Exception e in runtimes)
            _output.WriteLine("runtime: " + e);
        Assert.All(runtimes, e => Assert.True(e is NullReferenceException && e.StackTrace.Contains("datum_reagent.expose_mob", StringComparison.Ordinal), e.ToString()));
    }
}
