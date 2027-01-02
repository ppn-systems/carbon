// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.Crafting.Forge;
using Carbon.App.Hud.ItemCells;
using Carbon.Items.Containers;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>What the sockets of the gem tab hold.</summary>
internal static class GemCells
{
    public static ItemCellState Socket(in ForgeContext forge, in GemPlan plan, int index)
    {
        Gem set = plan.Target.Sockets[index];
        return set.IsValid ? ItemCellState.OfStack(forge.Rules, forge.Rules.Gems.ItemOf(set)) : new ItemCellState { Empty = true };
    }
}
