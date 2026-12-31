// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Pets;

namespace Carbon.Abstractions.World.Snapshots.Entities;

/// <summary>The owner's view of their stable (ADR-104 D7).</summary>
public readonly record struct PetStatusSnapshot(
    PetResult Result,
    PetPresence Presence,
    byte ActiveSlot,
    ulong ActiveNetworkId,
    bool HasHint,
    float HintX,
    float HintY,
    int Count,
    PetSlotList Slots);
