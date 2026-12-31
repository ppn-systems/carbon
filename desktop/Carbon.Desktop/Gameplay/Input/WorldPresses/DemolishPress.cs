// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>A right press, or the demolish key, pulls down what stands under the cursor.</summary>
internal sealed class DemolishPress(IWorldSession session) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        _ = session.Building.TryDemolishStructure(press.Cursor);
        return true;
    }
}
