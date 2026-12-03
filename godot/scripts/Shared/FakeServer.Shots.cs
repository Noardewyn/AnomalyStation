using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).
// The scripted shot scenarios' fake data (GameScene.Interaction's ANOMALY_SHOT, ui-overhaul.md 18): a pile of tools on a tile for the "Things here"
// grid, and a worn backpack's Storages message for the Tab inventory's column. Dev and fake paths only: the real server never runs this.
public sealed partial class FakeServer
{
    private Thing ShotTool(int k, Where where)
    {
        (string name, string path, string icon, string state) = BeltTools[k % BeltTools.Length];
        var t = new Thing { Id = ThingIdBase + _things.Count, Name = name, TypePath = path, TypeIndex = TypeOf(path), Icon = icon, State = state, Where = where };
        _things.Add(t);
        return t;
    }

    /// <summary><paramref name="count"/> more tools lying on the tile of the thing <paramref name="near"/> (none when it is not on a floor); sent with the next delta.</summary>
    public void ShotPile(long near, int count)
    {
        if (!InventoryOn || ThingById(near) is not { Where: Where.Floor } at)
            return;
        for (int i = 0; i < count; i++)
            Place(ShotTool(i, Where.Floor), (at.X, at.Y));
    }

    /// <summary>A worn backpack of <paramref name="slots"/> slots holding <paramref name="items"/> tools, as the server's Storages message lists it.</summary>
    public void ShotBackpack(int slots, int items)
    {
        if (!InventoryOn)
            return;
        var contents = new List<StorageItem>();
        for (int i = 0; i < Math.Min(items, slots); i++)
        {
            Thing t = ShotTool(i, Where.Storage);
            contents.Add(new StorageItem(t.Id, t.Name, AppearanceOf(t), 0));
        }
        long bag = ThingIdBase + _things.Count + 1000;
        _outbox.Add(Codec.Encode(new StoragesMessage
        {
            Storages = new[] { new CarriedStorage { Entity = bag, Place = StoragePlace.Back, Name = "backpack", Slots = slots, Used = contents.Count * 2, Limit = slots * 2, Items = contents } },
        }));
    }
}
