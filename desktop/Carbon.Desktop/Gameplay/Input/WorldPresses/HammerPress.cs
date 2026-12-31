// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>A press with a build hammer in hand opens the build palette, if it is closed.</summary>
internal sealed class HammerPress(IWorldSession session, BuildPaletteState palette) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (palette.IsOpen || !session.TryGetHeld(out ItemArchetype? item) || item.Category != ItemCategory.Tool ||
            (item.Capabilities & ToolCapabilities.Build) == 0)
        {
            return false;
        }

        palette.IsOpen = true;
        return true;
    }
}
