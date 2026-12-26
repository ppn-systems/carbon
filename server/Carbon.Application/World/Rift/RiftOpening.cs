// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Economy.Rift;
using Carbon.Items.Rift;

namespace Carbon.Application.World.Rift;

/// <summary>
/// Opening an offer: the leader, the tier, the companions and their progress, the held pair. It reads the worlds before
/// it takes the lock of the offers.
/// </summary>
internal sealed class RiftOpening(
    RiftAttendance attendance,
    RiftOffers offers,
    RiftAdmission admission,
    RiftLedger ledger,
    RiftProgressLoads loads,
    RiftDraw draw,
    RiftTelling telling)
{
    /// <summary>Gets whether this server offers rifts at all.</summary>
    public bool IsOffering => draw.Table is not null && attendance.HasParties;

    public async ValueTask<RiftStatusSnapshot> OpenAsync(ulong connectionId, Guid leaderId, byte tier)
    {
        if (draw.Table is not { } table || tier is < 1 or > RiftRules.MaxTier)
        {
            return RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
        }

        if (!attendance.TryGetLedParty(leaderId, out long partyId))
        {
            return RiftStatusSnapshot.Refused(OpStatus.Forbidden, RiftError.NotLeader);
        }

        if (!RiftRules.IsOpenTo(tier, ledger.Get(leaderId).BestTier))
        {
            return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.TierLocked);
        }

        List<RiftCandidate> asked = attendance.WhoCanBeAsked(leaderId);
        if (asked.Count < RiftRules.MinMembers)
        {
            return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.NotEnoughMembers);
        }

        Guid[] ids = new Guid[asked.Count];
        for (int i = 0; i < ids.Length; i++)
        {
            ids[i] = asked[i].CharacterId;
        }

        if (!await loads.TryLoadAsync(ids).ConfigureAwait(false))
        {
            return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.Unavailable);
        }

        return this.Post(connectionId, leaderId, partyId, tier, asked, ids, table);
    }

    private RiftStatusSnapshot Post(
        ulong connectionId, Guid leaderId, long partyId, byte tier, List<RiftCandidate> asked, Guid[] ids, RiftTable table)
    {
        (RiftModifier First, RiftModifier Second) rolled = draw.Roll();
        bool alreadyInRift = Array.Exists(ids, admission.HasRiftMember); // Takes the rift world's lock, so before ours.
        lock (offers.Gate)
        {
            if (offers.IsTakenLocked(partyId) || alreadyInRift)
            {
                return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.InvalidRequest);
            }

            DateTimeOffset now = draw.Now;
            if (!ledger.TryGetHeld(leaderId, ids, now, out RiftModifier first, out RiftModifier second, out DateTimeOffset drawn))
            {
                (first, second) = rolled;
                drawn = now;
            }

            ledger.Hold(ids, first, second, now, TimeSpan.FromSeconds(table.HeldModifierSeconds), drawn);
            RiftOffer offer = new(partyId, leaderId, tier, first, second, draw.OfferDeadline, asked);
            offer.Agree(leaderId, connectionId);
            offers.AddLocked(offer);
            telling.OfferedLocked(offer);
            telling.PushLocked(offer);
            return telling.StatusLocked(offer, offer.IndexOf(leaderId)) with { IsReply = true };
        }
    }
}
