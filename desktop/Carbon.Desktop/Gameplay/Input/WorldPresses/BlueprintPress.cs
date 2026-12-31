// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Construction;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>A press with a blueprint in place mode builds at the cursor, or begins the drag that will.</summary>
internal sealed class BlueprintPress(IWorldSession session, BuildPaletteState palette) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        StructureKind type = palette.SelectedStructure;
        if (palette.ToolMode != BuildToolMode.Place || type == StructureKind.None)
        {
            return false;
        }

        if (palette.DrawMode == BuildDrawMode.SingleTile)
        {
            _ = session.Building.TryPlaceStructure(press.TileX, press.TileY, type, palette.RotationFor(session.StructureDefinitions, type));
        }
        else
        {
            palette.BeginDrag(press.TileX, press.TileY);
        }

        return true;
    }
}
