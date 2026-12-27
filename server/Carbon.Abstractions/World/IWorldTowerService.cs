// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World;

/// <summary>What a player asks of the challenge tower.</summary>
public interface IWorldTowerService
{
    /// <summary>
    /// Queries, enters, leaves or claims from the challenge tower (ADR-095) next to <paramref name="npcNetworkId"/>.
    /// Entering moves the player to the tower world; leaving moves them back on the next tick.
    /// </summary>
    ValueTask<Snapshots.TowerStatusSnapshot> SubmitTowerCommandAsync(ulong connectionId, Carbon.Contracts.Adventures.Towers.TowerAction action, ulong npcNetworkId, byte floor);
}
