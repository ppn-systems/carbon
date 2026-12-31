// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Gameplay.Automation;

/// <summary>The screenshot tool's <c>CARBON_OPEN_FURNACE</c>: asks for the nearest furnace until its window is in.</summary>
/// <param name="terrain">Where the hero and the furnaces stand.</param>
/// <param name="smelting">What opens a furnace.</param>
/// <param name="options">What the client does by itself.</param>
internal sealed class FurnaceAutomation(IWorldTerrainView terrain, IFurnaceSession smelting, AutomationOptions options)
{
    /// <summary>Gets whether a screenshot should wait for the furnace window (up to <paramref name="frame"/> 150).</summary>
    public bool IsCaptureWaiting(int frame) => options.OpenFurnace && smelting.Active is null && frame < 150;

    /// <summary>Takes the frame's step, after the furnace window followed the server.</summary>
    public void Step(int frame)
    {
        if (options.OpenFurnace && smelting.Active is null && frame >= 6 && frame % 10 == 6 && this.TryFindNearestFurnace(out int x, out int y))
        {
            _ = smelting.TryOpen(x, y);
        }
    }

    private bool TryFindNearestFurnace(out int x, out int y) => terrain.ChunkWorld.Hand.TryFindPiece(
        terrain.LocalPlayerInterpolatedPosition, StructureKind.Furnace, StructureKind.Furnace, InteractionReach.Station, out x, out y);
}
