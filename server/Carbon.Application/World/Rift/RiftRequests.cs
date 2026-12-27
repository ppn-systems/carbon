// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Common;
using System.Threading.Tasks;

namespace Carbon.Application.World.Rift;

/// <summary>What a player asks of the party rift. A server without its world refuses.</summary>
internal sealed class RiftRequests(RiftOfferService? offers) : IWorldRiftService
{
    /// <inheritdoc/>
    public ValueTask<RiftStatusSnapshot> SubmitRiftCommandAsync(ulong connectionId, RiftAction action, ulong npcNetworkId, byte tier) =>
        offers?.SubmitAsync(connectionId, action, npcNetworkId, tier)
            ?? ValueTask.FromResult(RiftStatusSnapshot.Refused(OpStatus.NotFound, RiftError.Unavailable));
}
