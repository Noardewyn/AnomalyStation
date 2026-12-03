using System.Collections.Generic;
using Anomaly.Client.Render;
using Anomaly.Client.Shared.World;
using Anomaly.Protocol;
using Godot;

namespace Anomaly.Client;

// Protocol version 102 (DV822): tg's gas visuals (datum_pipeline.dm:298-361). A pipe's vis_contents hold its pipenet's gas visual, an
// overlay of the pipe's own shape in !pipe_gas_overlays.dmi that tg tints by the pipenet's gas (CalculateGasmixColor) and fades to each new
// colour over 0.5 s (ChangeColor's animate). The server sends that overlay white in the pipe's appearance and its colour as the entity's
// GasColour: the pipe's picture leaves the overlay out, and the overlay lies over the pipe as its own quad in that colour, so a new colour
// changes one instance's tint and no picture.
public partial class MapRenderer
{
    private const string GasOverlayIcon = "icons/obj/pipes_n_cables/!pipe_gas_overlays.dmi";

    /// <summary>tg's ChangeColor: animate(src, color = new_color, time = 0.5 SECONDS).</summary>
    private const double GasFadeSeconds = 0.5;

    private readonly HashSet<StaticRecord> _gasFades = new();

    private bool IsGasOverlay(TableRef overlay)
        => _replica != null && _replica.TryGetAppearance(overlay, out AppearanceEntry o) && _replica.ResolveResource(o.Icon) == GasOverlayIcon;

    private bool HasGasOverlay(StaticRecord record)
    {
        if (record.Placed.Kind != PlacedKind.FloorDecal || !_replica.TryGetAppearance(record.Entity.State.Appearance, out AppearanceEntry entry))
            return false;
        foreach (TableRef overlay in entry.Overlays)
            if (IsGasOverlay(overlay))
                return true;
        return false;
    }

    // The gas overlays of a pipe lying on the floor, each a quad a hair over the pipe in the pipe's gas colour.
    private void AddGasOverlays(StaticRecord record, Vector3 center)
    {
        record.GasInstances.Clear();
        if (!HasGasOverlay(record) || !_replica.TryGetAppearance(record.Entity.State.Appearance, out AppearanceEntry entry))
            return;
        Placed p = record.Placed;
        record.GasShown = GasTint(record.Entity.State.GasColour);
        record.GasFrom = record.GasShown;
        record.SeenGasColour = record.Entity.State.GasColour;
        foreach (TableRef overlay in entry.Overlays)
        {
            if (!IsGasOverlay(overlay) || !_atlas.TryPictureFacing(_tables, overlay, (byte)FacingOf(record), trim: true, out int id))
                continue;
            var instance = new PropInstance
            {
                Transform = new Transform3D(GasBasis(p.Scale, record.GasShown), center + new Vector3(p.OffsetX, 0f, -p.OffsetY)),
                // over the pipe and under the next rank of the floor's stack (FloorLayers.RankStep)
                Color = new Color(PieceParts.ModeFloorDecal / 8f, (p.Height + FloorLayers.RankStep * 0.5f) * PieceParts.LiftScale, 0, 0),
                Custom = new Color(id % 2048, id / 2048, 0, 1),
            };
            record.Instances.Add(instance);
            record.Batch.Quads.Add(instance);
            record.GasInstances.Add(instance);
        }
        if (record.GasInstances.Count > 0)
        {
            record.Batch.Dirty = true;
            _dirty.Add(record.Batch);
        }
    }

    // A new gas colour: the overlay fades to it from the colour it shows now.
    private void NoteGasColour(StaticRecord record)
    {
        uint colour = record.Entity.State.GasColour;
        if (colour == record.SeenGasColour)
            return;
        record.SeenGasColour = colour;
        if (record.GasInstances.Count == 0)
            return;
        record.GasFrom = record.GasShown;
        record.GasFadeStart = _clock;
        _gasFades.Add(record);
    }

    private void StepGasFades()
    {
        if (_gasFades.Count == 0)
            return;
        List<StaticRecord> done = null;
        foreach (StaticRecord record in _gasFades)
        {
            Color target = GasTint(record.SeenGasColour);
            float t = (float)System.Math.Clamp((_clock - record.GasFadeStart) / GasFadeSeconds, 0.0, 1.0);
            record.GasShown = record.GasFrom.Lerp(target, t);
            foreach (PropInstance instance in record.GasInstances)
                record.Batch.SetQuadTransform(instance, new Transform3D(GasBasis(record.Placed.Scale, record.GasShown), instance.Transform.Origin));
            if (t >= 1f || record.GasInstances.Count == 0)
                (done ??= new List<StaticRecord>()).Add(record);
        }
        if (done != null)
            foreach (StaticRecord record in done)
                _gasFades.Remove(record);
    }

    // 0x01RRGGBB as a colour; none is tg's default black (the gas visual's color = COLOR_BLACK).
    private static Color GasTint(uint colour)
        => new Color(((colour >> 16) & 0xFF) / 255f, ((colour >> 8) & 0xFF) / 255f, (colour & 0xFF) / 255f);

    // A flat picture's look in its instance basis (prop_atlas.gdshaderinc): its tuned size in the linear part, the colour factors in the third column.
    private static Basis GasBasis(float scale, Color tint)
        => new Basis(new Vector3(scale, 0f, 0f), new Vector3(0f, scale, 0f), new Vector3(1f - tint.R, 1f - tint.G, tint.B));
}
