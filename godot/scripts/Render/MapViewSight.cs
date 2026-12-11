using System.Collections.Generic;
using Godot;
using Anomaly.Client.Light;

namespace Anomaly.Client.Render;

/// <summary>
/// D383: what the open map views look at (a tgui ByondUi map: the camera consoles, the gateway control console, the pod launcher; an AI's
/// multicamera or popup window), and the render layer that draws another level for them alone. The client draws only its own level's
/// multi-z stack (D325); a map view whose eye is on another level (the gateway's destination, the pod launcher's CentCom bay) has that
/// level's chunks, things and lamps near its eye drawn on <see cref="LightLayer.MapViewLayer"/>, which only the map views' cameras hold:
/// the main camera, the mirrors' and the photos' cull it, and the own stack's lamps and sun neither light it nor take its shadows.
/// </summary>
public static class MapViewSight
{
    /// <summary>A map view's eye: the tile it is drawn around and how far from it, in tiles, it can see.</summary>
    public readonly record struct Eye(int X, int Y, int Z, int Reach)
    {
        /// <summary>Whether a tile rectangle on level <paramref name="z"/> reaches within the eye's sight.</summary>
        public bool Sees(int x1, int y1, int x2, int y2, int z)
            => z == Z && x2 >= X - Reach && x1 <= X + Reach && y2 >= Y - Reach && y1 <= Y + Reach;

        /// <summary>Whether a point on level <paramref name="z"/> is within the eye's sight, widened by <paramref name="margin"/> tiles.</summary>
        public bool Sees(float x, float y, int z, float margin = 0f)
            => z == Z && System.Math.Abs(x - X) <= Reach + margin && System.Math.Abs(y - Y) <= Reach + margin;
    }

    private static readonly Dictionary<object, Eye> _byView = new();
    private static readonly List<Eye> _eyes = new();

    /// <summary>Counts the changes of <see cref="Eyes"/>, so a reader rebuilds what it keeps from them only when they change.</summary>
    public static int Version { get; private set; }

    /// <summary>The eyes of the map views drawn now, one per view.</summary>
    public static IReadOnlyList<Eye> Eyes => _eyes;

    /// <summary>A map view draws around <paramref name="eye"/> this frame.</summary>
    public static void Look(object view, Eye eye)
    {
        if (_byView.TryGetValue(view, out Eye had) && had == eye)
            return;
        _byView[view] = eye;
        Changed();
    }

    /// <summary>A map view shows nothing (static, closed, gone).</summary>
    public static void Close(object view)
    {
        if (_byView.Remove(view))
            Changed();
    }

    private static void Changed()
    {
        _eyes.Clear();
        _eyes.AddRange(_byView.Values);
        Version++;
    }

    // ---- the render layer of another level ----

    private static readonly StringName OwnLayers = "anomaly_own_layers", OwnVisible = "anomaly_own_visible";

    /// <summary>
    /// Puts every visual of <paramref name="root"/>'s tree on the map views' layer (<paramref name="isolated"/>) or back on its own layers.
    /// Cheap when nothing changed: a visual already where it belongs is only read. A visual whose own code set new layers while isolated
    /// (a picture that began to cast a shadow) keeps them as its own.
    /// </summary>
    public static void Apply(Node root, bool isolated)
    {
        if (root is VisualInstance3D visual)
            ApplyOne(visual, isolated);
        int count = root.GetChildCount();
        for (int i = 0; i < count; i++)
            Apply(root.GetChild(i), isolated);
    }

    /// <summary>One visual onto the map views' layer or back (<see cref="Apply"/>).</summary>
    public static void ApplyOne(VisualInstance3D visual, bool isolated)
    {
        // an occluder of another level would hide the own level's things from the main camera: it stays off while isolated
        if (visual is OccluderInstance3D occluder)
        {
            if (isolated && !occluder.HasMeta(OwnVisible))
            {
                occluder.SetMeta(OwnVisible, occluder.Visible);
                occluder.Visible = false;
            }
            else if (!isolated && occluder.HasMeta(OwnVisible))
            {
                occluder.Visible = (bool)occluder.GetMeta(OwnVisible);
                occluder.RemoveMeta(OwnVisible);
            }
            return;
        }
        uint layers = visual.Layers;
        if (isolated)
        {
            uint own = visual.HasMeta(OwnLayers) ? (uint)visual.GetMeta(OwnLayers) : layers;
            if (layers == Isolated(own))
                return;
            // first isolated, or its own code changed its layers meanwhile: those are its own now
            visual.SetMeta(OwnLayers, layers);
            SetLayers(visual, Isolated(layers));
        }
        else if (visual.HasMeta(OwnLayers))
        {
            uint own = (uint)visual.GetMeta(OwnLayers);
            visual.RemoveMeta(OwnLayers);
            if (layers != own)
                SetLayers(visual, own);
        }
    }

    // a mirror's twin (MirrorOnlyLayer) is no part of a map view's picture: on no layer at all
    private static uint Isolated(uint own) => (own & ~LightLayer.MirrorOnlyLayer) == 0 ? 0u : LightLayer.MapViewLayer;

    // Godot 4.7 (Forward+) keeps a geometry's light pairs across a layer change and cannot unpair it later from a lamp whose cull mask leaves
    // out the new layer (Billboard.Apply): hidden for the change, it has no pairs.
    private static void SetLayers(VisualInstance3D visual, uint layers)
    {
        bool shown = visual.Visible;
        if (shown)
            visual.Visible = false;
        visual.Layers = layers;
        if (shown)
            visual.Visible = true;
    }
}
