using Anomaly.Protocol;
using Anomaly.Server.Tests.Server;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>
/// Protocol version 111 (docs/ai/specs/protocol.md section 115): a held or worn item's flick, carried on its screen entry's vis_contents child
/// (tg's analyzer's health-scan in the hand, health_analyzer.dm:73): its round trip beside the entry's own flick, the bytes of an entry with a
/// flicking child, and the refusals.
/// </summary>
public class ScreenChildFlickCodecTests
{
    private static ScreenChildren Of(params ScreenChild[] items) => new() { Items = items };

    [Fact]
    public void A_childs_flick_round_trips_beside_the_entrys_own_flick_and_a_child_without_one()
    {
        Delta d = Msg.Delta(300);
        d.Own.ScreenChanged.Add(new ScreenEntry(12, new TableRef(1, true), "CENTER+0:16,SOUTH+0:5")
        {
            FlickAppearance = TableRef.Public(2), FlickTick = 297,
            VisChildren = Of(new ScreenChild(400123, new TableRef(2, true)) { IsItem = true, Flick = new TableRef(5, true), FlickTick = 299 },
                new ScreenChild(7, TableRef.Public(3))),
        });
        d.Own.ScreenAdded.Add(new ScreenEntry(9, TableRef.Public(1), "EAST,1") { VisChildren = Of(new ScreenChild(8, TableRef.Public(1)) { Flick = TableRef.Public(4) }) });
        Assert.True(Codec.TryDecode(Codec.Encode(d), out Delta decoded, out ProtocolError error), error.ToString());
        Msg.AssertEqual(d, decoded);
        ScreenChild[] read = decoded.Own.ScreenChanged[0].VisChildren.Items;
        Assert.Equal(new TableRef(5, true), read[0].Flick);
        Assert.Equal(299, read[0].FlickTick);
        Assert.True(read[1].Flick.IsNone);
        Assert.Equal(0, read[1].FlickTick);
        Assert.Equal(TableRef.Public(4), decoded.Own.ScreenAdded[0].VisChildren.Items[0].Flick);
        Assert.Equal(Codec.Encode(d), Codec.Encode(decoded));
    }

    [Fact]
    public void A_flicking_child_is_written_after_its_look_under_the_looks_bit_6()
    {
        var own = new OwnBlock();
        own.ScreenChanged.Add(new ScreenEntry(40, TableRef.Public(1), null)
        {
            VisChildren = Of(new ScreenChild(300, new TableRef(3, true), true) { Flick = new TableRef(4, true), FlickTick = 200 }),
        });
        byte[] block = new byte[64];
        int n = Codec.EncodeOwnBlock(own, block);
        // as ScreenChildrenCodecTests' children alone, with the look 4 | 64 and, after the child's appearance (15), its flick (4 << 1 | private 1 = 9)
        // and the tick it started in (200: varuint 0xC8 0x01)
        Assert.Equal(new byte[] { 4, 0, 0, 0, 0, 1, 80, 2, 0, 0, 68, 1, 0xAC, 0x02, 15, 9, 0xC8, 0x01, 0 }, block.AsSpan(0, n).ToArray());
    }

    [Fact]
    public void A_bad_childs_flick_is_refused_at_both_ends()
    {
        static Delta With(ScreenChildren children)
        {
            Delta d = Msg.Delta(300);
            d.Own.ScreenChanged.Add(new ScreenEntry(1, TableRef.Public(1), null) { VisChildren = children });
            return d;
        }

        Assert.Throws<ProtocolException>(() => Codec.Encode(With(Of(new ScreenChild(2, TableRef.Public(1)) { Flick = TableRef.Public(1), FlickTick = -1 }))));
        Assert.Throws<ProtocolException>(() => Codec.Encode(With(Of(new ScreenChild(2, TableRef.Public(1)) { Flick = TableRef.Public(1) },
            new ScreenChild(3, TableRef.Public(1)) { FlickTick = 5 }))));
        Assert.Throws<ProtocolException>(() => Codec.Encode(With(Of(new ScreenChild(2, TableRef.Public(1)) { Flick = TableRef.Public((uint)Limits.MaxAppearanceTableEntries + 1) }))));

        byte[] good = Codec.Encode(With(Of(new ScreenChild(5, TableRef.Public(1)) { Flick = TableRef.Public(2), FlickTick = 7 })));
        // the private block ends: ... group 0, look 4 | 64, 1 child: id 5, appearance (1 << 2), its flick (2 << 1) from tick 7, 0 removed
        int look = good.Length - 7;
        Assert.Equal(new byte[] { 68, 1, 5, 4, 4, 7, 0 }, good.AsSpan(look).ToArray());
        Assert.True(Codec.TryDecode(good, out Delta _, out _));
        byte[] none = good[..(look + 4)].Concat(new byte[] { 0, 0 }).ToArray(); // the bit set and no child with a flick
        Assert.False(Codec.TryDecode(none, out Delta _, out _));
        byte[] alone = (byte[])good.Clone(); // the flicks bit without the children's
        alone[look] = 64;
        Assert.False(Codec.TryDecode(alone, out Delta _, out _));
        byte[] privateNone = (byte[])good.Clone(); // a private "none"
        privateNone[look + 4] = 1;
        Assert.False(Codec.TryDecode(privateNone, out Delta _, out _));

        // the replica refuses a child's flick its tables do not have
        var replica = new ReplicaWorld();
        Snapshot s = Msg.Snapshot(10, 0, 0, new[] { "/obj" });
        s.Own.ScreenAdded.Add(new ScreenEntry(5, TableRef.None, "WEST,2") { VisChildren = Of(new ScreenChild(6, TableRef.None) { Flick = new TableRef(4, true) }) });
        Assert.ThrowsAny<ProtocolException>(() => replica.Apply(s));
    }
}
