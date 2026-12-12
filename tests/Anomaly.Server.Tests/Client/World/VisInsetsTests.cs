using Anomaly.Client.Shared.Icons;
using Anomaly.Client.Shared.World;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.World;

/// <summary>
/// M8x slice C (D210): a visual helper (tg's cryo occupant) is drawn into its holder's picture as one more overlay at the pixel offsets
/// its chain gives it now (VisInsets), without changing the run's tables.
/// </summary>
public class VisInsetsTests
{
    private sealed class Source : IAppearanceSource
    {
        public readonly Dictionary<TableRef, AppearanceEntry> Entries = new();
        public bool TryGetAppearance(TableRef reference, out AppearanceEntry entry) => Entries.TryGetValue(reference, out entry);
        public string ResolveString(TableRef reference) => "s" + reference.Index;
        public string ResolveResource(TableRef reference) => "r" + reference.Index;
    }

    [Fact]
    public void The_holder_gets_the_helper_as_its_last_overlay_at_the_given_offsets_and_the_tables_stay_as_they_were()
    {
        var source = new Source();
        TableRef cover = new(3, false), cell = new(1, false), occupant = new(2, false);
        var cellEntry = new AppearanceEntry { Layer = 3f };
        cellEntry.Overlays.Add(cover);
        source.Entries[cell] = cellEntry;
        source.Entries[cover] = new AppearanceEntry { Layer = 4.3f };
        source.Entries[occupant] = new AppearanceEntry { Layer = 4.1f, PixelY = 22 };
        var insets = new VisInsets(source);

        TableRef low = insets.With(cell, occupant, 0, 22), high = insets.With(cell, occupant, 0, 24);
        Assert.NotEqual(cell, low);
        Assert.NotEqual(low, high);
        Assert.Equal(low, insets.With(cell, occupant, 0, 22)); // the same look again: the same copy, so the pictures' caches hold
        Assert.True(insets.TryGetAppearance(high, out AppearanceEntry composed));
        Assert.Equal(new[] { cover }, composed.Overlays.Take(1));
        Assert.Equal(2, composed.OverlayCount);
        Assert.True(insets.TryGetAppearance(composed.Overlays[1], out AppearanceEntry moved));
        Assert.Equal(24, moved.PixelY);
        Assert.Equal(4.1f, moved.Layer); // sorted among the holder's overlays by its own layer: under the cover

        Assert.Single(cellEntry.Overlays); // the run's entries are not changed
        Assert.Equal(22, source.Entries[occupant].PixelY);
        Assert.Equal(cell, insets.With(cell, new TableRef(9, false), 0, 22)); // an unknown helper: the holder as it is
    }

    [Fact]
    public void Without_its_icon_a_helper_keeps_its_overlays_and_the_tables_stay_as_they_were()
    {
        var source = new Source();
        TableRef visual = new(1, false), patient = new(2, false);
        var entry = new AppearanceEntry { Icon = new TableRef(5, false), IconState = new TableRef(6, false), PixelY = 22 };
        entry.Overlays.Add(patient);
        source.Entries[visual] = entry;
        source.Entries[patient] = new AppearanceEntry();
        var insets = new VisInsets(source);

        TableRef bare = insets.WithoutIcon(visual);
        Assert.NotEqual(visual, bare);
        Assert.Equal(bare, insets.WithoutIcon(visual));
        Assert.True(insets.TryGetAppearance(bare, out AppearanceEntry copy));
        Assert.True(copy.IconState.IsNone);
        Assert.Equal(new[] { patient }, copy.Overlays);
        Assert.Equal(22, copy.PixelY);
        Assert.Equal(new TableRef(6, false), source.Entries[visual].IconState); // the run's entry is not changed
        Assert.Equal(new TableRef(9, false), insets.WithoutIcon(new TableRef(9, false))); // unknown: as it is
    }

    [Fact]
    public void A_turned_copy_carries_the_transform_and_the_run_is_unchanged()
    {
        // DEVIATION(DV1082): a basic mob's picture turned on its side
        var source = new Source();
        TableRef look = new(1, false);
        source.Entries[look] = new AppearanceEntry { Layer = 3f, PixelY = 4 };
        var insets = new VisInsets(source);
        float[] turn = { 0, 1, 0, -1, 0, 0 };

        TableRef turned = insets.WithTransform(look, turn);
        Assert.NotEqual(look, turned);
        Assert.Equal(turned, insets.WithTransform(look, turn));
        Assert.True(insets.TryGetAppearance(turned, out AppearanceEntry copy));
        Assert.Equal(turn, copy.Transform);
        Assert.Equal(4, copy.PixelY);
        Assert.Null(source.Entries[look].Transform); // the run's entry is not changed
        Assert.Equal(look, insets.WithTransform(look, null));
        Assert.Equal(new TableRef(9, false), insets.WithTransform(new TableRef(9, false), turn)); // unknown: as it is
    }

    [Fact]
    public void A_fading_helper_is_drawn_at_the_alpha_its_chain_gives_it_now()
    {
        var source = new Source();
        TableRef bed = new(1, false), mattress = new(2, false);
        source.Entries[bed] = new AppearanceEntry { Layer = 2.9f };
        source.Entries[mattress] = new AppearanceEntry { Layer = 2.9f, Alpha = 0 };
        var insets = new VisInsets(source);

        TableRef half = insets.With(bed, mattress, 0, 0, 128), full = insets.With(bed, mattress, 0, 0, 255);
        Assert.NotEqual(half, full);
        Assert.Equal(half, insets.With(bed, mattress, 0, 0, 128));
        Assert.True(insets.TryGetAppearance(half, out AppearanceEntry composed));
        Assert.True(insets.TryGetAppearance(composed.Overlays[^1], out AppearanceEntry moved));
        Assert.Equal(128, moved.Alpha);
        Assert.Equal(0, source.Entries[mattress].Alpha); // the run's entry keeps the chain's end
    }

    [Fact]
    public void An_aquarium_fish_is_drawn_where_its_chain_swims_it_and_turned_the_way_it_swims()
    {
        var source = new Source();
        TableRef tank = new(1, false), fish = new(2, false);
        source.Entries[tank] = new AppearanceEntry { Layer = 3f };
        source.Entries[fish] = new AppearanceEntry { Layer = 3.03f, PixelW = 4, PixelZ = -2 };
        var insets = new VisInsets(source);

        float[] flipped = { -1, 0, 0, 0, 1, 0 };
        TableRef left = insets.With(tank, fish, 0, 0, 255, null, 7, 1), right = insets.With(tank, fish, 0, 0, 255, flipped, 7, 1);
        Assert.NotEqual(left, right); // the turn is a look of its own
        Assert.Equal(right, insets.With(tank, fish, 0, 0, 255, new float[] { -1, 0, 0, 0, 1, 0 }, 7, 1));
        Assert.True(insets.TryGetAppearance(right, out AppearanceEntry composed));
        Assert.True(insets.TryGetAppearance(composed.Overlays[^1], out AppearanceEntry moved));
        Assert.Equal((7, 1), ((int)moved.PixelW, (int)moved.PixelZ));
        Assert.Equal(flipped, moved.Transform);
        Assert.True(insets.TryGetAppearance(left, out AppearanceEntry plain));
        Assert.True(insets.TryGetAppearance(plain.Overlays[^1], out AppearanceEntry unturned));
        Assert.Null(unturned.Transform);
        // without pixel_w and pixel_z the helper keeps its own (the cryo occupant)
        Assert.True(insets.TryGetAppearance(insets.With(tank, fish, 0, 0), out AppearanceEntry still));
        Assert.True(insets.TryGetAppearance(still.Overlays[^1], out AppearanceEntry own));
        Assert.Equal((4, -2), ((int)own.PixelW, (int)own.PixelZ));
        Assert.Equal(4, source.Entries[fish].PixelW); // the run's entry is not changed
    }

    [Fact]
    public void A_turned_copy_still_resolves_after_a_With_fills_the_cap_and_forgets_the_copies()
    {
        var source = new Source();
        TableRef host = new(1, false), inset = new(2, false), look = new(3, false);
        source.Entries[host] = new AppearanceEntry { Layer = 3f };
        source.Entries[inset] = new AppearanceEntry { Layer = 3.1f };
        source.Entries[look] = new AppearanceEntry { Layer = 3f };
        var insets = new VisInsets(source);
        float[] turn = { 0, 1, 0, -1, 0, 0 };
        TableRef before = insets.WithTransform(look, turn);

        for (int x = 0; x < 2100; x++) // each With adds two copies: past the cap (4096) every copy is forgotten
            insets.With(host, inset, x, 0);

        TableRef after = insets.WithTransform(look, turn);
        Assert.NotEqual(before, after); // the forgotten turned copy is not handed out again
        Assert.True(insets.TryGetAppearance(after, out AppearanceEntry copy));
        Assert.Equal(turn, copy.Transform);
    }

    [Fact]
    public void A_turned_copy_still_resolves_after_a_WithoutIcon_fills_the_cap_and_forgets_the_copies()
    {
        var source = new Source();
        TableRef look = new(1, false);
        source.Entries[look] = new AppearanceEntry { Layer = 3f };
        var insets = new VisInsets(source);
        float[] turn = { 0, 1, 0, -1, 0, 0 };
        TableRef before = insets.WithTransform(look, turn);

        for (uint i = 0; i < 4200; i++) // each WithoutIcon adds one copy: past the cap every copy is forgotten
        {
            var visual = new TableRef(100 + i, false);
            source.Entries[visual] = new AppearanceEntry { Icon = new TableRef(5, false) };
            insets.WithoutIcon(visual);
        }

        TableRef after = insets.WithTransform(look, turn);
        Assert.NotEqual(before, after);
        Assert.True(insets.TryGetAppearance(after, out AppearanceEntry copy));
        Assert.Equal(turn, copy.Transform);
    }
}
