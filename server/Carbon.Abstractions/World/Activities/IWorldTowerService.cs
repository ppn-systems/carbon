// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots.Combat;

namespace Carbon.Abstractions.World.Activities;

/// <summary>What a player asks of the challenge tower.</summary>
public interface IWorldTowerService
{
    /// <summary>Answers with the player's progress and rewards, at the Tower Keeper (ADR-095).</summary>
    ValueTask<TowerStatusSnapshot> ViewTowerAsync(ulong connectionId, ulong npcNetworkId);

    /// <summary>Starts a run on a floor.</summary>
    ValueTask<TowerStatusSnapshot> EnterTowerAsync(ulong connectionId, ulong npcNetworkId, byte floor);

    /// <summary>Takes the player out of its run.</summary>
    ValueTask<TowerStatusSnapshot> LeaveTowerAsync(ulong connectionId);

    /// <summary>Claims the reward of a milestone floor.</summary>
    ValueTask<TowerStatusSnapshot> ClaimTowerRewardAsync(ulong connectionId, ulong npcNetworkId, byte floor);
}
