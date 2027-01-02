// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.World.Activities;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Tower;

/// <summary>What a player asks of the challenge tower. A server without its world refuses.</summary>
internal sealed class TowerRequests(TowerEntryService? offers) : IWorldTowerService
{
    /// <inheritdoc/>
    public ValueTask<TowerStatusSnapshot> ViewTowerAsync(ulong connectionId, ulong npcNetworkId) =>
        offers?.ViewAsync(connectionId, npcNetworkId) ?? UnavailableAsync();

    /// <inheritdoc/>
    public ValueTask<TowerStatusSnapshot> EnterTowerAsync(ulong connectionId, ulong npcNetworkId, ushort floor) =>
        offers?.EnterAsync(connectionId, npcNetworkId, floor) ?? UnavailableAsync();

    /// <inheritdoc/>
    public ValueTask<TowerStatusSnapshot> LeaveTowerAsync(ulong connectionId) =>
        offers is null ? UnavailableAsync() : ValueTask.FromResult(offers.Leave(connectionId));

    /// <inheritdoc/>
    public ValueTask<TowerStatusSnapshot> ClaimTowerRewardAsync(ulong connectionId, ulong npcNetworkId) =>
        offers?.ClaimAsync(connectionId, npcNetworkId) ?? UnavailableAsync();

    /// <inheritdoc/>
    public ValueTask<TowerStatusSnapshot> StartNextTowerFloorAsync(ulong connectionId) =>
        offers is null ? UnavailableAsync() : ValueTask.FromResult(offers.StartNextFloor(connectionId));

    private static ValueTask<TowerStatusSnapshot> UnavailableAsync() =>
        ValueTask.FromResult(TowerStatusSnapshot.Refused(OpStatus.NotFound, TowerError.Unavailable));
}
