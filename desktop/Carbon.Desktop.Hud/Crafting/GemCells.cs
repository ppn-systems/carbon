// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells;
using Carbon.Items.Sockets;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>What each cell of the gem tab holds: a socket, a gem of the bag, and the gems of a combine.</summary>
internal static class GemCells
{
    public static ItemCellState Socket(in ForgeContext forge, in GemPlan plan, int index)
    {
        Gem set = plan.Target.Sockets[index];
        return set.IsValid ? ItemCellState.OfStack(forge.Rules, set.ItemId) : new ItemCellState { Empty = true };
    }

    public static ItemCellState Loose(in ForgeContext forge, byte code)
    {
        uint itemId = new Gem(code).ItemId;
        int owned = GemPlanner.Carried(forge.Slots, itemId);
        return ItemCellState.OfStack(forge.Rules, itemId, owned) with { Refused = owned == 0 };
    }

    // A gem the bag holds, an empty outline where one is missing, and after the arrow the gem that comes out.
    public static ItemCellState Combine(in ForgeContext forge, in GemPlan plan, int index) =>
        index == plan.Need ? ItemCellState.OfStack(forge.Rules, Gem.Of(plan.Loose.Kind, plan.Loose.Level + 1).ItemId)
        : index < plan.Held ? ItemCellState.OfStack(forge.Rules, plan.Target.ItemId)
        : new ItemCellState { Empty = true };
}
