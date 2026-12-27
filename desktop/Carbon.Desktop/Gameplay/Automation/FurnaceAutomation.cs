// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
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

    private bool TryFindNearestFurnace(out int x, out int y) => session.ChunkWorld.Hand.TryFindPiece(
        session.LocalPlayerInterpolatedPosition, StructureKind.Furnace, StructureKind.Furnace, InteractionReach.Station, out x, out y);
}
