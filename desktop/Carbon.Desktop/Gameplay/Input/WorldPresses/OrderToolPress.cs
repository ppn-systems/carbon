// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Construction;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>A press with an order armed gives the order for the tile under the cursor.</summary>
internal sealed class OrderToolPress(IWorldSession session, BuildPaletteState palette) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        switch (palette.ToolMode)
        {
            case BuildToolMode.Demolish:
                _ = session.Building.TryDemolishStructure(press.Cursor);
                return true;
            case BuildToolMode.Repair:
                _ = session.Building.TryRepairStructure(press.TileX, press.TileY);
                return true;
            case BuildToolMode.Uninstall:
                _ = session.Building.TryUninstallStructure(press.TileX, press.TileY);
                return true;
            case BuildToolMode.NoRoof:
                _ = session.Building.TryToggleNoRoof(press.TileX, press.TileY, !session.ChunkWorld.Buildings.Roofs.IsNoRoofAt(press.TileX, press.TileY));
                return true;
            case BuildToolMode.None:
            case BuildToolMode.Place:
            default:
                return false;
        }
    }
}
