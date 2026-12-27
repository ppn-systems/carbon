// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Common;
using System.Threading.Tasks;

namespace Carbon.Application.World.Tower;

/// <summary>What a player asks of the challenge tower. A server without its world refuses.</summary>
internal sealed class TowerRequests(TowerEntryService? offers) : IWorldTowerService
{
    /// <inheritdoc/>
    public ValueTask<TowerStatusSnapshot> SubmitTowerCommandAsync(ulong connectionId, TowerAction action, ulong npcNetworkId, byte floor) =>
        offers?.SubmitAsync(connectionId, action, npcNetworkId, floor)
            ?? ValueTask.FromResult(TowerStatusSnapshot.Refused(OpStatus.NotFound, TowerError.Unavailable));
}
