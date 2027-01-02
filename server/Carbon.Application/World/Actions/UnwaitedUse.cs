// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Actions;

/// <summary>The uses from the hand that start no wait: what is lit, and a bag. Called only under the world lock.</summary>
internal sealed class UnwaitedUse(LitItemUse lit, BagUse bags)
{
    private readonly LitItemUse _lit = lit ?? throw new ArgumentNullException(nameof(lit));
    private readonly BagUse _bags = bags ?? throw new ArgumentNullException(nameof(bags));

    /// <summary>Returns whether <paramref name="item"/> is one of these, used or refused.</summary>
    public bool TryUse(PlayerState state, ItemArchetype item, in ItemSlot activeSlot) =>
        _lit.TryUse(state, item, in activeSlot) || _bags.TryUse(state, item, in activeSlot);
}
