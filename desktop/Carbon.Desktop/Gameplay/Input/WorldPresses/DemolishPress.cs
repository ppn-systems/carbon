// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>A right press, or the demolish key, pulls down what stands under the cursor.</summary>
internal sealed class DemolishPress(IBuildingRequests building) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        _ = building.TryDemolishStructure(press.Cursor);
        return true;
    }
}
