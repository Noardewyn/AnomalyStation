using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Anomaly.Client.Render;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;

namespace Anomaly.Client;

// ui-overhaul.md section 20 (package 6a): the anatomical focus. While its key is held, the mob the crosshair picks shows its body zones on its
// picture (Billboard.ShowZones, painted by AnatomicalFocus.Tint) and the zones are named beside it (Hud/AnatomicalFocusView). It selects nothing:
// the zone still comes from the look (UpdateInteraction's hover). Which board is painted or restored is decided by FocusPaint (Shared/Play).
public partial class GameScene
{
    private Hud.AnatomicalFocusView _focusView;

    // The boards painted now and the centres of the painted picture's zones (for the tags)
    private readonly FocusPaint<Billboard, ComposedRaster> _focusPaint = new();
    private Dictionary<AimZone, (double X, double Y)> _focusAnchors;
    private HashSet<AimZone> _focusMissing = new(); // the zones whose area is lost (their tags read MISSING)

    // Runs each frame from UpdateInteraction. aiming: the crosshair picks in view (not cursor mode); hit: what it picks.
    private void UpdateAnatomicalFocus(Camera3D camera, bool aiming, PickHit hit)
    {
        bool held = aiming && !_mouse.CursorMode && !KeyboardTaken && !PanelsOpen && FocusKeyHeld();
        _focusView.SetBanner(held, KeyLabel(PlayAction.AnatomicalFocus));
        string type = null;
        if (held && hit.Kind == TargetKind.Entity && _feed.Replica?.TryGet(hit.Id, out ReplicaEntity aimed) == true)
            type = aimed.TypePath;
        long id = AnatomicalFocus.Target(held, hit.Kind == TargetKind.Entity ? hit.Id : 0, type, hit.Distance);
        FocusPicture picture = id != 0 ? _entities.FocusOf(id) : null;
        FocusKind kind = picture == null ? FocusKind.None : AnatomicalFocus.KindOf(type, picture.Zones != null);
        if (kind != FocusKind.Zones)
            RestoreFocusBoard(_focusPaint.Clear());
        switch (kind)
        {
            case FocusKind.Zones:
                AimZone hovered = _entities.AimZoneAt(id, hit.IconX, hit.IconY, hit.Picture);
                FocusStep<Billboard> step = _focusPaint.ShowZones(picture.Board, picture.Picture, hovered);
                RestoreFocusBoard(step);
                if (step.Moved)
                {
                    _focusAnchors = AnatomicalFocus.Anchors(picture.Zones, picture.Picture.Image.Width, picture.Picture.Image.Height);
                    _focusMissing = AnatomicalFocus.MissingZones(picture.Zones, picture.Missing);
                }
                if (step.Paint != null)
                    step.Paint.ShowZones(AnatomicalFocus.Tint(picture.Picture.Image, picture.Zones, hovered, picture.Missing), picture.Picture, blended: _focusMissing.Count > 0);
                _focusView.ShowZones(camera, _focusPaint.Board, _focusAnchors, picture.Picture.Image.Width, picture.Picture.Image.Height, hovered, _focusMissing);
                break;
            case FocusKind.WholeBody:
                _focusView.ShowWholeBody(camera, picture.Board);
                break;
            default:
                _focusView.ClearFocus();
                break;
        }
    }

    // The board of a step goes back to its own drawing (a board freed since it was painted is skipped).
    private void RestoreFocusBoard(FocusStep<Billboard> step)
    {
        if (step.Restore != null && IsInstanceValid(step.Restore))
            step.Restore.ShowZones(null, null);
    }

    // Whether a binding of the anatomical focus is held: every key of one binding ("Shift_V" is Shift with V) is down. A mouse button is no key here.
    private bool FocusKeyHeld() => _options.Bindings.KeysOf(PlayAction.AnatomicalFocus)
        .Any(binding => binding.Split('_').All(token => Enum.TryParse(token, out Key key) && Input.IsPhysicalKeyPressed(key)));
}
