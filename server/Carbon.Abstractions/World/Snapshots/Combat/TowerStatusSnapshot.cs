// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Common;

namespace Carbon.Abstractions.World.Snapshots.Combat;

/// <summary>
/// Tower progress, run state or a floor's pay on its way to one player (ADR-225). The columns after the run's are set in
/// progress replies and pay pushes only.
/// </summary>
public readonly record struct TowerStatusSnapshot(
    OpStatus Status,
    TowerError Error,
    bool IsReply,
    TowerPhase Phase,
    TowerEndReason EndReason,
    ushort Floor,
    byte MonstersLeft,
    ushort SecondsLeft,
    ushort LimitSeconds = 0,
    ushort HighestFloor = 0,
    ushort PaidFloor = 0,
    int Gold = 0,
    bool IsHeld = false,
    TowerItemWire[]? Items = null,
    TowerHeightWire[]? Heights = null,
    TowerItemWire[]? ChestItems = null)
{
    /// <summary>Gets a refusal reply.</summary>
    public static TowerStatusSnapshot Refused(OpStatus status, TowerError error) =>
        new(status, error, IsReply: true, TowerPhase.None, TowerEndReason.None, 0, 0, 0);
}
