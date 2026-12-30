// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Crafting.Gems;

/// <summary>What the sockets and the combine row of the gem tab hold.</summary>
internal static class GemCells
{
    public static ItemCellState Socket(in ForgeContext forge, in GemPlan plan, int index)
    {
        Gem set = plan.Target.Sockets[index];
        return set.IsValid ? ItemCellState.OfStack(forge.Rules, forge.Rules.Gems.ItemOf(set)) : new ItemCellState { Empty = true };
    }

    // A gem the bag holds, an empty outline where one is missing, and after the arrow the gem that comes out.
    public static ItemCellState Combine(in ForgeContext forge, in GemPlan plan, int index) =>
        index == plan.Need ? ItemCellState.OfStack(forge.Rules, forge.Rules.Gems.ItemOf(plan.Result))
        : index < plan.Held ? ItemCellState.OfStack(forge.Rules, plan.Target.ItemId)
        : new ItemCellState { Empty = true };
}
