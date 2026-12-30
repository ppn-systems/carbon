// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Crafting;
using Carbon.Desktop.Hud.Crafting.Forge;

namespace Carbon.Desktop.Hud.Crafting.Drilling;

/// <summary>A press that drills: at most <paramref name="Attempts"/> attempts on the piece in a slot (ADR-197).</summary>
/// <param name="SlotIndex">Slot of the piece.</param>
/// <param name="Attempts">Most attempts.</param>
internal sealed record DrillRequest(ushort SlotIndex, byte Attempts) : IForgeRequest
{
    public bool TrySend(IForgeSession forge) => forge.TryDrill(this.SlotIndex, this.Attempts);
}
