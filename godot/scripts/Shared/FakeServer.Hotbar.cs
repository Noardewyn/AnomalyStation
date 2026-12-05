using System.Linq;
using Anomaly.Net;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).
// The FakeServer's Hotbar message (on with FakeServerOptions.Inventory): the names of the items in the hands, as the real server sends them (the
// belt hotbar the message was made for is retired, ui-overhaul.md section 10: its cells are always empty). The dev command "toolbelt" puts on a toolbelt of tg's seven tools, a pen in the left pocket and an ID card in the ID slot
// (those that are empty), for the bottom slots' screenshots and the scroll strip. It is a script, not tg: no do_after, no sounds, no stun.

public sealed partial class FakeServer
{
    private const string BeltPath = "/obj/item/storage/belt/utility/full", PenPath = "/obj/item/pen", CardPath = "/obj/item/card/id";

    // the fake's SlotDefs indices of the left pocket and the ID slot
    private const int LeftPocketIndex = 6, IdIndex = 2;

    // tg's seven tools of /obj/item/storage/belt/utility/full (belt.dm:79), with their tg icons
    private static readonly (string Name, string Path, string Icon, string State)[] BeltTools =
    {
        ("screwdriver", "/obj/item/screwdriver", ToolsIcon, "screwdriver"),
        ("wrench", "/obj/item/wrench", ToolsIcon, "wrench"),
        ("welding tool", "/obj/item/weldingtool", ToolsIcon, "welder"),
        ("crowbar", "/obj/item/crowbar", ToolsIcon, "crowbar"),
        ("wirecutters", "/obj/item/wirecutters", ToolsIcon, "cutters"),
        ("multitool", "/obj/item/multitool", "icons/obj/devices/tool.dmi", "multitool"),
        ("cable coil", "/obj/item/stack/cable_coil", "icons/obj/stack_objects.dmi", "coil"),
    };

    private HotbarMessage _hotbarSent;

    /// <summary>The ids of the worn belt's contents in their order, empty without a belt with a storage (the tests).</summary>
    public IReadOnlyList<long> BeltContentIds => _slotItems[BeltSlot] is { IsStorage: true } belt ? belt.Contents.Select(t => t.Id).ToList() : Array.Empty<long>();

    // The kit's types exist from the join on: a tool dropped later is an entity of a type the client knows (a Delta adds no types).
    private void InitHotbar()
    {
        foreach (var tool in BeltTools)
            TypeOf(tool.Path);
        TypeOf(BeltPath);
        TypeOf(PenPath);
        TypeOf(CardPath);
    }

    private Thing NewThing(string name, string path, string icon, string state)
    {
        Thing t = new() { Id = ThingIdBase + _things.Count, Name = name, TypePath = path, TypeIndex = TypeOf(path), Icon = icon, State = state, Where = Where.Slot };
        _things.Add(t);
        return t;
    }

    // The dev command "toolbelt": the kit into the empty belt, left pocket and ID slots.
    private void GiveToolbelt(List<string> replies)
    {
        if (!InventoryOn)
        {
            replies.Add("The fake server's inventory is off (--fake-inventory).");
            return;
        }
        if (_slotItems[BeltSlot] == null)
        {
            Thing belt = NewThing("toolbelt", BeltPath, "icons/obj/clothing/belts.dmi", "utility");
            belt.IsStorage = true;
            foreach (var tool in BeltTools)
            {
                Thing t = NewThing(tool.Name, tool.Path, tool.Icon, tool.State);
                t.IsWelder = tool.Path == "/obj/item/weldingtool";
                t.Where = Where.Storage;
                t.Parent = belt;
                belt.Contents.Add(t);
            }
            _slotItems[BeltSlot] = belt;
        }
        if (_slotItems[LeftPocketIndex] == null)
            _slotItems[LeftPocketIndex] = NewThing("pen", PenPath, "icons/obj/service/bureaucracy.dmi", "pen");
        if (_slotItems[IdIndex] == null)
            _slotItems[IdIndex] = NewThing("identification card", CardPath, "icons/obj/card.dmi", "card_grey");
        replies.Add("You put on a toolbelt of seven tools; a pen and an ID card where there was room.");
    }

    // After the tick's commands, before its Delta: the Hotbar message when the held names changed, as the real server's.
    private void BuildHotbar()
    {
        var now = new HotbarMessage { Bar = true, LeftHand = _hands[0]?.Name, RightHand = _hands[1]?.Name };
        if (now.Equals(_hotbarSent))
            return;
        _hotbarSent = now;
        _outbox.Add(Codec.Encode(now));
    }
}
