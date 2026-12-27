// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World;

/// <summary>What a player asks of the rift.</summary>
public interface IWorldRiftService
{
    /// <summary>
    /// Queries, opens, answers or leaves a rift offer or run (ADR-106) next to the Rift Keeper
    /// <paramref name="npcNetworkId"/>.
    /// </summary>
    ValueTask<Snapshots.RiftStatusSnapshot> SubmitRiftCommandAsync(ulong connectionId, Carbon.Contracts.Adventures.Rifts.RiftAction action, ulong npcNetworkId, byte tier);
}
