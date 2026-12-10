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
// the zone still comes from the look (UpdateInteraction's hover).
public partial class GameScene
{
    private Hud.AnatomicalFocusView _focusView;

    // What the focus paints now: the picture's billboard, the picture, the zone under the crosshair and the centres of its zones (for the picture)
    private Billboard _focusBoard;
    private ComposedRaster _focusRaster;
    private AimZone _focusHover;
    private Dictionary<AimZone, (double X, double Y)> _focusAnchors;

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
            LetGoOfFocus();
        switch (kind)
        {
            case FocusKind.Zones:
                AimZone hovered = _entities.AimZoneAt(id, hit.IconX, hit.IconY, hit.Picture);
                if (!ReferenceEquals(picture.Board, _focusBoard) || !ReferenceEquals(picture.Picture, _focusRaster) || hovered != _focusHover)
                {
                    if (!ReferenceEquals(picture.Picture, _focusRaster) || !ReferenceEquals(picture.Board, _focusBoard))
                        _focusAnchors = AnatomicalFocus.Anchors(picture.Zones, picture.Picture.Image.Width, picture.Picture.Image.Height);
                    picture.Board.ShowZones(AnatomicalFocus.Tint(picture.Picture.Image, picture.Zones, hovered), picture.Picture);
                    (_focusBoard, _focusRaster, _focusHover) = (picture.Board, picture.Picture, hovered);
                }
                _focusView.ShowZones(camera, _focusBoard, _focusAnchors, _focusRaster.Image.Width, _focusRaster.Image.Height, _focusHover);
                break;
            case FocusKind.WholeBody:
                _focusView.ShowWholeBody(camera, picture.Board);
                break;
            default:
                _focusView.ClearFocus();
                break;
        }
    }

    // The picture goes back to its own drawing.
    private void LetGoOfFocus()
    {
        if (_focusBoard != null && IsInstanceValid(_focusBoard))
            _focusBoard.ShowZones(null, null);
        (_focusBoard, _focusRaster, _focusAnchors) = (null, null, null);
        _focusHover = AimZone.None;
    }

    // Whether a binding of the anatomical focus is held: every key of one binding ("Shift_V" is Shift with V) is down. A mouse button is no key here.
    private bool FocusKeyHeld() => _options.Bindings.KeysOf(PlayAction.AnatomicalFocus)
        .Any(binding => binding.Split('_').All(token => Enum.TryParse(token, out Key key) && Input.IsPhysicalKeyPressed(key)));
}
