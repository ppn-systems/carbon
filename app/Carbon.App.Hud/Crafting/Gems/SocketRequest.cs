// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Economy;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.Economy.Gems;
using Carbon.Items.Containers;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>One socket action the player confirmed on the forge window (ADR-093).</summary>
/// <param name="Action">What to do.</param>
/// <param name="SlotIndex">Item slot, or the slot of the rough gem or gem.</param>
/// <param name="SocketIndex">Socket of an insert or removal; the kind of a combination of all.</param>
/// <param name="GemSlotIndex">Bag slot of the gem an insert takes.</param>
internal sealed record SocketRequest(SocketAction Action, ushort SlotIndex, byte SocketIndex, ushort GemSlotIndex) : IForgeRequest
{
    public bool TrySend(IForgeSession forge) => this.Action switch
    {
        SocketAction.Insert => forge.TrySetGem(this.SlotIndex, this.SocketIndex, this.GemSlotIndex),
        SocketAction.Remove => forge.TryRemoveGem(this.SlotIndex, this.SocketIndex),
        SocketAction.Cut => forge.TryCutGem(this.SlotIndex),
        SocketAction.Combine => forge.TryCombineGems(this.SlotIndex),
        SocketAction.CombineAll => forge.TryCombineAllGems((GemKind)this.SocketIndex),
        _ => throw new InvalidOperationException($"No request for {this.Action}."),
    };
}
