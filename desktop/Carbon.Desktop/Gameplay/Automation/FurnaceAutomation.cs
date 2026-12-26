// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Gameplay.Automation;

/// <summary>The screenshot tool's <c>CARBON_OPEN_FURNACE</c>: asks for the nearest furnace until its window is in.</summary>
/// <param name="session">World session.</param>
/// <param name="options">What the client does by itself.</param>
internal sealed class FurnaceAutomation(IWorldSession session, AutomationOptions options)
{
    /// <summary>Gets whether a screenshot should wait for the furnace window (up to <paramref name="frame"/> 150).</summary>
    public bool IsCaptureWaiting(int frame) => options.OpenFurnace && session.Smelting.Active is null && frame < 150;

    /// <summary>Takes the frame's step, after the furnace window followed the server.</summary>
    public void Step(int frame)
    {
        if (options.OpenFurnace && session.Smelting.Active is null && frame >= 6 && frame % 10 == 6 && this.TryFindNearestFurnace(out int x, out int y))
        {
            _ = session.Smelting.TryOpen(x, y);
        }
    }

    private bool TryFindNearestFurnace(out int x, out int y)
    {
        x = 0;
        y = 0;
        float tile = session.ChunkWorld.TileSize;
        Vector2 me = session.LocalPlayerInterpolatedPosition;
        int ptx = (int)MathF.Floor(me.X / tile);
        int pty = (int)MathF.Floor(me.Y / tile);
        int best = int.MaxValue;
        BuildingGrid buildings = session.ChunkWorld.Buildings;
        for (int dy = -StationReach.StructureTiles; dy <= StationReach.StructureTiles; dy++)
        {
            for (int dx = -StationReach.StructureTiles; dx <= StationReach.StructureTiles; dx++)
            {
                int wx = ptx + dx;
                int wy = pty + dy;
                int d = (dx * dx) + (dy * dy);
                if (d < best &&
                    buildings.TryGetStructure(wx, wy, out StructureTile st) &&
                    st.Type == StructureKind.Furnace &&
                    !st.IsDestroyed &&
                    StationReach.CanReachTile(buildings, me, tile, wx, wy, StationReach.StructureTiles))
                {
                    best = d;
                    x = wx;
                    y = wy;
                }
            }
        }

        return best != int.MaxValue;
    }
}
