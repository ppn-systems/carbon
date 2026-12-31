// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Pets;

namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>Immutable client-side snapshot of the stable (ADR-104).</summary>
/// <param name="Serial">Grows with every message of the server, so a result is shown once.</param>
/// <param name="Result">What the last request or event did.</param>
/// <param name="Presence">Where the chosen pet is.</param>
/// <param name="ActiveSlot">The chosen pet's slot, or -1.</param>
/// <param name="ActiveNetworkId">The entity of the pet that is out, or 0.</param>
/// <param name="Hint">What the pet's trait points at, in world pixels.</param>
/// <param name="Slots">The stable.</param>
public sealed record PetView(
    uint Serial,
    PetResult Result,
    PetPresence Presence,
    int ActiveSlot,
    ulong ActiveNetworkId,
    Vector2? Hint,
    IReadOnlyList<PetSlotView> Slots)
{
    /// <summary>Gets the view before the server has said anything.</summary>
    public static PetView Empty { get; } = new(0U, PetResult.None, PetPresence.None, -1, 0UL, null, []);
}
