// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.World.Activities;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Rift.Offers;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Rift;

/// <summary>What a player asks of the party rift. A server without its world refuses.</summary>
internal sealed class RiftRequests(RiftOfferService? offers) : IWorldRiftService
{
    /// <inheritdoc/>
    public ValueTask<RiftStatusSnapshot> ViewRiftAsync(ulong connectionId, ulong npcNetworkId) =>
        offers?.ViewAsync(connectionId, npcNetworkId) ?? UnavailableAsync();

    /// <inheritdoc/>
    public ValueTask<RiftStatusSnapshot> OpenRiftAsync(ulong connectionId, ulong npcNetworkId, byte tier) =>
        offers?.OpenAsync(connectionId, npcNetworkId, tier) ?? UnavailableAsync();

    /// <inheritdoc/>
    public ValueTask<RiftStatusSnapshot> AnswerRiftAsync(ulong connectionId, bool accept) =>
        offers is null ? UnavailableAsync() : ValueTask.FromResult(offers.Answer(connectionId, accept));

    /// <inheritdoc/>
    public ValueTask<RiftStatusSnapshot> LeaveRiftAsync(ulong connectionId) =>
        offers is null ? UnavailableAsync() : ValueTask.FromResult(offers.Leave(connectionId));

    private static ValueTask<RiftStatusSnapshot> UnavailableAsync() =>
        ValueTask.FromResult(RiftStatusSnapshot.Refused(OpStatus.NotFound, RiftError.Unavailable));
}
