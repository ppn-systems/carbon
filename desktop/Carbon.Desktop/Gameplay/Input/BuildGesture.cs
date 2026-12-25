// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Hud;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>What building does in a frame without a press: turning the blueprint, the palette's wheel, the end of a drag.</summary>
internal sealed class BuildGesture(IWorldSession session, HudOverlayRenderer hud)
{
    private readonly List<(int X, int Y)> _dragTiles = new(32);

    private BuildPaletteState Palette => hud.State.BuildPalette;

    /// <summary>Turns the blueprint in hand, when the rotate key was pressed with one.</summary>
    /// <returns>Whether it turned, and so took this frame's key.</returns>
    public bool TryRotate(bool pressed)
    {
        if (!pressed || !(this.IsPlacing || session.TryGetHeldKit(out _)))
        {
            return false;
        }

        this.Palette.RotateClockwise();
        return true;
    }

    /// <summary>Builds what a drag let go of now covers.</summary>
    public void EndDrag(in WorldPress press)
    {
        BuildPaletteState palette = this.Palette;
        if (!palette.IsDragging || press.Input.LeftMouseDown)
        {
            return;
        }

        if (this.IsPlacing)
        {
            StructureKind type = palette.SelectedStructure;
            StructureRotation rotation = palette.RotationFor(session.StructureDefinitions, type);
            BuildDragPlanner.CollectTiles(palette.DrawMode, palette.DragStartTileX, palette.DragStartTileY, press.TileX, press.TileY, _dragTiles);
            if (_dragTiles.Count == 1)
            {
                _ = session.TryPlaceStructure(_dragTiles[0].X, _dragTiles[0].Y, type, rotation);
            }
            else if (_dragTiles.Count > 1)
            {
                _ = session.TryPlaceStructureBatch(CollectionsMarshal.AsSpan(_dragTiles), type, rotation);
            }
        }

        palette.CancelDrag();
    }

    /// <summary>Gives the wheel to the palette when the pointer is over it.</summary>
    public void Wheel(in WorldPress press)
    {
        if (press.HudShown && press.Input.ScrollSlotDelta != 0)
        {
            _ = hud.BuildPalette.TryHandleBuildPaletteWheel(session, press.Input.MouseScreenPosition, press.Input.ScrollSlotDelta, press.Width, press.Height);
        }
    }

    /// <summary>Ends a drag without building.</summary>
    public void Cancel() => this.Palette.CancelDrag();

    private bool IsPlacing => this.Palette is { ToolMode: BuildToolMode.Place, SelectedStructure: not StructureKind.None };
}
