using Godot;
using Anomaly.Client.Render;
using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Client;

// DV1434: the plumbing machines' half ducts and, while the active hand holds a plumbing tool, their free sides' arrows (Render/PlumbingMarkers).
public partial class GameScene
{
    private PlumbingMarkers _plumbingMarkers;
    private ReplicaTables _plumbingTables;

    private void StepPlumbingMarkers(in RenderPose pose, bool hasOwn)
    {
        ReplicaWorld replica = _feed?.Replica;
        if (replica == null)
            return;
        if (_plumbingMarkers == null)
        {
            _plumbingMarkers = new PlumbingMarkers { Name = "PlumbingMarkers" };
            AddChild(_plumbingMarkers);
        }
        if (_plumbingTables?.Replica != replica)
            _plumbingTables = new ReplicaTables(replica);
        _plumbingMarkers.Step(App.NowSeconds, _plumbingTables, replica, _icons, (int)MathF.Round(pose.X), (int)MathF.Round(pose.Y), pose.Z,
            hasOwn && HoldsPlumbingTool(replica));
    }

    private static bool HoldsPlumbingTool(ReplicaWorld replica)
    {
        HeldHandsView hands = HeldHands.Find(replica);
        TableRef held = hands.LeftActive ? hands.Left : hands.Right;
        return replica.TryGetAppearance(held, out AppearanceEntry look)
            && PlumbingMarks.IsTool(replica.ResolveResource(look.Icon), replica.ResolveString(look.IconState));
    }
}
