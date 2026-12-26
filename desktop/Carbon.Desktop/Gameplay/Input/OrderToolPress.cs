// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Construction;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>A press with an order armed gives the order for the tile under the cursor.</summary>
internal sealed class OrderToolPress(IWorldSession session, BuildPaletteState palette) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        switch (palette.ToolMode)
        {
            case BuildToolMode.Demolish:
                _ = session.TryDemolishStructure(press.Cursor, out _);
                return true;
            case BuildToolMode.Repair:
                _ = session.TryRepairStructure(press.TileX, press.TileY);
                return true;
            case BuildToolMode.Uninstall:
                _ = session.TryUninstallStructure(press.TileX, press.TileY);
                return true;
            case BuildToolMode.NoRoof:
                _ = session.TryToggleNoRoof(press.TileX, press.TileY, !session.ChunkWorld.Buildings.Roofs.IsNoRoofAt(press.TileX, press.TileY));
                return true;
            case BuildToolMode.None:
            case BuildToolMode.Place:
            default:
                return false;
        }
    }
}
