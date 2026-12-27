// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Rift;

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
    /// <summary>Answers one request of a player about rifts.</summary>
    public async ValueTask<RiftStatusSnapshot> SubmitAsync(ulong connectionId, RiftAction action, ulong npcNetworkId, byte tier)
    {
        if (!opening.IsOffering)
        {
            return RiftStatusSnapshot.Refused(OpStatus.NotFound, RiftError.Unavailable);
        }

        if (action == RiftAction.Leave)
        {
            return admission.TryLeaveRift(connectionId)
                ? new RiftStatusSnapshot { Status = OpStatus.Ok, IsReply = true }
                : RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
        }

        if (!attendance.TryReadRequester(connectionId, out Guid characterId, out bool ready))
        {
            return RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
        }

        // A stopping server takes no new offer.
        if (doors.IsClosed && action is RiftAction.Open or RiftAction.Agree)
        {
            return RiftStatusSnapshot.Refused(OpStatus.Forbidden, RiftError.InvalidRequest);
        }

        if (action is RiftAction.Agree or RiftAction.Decline)
        {
            return replies.Answer(connectionId, characterId, ready, action == RiftAction.Agree);
        }

        if (action is not (RiftAction.Query or RiftAction.Open))
        {
            return RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
        }

        RiftError keeper = hub.ValidateRiftKeeper(connectionId, npcNetworkId);
        if (keeper != RiftError.None)
        {
            return RiftStatusSnapshot.Refused(keeper == RiftError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Invalid, keeper);
        }

        if (!await loads.TryLoadAsync(characterId).ConfigureAwait(false))
        {
            return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.Unavailable);
        }

        return action == RiftAction.Query
            ? replies.Query(characterId)
            : await opening.OpenAsync(connectionId, characterId, tier).ConfigureAwait(false);
    }
}
