using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).
// ui-overhaul.md section 20 (package 6a): which picture is painted with the body zones while the anatomical focus is held, and which one is
// restored to its own drawing. The scene keeps the boards (Billboard) and applies each step; the decisions are here so they can be tested.

/// <summary>
/// What the focus does to the boards this frame. <see cref="Restore"/>: the board to put back to its own drawing first (null for none).
/// <see cref="Paint"/>: the board to paint with the zones of the focus's picture and the hovered zone (null: nothing to paint this frame).
/// <see cref="Moved"/>: the focused board or picture changed, so the zones' centres have to be found again.
/// </summary>
public readonly record struct FocusStep<TBoard>(TBoard Restore, TBoard Paint, bool Moved) where TBoard : class;

/// <summary>
/// The focus's paint state: the board and picture the zones are painted on and the zone under the crosshair. Whenever the focused board or picture
/// changes, the old board is restored before the new one is painted, so no board keeps the zones after the focus has moved on (the picture is
/// drawn the same as before, so a board that is not restored would keep its paint).
/// </summary>
public sealed class FocusPaint<TBoard, TPicture> where TBoard : class where TPicture : class
{
    /// <summary>The board painted now (null: none).</summary>
    public TBoard Board { get; private set; }

    /// <summary>The picture of <see cref="Board"/> the zones are painted for (null: none).</summary>
    public TPicture Picture { get; private set; }

    /// <summary>The zone under the crosshair, painted stronger (<see cref="AimZone.None"/>: none).</summary>
    public AimZone Hovered { get; private set; }

    /// <summary>The focus this frame: <paramref name="board"/> shows <paramref name="picture"/>, with <paramref name="hovered"/> under the crosshair.</summary>
    public FocusStep<TBoard> ShowZones(TBoard board, TPicture picture, AimZone hovered)
    {
        bool moved = !ReferenceEquals(board, Board) || !ReferenceEquals(picture, Picture);
        bool repaint = moved || hovered != Hovered;
        TBoard restore = moved ? Board : null;
        (Board, Picture, Hovered) = (board, picture, hovered);
        return new FocusStep<TBoard>(restore, repaint ? board : null, moved);
    }

    /// <summary>No focus this frame: the board painted until now is restored.</summary>
    public FocusStep<TBoard> Clear()
    {
        TBoard restore = Board;
        (Board, Picture, Hovered) = (null, null, AimZone.None);
        return new FocusStep<TBoard>(restore, null, false);
    }
}
