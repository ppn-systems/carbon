// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Application.World.Rift.Runs;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Rift.Offers;

/// <summary>
/// What a player asks about rift offers (ADR-106 D1, D5): opened by a party leader at the Rift Keeper of Skyhaven, agreed
/// by two to four members who are all in Skyhaven, then run in the rift world. Takes the request and asks the parts in
/// order.
/// </summary>
internal sealed class RiftOfferService(
    RiftAttendance attendance,
    RiftAdmission admission,
    RiftKeeperDesk hub,
    ShutdownDoors doors,
    RiftProgressLoads loads,
    RiftOpening opening,
    RiftReplies replies)
{
    /// <summary>Answers with the player's record and offer, at the keeper.</summary>
    public async ValueTask<RiftStatusSnapshot> ViewAsync(ulong connectionId, ulong npcNetworkId)
    {
        if (!opening.IsOffering)
        {
            return NotOffering();
        }

        if (!attendance.TryReadRequester(connectionId, out Guid characterId, out _))
        {
            return Invalid();
        }

        return await this.AtKeeperAsync(connectionId, characterId, npcNetworkId).ConfigureAwait(false) ?? replies.Query(characterId);
    }

    /// <summary>Offers the party a rift of <paramref name="tier"/>.</summary>
    public async ValueTask<RiftStatusSnapshot> OpenAsync(ulong connectionId, ulong npcNetworkId, byte tier)
    {
        if (!opening.IsOffering)
        {
            return NotOffering();
        }

        if (!attendance.TryReadRequester(connectionId, out Guid characterId, out _))
        {
            return Invalid();
        }

        // A stopping server takes no new offer.
        if (doors.IsClosed)
        {
            return Stopping();
        }

        return await this.AtKeeperAsync(connectionId, characterId, npcNetworkId).ConfigureAwait(false)
            ?? await opening.OpenAsync(connectionId, characterId, tier).ConfigureAwait(false);
    }

    /// <summary>Takes or refuses the offer the player's party holds.</summary>
    public RiftStatusSnapshot Answer(ulong connectionId, bool accept)
    {
        if (!opening.IsOffering)
        {
            return NotOffering();
        }

        if (!attendance.TryReadRequester(connectionId, out Guid characterId, out bool ready))
        {
            return Invalid();
        }

        return accept && doors.IsClosed ? Stopping() : replies.Answer(connectionId, characterId, ready, accept);
    }

    /// <summary>Takes the player out of its rift.</summary>
    public RiftStatusSnapshot Leave(ulong connectionId)
    {
        if (!opening.IsOffering)
        {
            return NotOffering();
        }

        return admission.TryLeaveRift(connectionId) ? new RiftStatusSnapshot { Status = OpStatus.Ok, IsReply = true } : Invalid();
    }

    // The keeper is in reach and the player's record is loaded, or the refusal that says why not.
    private async ValueTask<RiftStatusSnapshot?> AtKeeperAsync(ulong connectionId, Guid characterId, ulong npcNetworkId)
    {
        RiftError keeper = hub.ValidateRiftKeeper(connectionId, npcNetworkId);
        if (keeper != RiftError.None)
        {
            return RiftStatusSnapshot.Refused(keeper == RiftError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Invalid, keeper);
        }

        return await loads.TryLoadAsync(characterId).ConfigureAwait(false) ? null : RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.Unavailable);
    }

    private static RiftStatusSnapshot NotOffering() => RiftStatusSnapshot.Refused(OpStatus.NotFound, RiftError.Unavailable);

    private static RiftStatusSnapshot Invalid() => RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);

    private static RiftStatusSnapshot Stopping() => RiftStatusSnapshot.Refused(OpStatus.Forbidden, RiftError.InvalidRequest);
}
