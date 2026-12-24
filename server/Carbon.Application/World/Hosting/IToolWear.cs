// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Hosting;

/// <summary>Wears down the item a player holds. Call under the world lock.</summary>
internal interface IToolWear
{
    void WearHeldItem(PlayerState state, in ItemSlot held, float loss);
}
