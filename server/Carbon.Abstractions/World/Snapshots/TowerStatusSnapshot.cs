// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Common;

namespace Carbon.Abstractions.World.Snapshots;

/// <summary>Tower progress or run state on its way to one player (ADR-095). Reward columns are set in replies only.</summary>
public readonly record struct TowerStatusSnapshot(
    OpStatus Status,
    TowerError Error,
    bool IsReply,
    TowerPhase Phase,
    TowerEndReason EndReason,
    byte Floor,
    byte MonstersLeft,
    ushort SecondsLeft,
    byte HighestFloor = 0,
    byte ClaimedMask = 0,
    int[]? RewardGolds = null,
    ushort[]? RewardItemIds = null,
    ushort[]? RewardItemCounts = null)
{
    /// <summary>Gets a refusal reply.</summary>
    public static TowerStatusSnapshot Refused(OpStatus status, TowerError error) =>
        new(status, error, IsReply: true, TowerPhase.None, TowerEndReason.None, 0, 0, 0);
}
