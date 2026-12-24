// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Hosting;

/// <summary>Wears the item a player holds and hands back the slot to send. Call under the world lock.</summary>
internal interface IHeldItemWear
{
    /// <returns>Whether the slot changed.</returns>
    bool TryWearHeldItem(PlayerState state, in ItemSlot held, float loss, out ItemSlot updated);
}
