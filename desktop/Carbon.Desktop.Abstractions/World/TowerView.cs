// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.Towers;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// The challenge tower as the server last told it (ADR-095): the player's progress and weekly rewards from the latest reply,
/// and the run from the latest push. The client decides none of it.
/// </summary>
public readonly record struct TowerView
{
    /// <summary>Gets the state of the own run.</summary>
    public TowerPhase Phase { get; init; }

    /// <summary>Gets the floor of the run.</summary>
    public byte Floor { get; init; }

    /// <summary>Gets the monsters still alive on the floor.</summary>
    public byte MonstersLeft { get; init; }

    /// <summary>Gets the seconds left on the floor or the rest.</summary>
    public ushort SecondsLeft { get; init; }

    /// <summary>Gets whether progress and rewards have arrived.</summary>
    public bool HasProgress { get; init; }

    /// <summary>Gets the highest floor ever cleared.</summary>
    public byte HighestFloor { get; init; }

    /// <summary>Gets the milestones paid this week, one bit each.</summary>
    public byte ClaimedMask { get; init; }

    /// <summary>Gets why the latest command was refused.</summary>
    public TowerError Error { get; init; }

    /// <summary>Gets the gold of each milestone.</summary>
    public ReadOnlyMemory<int> RewardGolds { get; init; }

    /// <summary>Gets the reward item ids, two per milestone; 0 for none.</summary>
    public ReadOnlyMemory<ushort> RewardItemIds { get; init; }

    /// <summary>Gets the stack sizes matching <see cref="RewardItemIds"/>.</summary>
    public ReadOnlyMemory<ushort> RewardItemCounts { get; init; }

    /// <summary>Gets whether a run is going on.</summary>
    public bool IsRunning => this.Phase is TowerPhase.Fighting or TowerPhase.Break;
}
