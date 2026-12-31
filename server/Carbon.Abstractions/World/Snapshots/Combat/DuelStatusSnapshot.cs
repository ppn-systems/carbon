// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Duels;

namespace Carbon.Abstractions.World.Snapshots.Combat;

/// <summary>One player's view of their duel (ADR-084); see the <c>DuelChangedEvent</c> packet for the fields.</summary>
public readonly record struct DuelStatusSnapshot(
    DuelPhase Phase,
    DuelResult Result,
    bool Incoming,
    ulong OpponentNetworkId,
    float CenterX,
    float CenterY,
    float Radius,
    uint TimeLeftMs,
    uint ReturnMs);
