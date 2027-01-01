// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World;
using Carbon.App.Abstractions.World.Construction;
using Carbon.App.Abstractions.World.Ports;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>A press with a build hammer in hand opens the build palette, if it is closed.</summary>
internal sealed class HammerPress(IWorldInventoryView inventory, BuildPaletteState palette) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (palette.IsOpen || !inventory.TryGetHeld(out ItemArchetype? item) || item.Category != ItemCategory.Tool ||
            (item.Capabilities & ToolCapabilities.Build) == 0)
        {
            return false;
        }

        palette.IsOpen = true;
        return true;
    }
}
