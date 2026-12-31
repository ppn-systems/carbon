// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>A press with an order armed gives the order for the tile under the cursor.</summary>
internal sealed class OrderToolPress(IBuildingRequests building, IWorldTerrainView terrain, BuildPaletteState palette) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        switch (palette.ToolMode)
        {
            case BuildToolMode.Demolish:
                _ = building.TryDemolishStructure(press.Cursor);
                return true;
            case BuildToolMode.Repair:
                _ = building.TryRepairStructure(press.TileX, press.TileY);
                return true;
            case BuildToolMode.Uninstall:
                _ = building.TryUninstallStructure(press.TileX, press.TileY);
                return true;
            case BuildToolMode.NoRoof:
                _ = building.TryToggleNoRoof(press.TileX, press.TileY, !terrain.ChunkWorld.Buildings.Roofs.IsNoRoofAt(press.TileX, press.TileY));
                return true;
            case BuildToolMode.None:
            case BuildToolMode.Place:
            default:
                return false;
        }
    }
}
