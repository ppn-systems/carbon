// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;

namespace Carbon.App.Hud.Common;

/// <summary>A view of the inventory made for drawing, which may hold something back from what is really there.</summary>
internal interface IDrawnInventory : IWorldInventoryView
{
    /// <summary>Gets what is really held.</summary>
    IWorldInventoryView Real { get; }
}
