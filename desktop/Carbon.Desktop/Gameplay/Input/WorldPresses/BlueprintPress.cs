// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>A press with a blueprint in place mode builds at the cursor, or begins the drag that will.</summary>
internal sealed class BlueprintPress(IBuildingRequests building, IWorldConstructionView construction, BuildPaletteState palette) : IPressHandler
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
            _ = building.TryPlaceStructure(press.TileX, press.TileY, type, palette.RotationFor(construction.StructureDefinitions, type));
        }
        else
        {
            palette.BeginDrag(press.TileX, press.TileY);
        }

        return true;
    }
}
