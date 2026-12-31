// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Construction;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>A right press with a blueprint or an order in hand puts it away.</summary>
internal sealed class DropToolPress(BuildPaletteState palette) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!palette.HasActiveTool)
        {
            return false;
        }

        palette.ClearTool();
        return true;
    }
}
