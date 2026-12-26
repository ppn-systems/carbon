// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>One forging attempt the player confirmed (ADR-024).</summary>
/// <param name="SlotIndex">The slot of the piece.</param>
/// <param name="ProtectionItemId">The protection scroll to spend, or 0.</param>
internal sealed record EnhanceRequest(ushort SlotIndex, ushort ProtectionItemId) : IForgeRequest
{
    public bool TrySend(IForgeSession forge) => forge.TryUpgrade(this.SlotIndex, this.ProtectionItemId);
}
