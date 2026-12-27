// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World;

/// <summary>What a player asks of the challenge tower.</summary>
public interface IWorldTowerService
{
    /// <summary>Answers with the player's progress and rewards, at the Tower Keeper (ADR-095).</summary>
    ValueTask<Snapshots.TowerStatusSnapshot> ViewTowerAsync(ulong connectionId, ulong npcNetworkId);

    /// <summary>Starts a run on a floor.</summary>
    ValueTask<Snapshots.TowerStatusSnapshot> EnterTowerAsync(ulong connectionId, ulong npcNetworkId, byte floor);

    /// <summary>Takes the player out of its run.</summary>
    ValueTask<Snapshots.TowerStatusSnapshot> LeaveTowerAsync(ulong connectionId);

    /// <summary>Claims the reward of a milestone floor.</summary>
    ValueTask<Snapshots.TowerStatusSnapshot> ClaimTowerRewardAsync(ulong connectionId, ulong npcNetworkId, byte floor);
}
