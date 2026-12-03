using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using Anomaly.Server.Replication;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// Farsight (tg's <c>datums/mutations/farsight.dm</c>) on a real server and a real client: the first-person view zooms in like binoculars
/// and sees further (D361). Casting the mutation's spell puts the view size marker on Alice's screen and her client zooms by tg's view
/// growth, 1.2 (19x15 widened to 22x18), with the dark distance fog drawn back by as much; a second cast after the cooldown puts it back.
/// The server's interest radius grows with the zoom too, so what lies past the usual far radius reaches the zoomed client: farsight's
/// small reach and the binoculars' capped one (2.5 times).
/// </summary>
public class FarsightGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private static RealHeadlessWorld Room(ulong seed) => new(config: new ServerConfig
    {
        Seed = seed, RoomWidth = 64, RoomHeight = 64, RoomLayout = TestRoomLayout.Classic, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
    }, interest: new InterestOptions { FarTiles = 8, FarLeaveTiles = 0 });

    private static turf Near(RealHeadlessWorld w, int x, int y) => In(w, () => Enumerable.Range(0, 4)
        .SelectMany(r => Enumerable.Range(-r, 2 * r + 1).SelectMany(dx => Enumerable.Range(-r, 2 * r + 1).Select(dy => locate(x + dx, y + dy, 1) as turf)))
        .First(t => t is turf_open and not turf_open_space && !Dm.truthy(t.density)));

    private static datum_action_cooldown_spell_farsight GiveFarsight(RealHeadlessWorld w, mob_living_carbon_human who) => In(w, () =>
    {
        Waiting.NoSleep(who.dna.add_mutation(typeof(datum_mutation_farsight), MUTATION_SOURCE_ACTIVATED));
        return Dm.locate_type(typeof(datum_action_cooldown_spell_farsight), who.actions) as datum_action_cooldown_spell_farsight;
    });

    private static void Cast(RealHeadlessWorld w, datum_action_cooldown_spell_farsight spell, mob who)
        => Do(w, () => Waiting.Detach(spell.Trigger(who)));

    [Fact]
    public void Casting_farsight_zooms_the_clients_view_by_tgs_view_growth_and_draws_the_fog_back_and_a_second_cast_puts_it_back()
    {
        using var w = Room(17023);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(10);
        datum_action_cooldown_spell_farsight spell = GiveFarsight(w, aliceMob);
        Assert.NotNull(spell);
        w.Run(10);
        Assert.Equal(1f, ScopeZoom.Of(alice.Session.Replica));

        Cast(w, spell, aliceMob);
        w.Run(10);
        float zoom = ScopeZoom.Of(alice.Session.Replica);
        output.WriteLine($"farsight zoom {zoom}, server {In(w, () => ViewZoom.Of(aliceMob))}, active {spell.active}");
        Assert.True(Dm.truthy(spell.active));
        Assert.Equal(1.2f, zoom, 2);
        Assert.Equal(1.2f, In(w, () => ViewZoom.Of(aliceMob)), 2);
        Assert.Equal(48f, ScopeZoom.FogTiles(40, zoom).End, 1); // the far fog: 40 tiles to 48
        Assert.True(ScopeZoom.FovDegrees(75f, zoom) < 75f);

        // the cooldown (8 s halved while active) runs out, and the second cast resets the view at once
        w.Run(5 * Second);
        Cast(w, spell, aliceMob);
        w.Run(10);
        Assert.False(Dm.truthy(spell.active));
        Assert.Equal(1f, ScopeZoom.Of(alice.Session.Replica));
        Assert.Equal(1f, In(w, () => ViewZoom.Of(aliceMob)));
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void Losing_the_mutation_while_farsighted_puts_the_view_back()
    {
        using var w = Room(17024);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(10);
        datum_action_cooldown_spell_farsight spell = GiveFarsight(w, aliceMob);
        Cast(w, spell, aliceMob);
        w.Run(10);
        Assert.Equal(1.2f, ScopeZoom.Of(alice.Session.Replica), 2);

        Do(w, () => Waiting.NoSleep(aliceMob.dna.remove_mutation(typeof(datum_mutation_farsight), MUTATION_SOURCE_ACTIVATED)));
        w.Run(10);
        Assert.Equal(1f, ScopeZoom.Of(alice.Session.Replica));
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_zoomed_view_holds_what_lies_past_the_usual_far_radius()
    {
        using var w = Room(17025);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        turf eye = Near(w, 8, 8), at20 = Near(w, 8, 20), at28 = Near(w, 8, 28);
        Do(w, () => Waiting.NoSleep(aliceMob.forceMove(eye)));
        // the eye's chunk is (0, 0); the near and far squares (8 tiles) reach cells 1 to 16. Farsight's 1.2 makes the far radius 10 tiles
        // (chunk 2: cells up to 24); the binoculars' 4x zoom, capped at 2.5, 20 tiles (chunk 3: cells up to 32).
        long inChunk2 = In(w, () => Dm.@new<obj_item_crowbar>(at20).dm_id);
        long inChunk3 = In(w, () => Dm.@new<obj_item_crowbar>(at28).dm_id);
        w.Run(3 * Second);
        ReplicaWorld sees = alice.Session.Replica;
        Assert.False(sees.TryGet(inChunk2, out _));
        Assert.False(sees.TryGet(inChunk3, out _));

        datum_action_cooldown_spell_farsight spell = GiveFarsight(w, aliceMob);
        Cast(w, spell, aliceMob);
        w.Run(Second);
        output.WriteLine($"farsight: chunk 2 {sees.TryGet(inChunk2, out _)}, chunk 3 {sees.TryGet(inChunk3, out _)}");
        Assert.True(sees.TryGet(inChunk2, out _));
        Assert.False(sees.TryGet(inChunk3, out _));
        w.Run(5 * Second);
        Cast(w, spell, aliceMob);

        // the binoculars, held up in both hands
        obj_item_binoculars binoculars = In(w, () =>
        {
            var b = Dm.@new<obj_item_binoculars>(get_turf(aliceMob));
            Waiting.NoSleep(aliceMob.put_in_active_hand(b));
            return b;
        });
        w.Run(5);
        Do(w, () => Waiting.Detach(binoculars.attack_self(aliceMob)));
        w.Run(Second);
        output.WriteLine($"binoculars: zoom {ScopeZoom.Of(sees)}, chunk 3 {sees.TryGet(inChunk3, out _)}");
        Assert.Equal(4f, ScopeZoom.Of(sees), 2);
        Assert.True(sees.TryGet(inChunk3, out _));
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }
}
