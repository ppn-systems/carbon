// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Crafting;
using Carbon.Desktop.Hud.Crafting.Forge;

namespace Carbon.Desktop.Hud.Crafting.Enhancing;

/// <summary>One series of forging attempts the player confirmed (ADR-024, ADR-197).</summary>
/// <param name="SlotIndex">The slot of the piece.</param>
/// <param name="ProtectionItemId">The protection scroll to spend, or 0.</param>
/// <param name="Attempts">Most attempts to make.</param>
internal sealed record EnhanceRequest(ushort SlotIndex, ushort ProtectionItemId, byte Attempts) : IForgeRequest
{
    public bool TrySend(IForgeSession forge) => forge.TryUpgrade(this.SlotIndex, this.ProtectionItemId, this.Attempts);
}
