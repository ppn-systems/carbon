// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Arenas;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Items.Rift;

namespace Carbon.Application.World.Rift;

/// <summary>
/// What a player asks about the offer they have, and their yes or no to it. Takes the lock of the offers; the reply goes
/// out after everything it pushes.
/// </summary>
internal sealed class RiftReplies(
    RiftOffers offers,
    RiftAttendance attendance,
    RiftLedger ledger,
    RiftTelling telling,
    RiftSetOut setOut,
    ArenaTicks ticks)
{
    /// <summary>The offer waiting for the player, or their own progress.</summary>
    public RiftStatusSnapshot Query(Guid characterId)
    {
        lock (offers.Gate)
        {
            if (this.FindLocked(characterId, out int self) is { } offer)
            {
                return telling.StatusLocked(offer, self) with { IsReply = true };
            }
        }

        return telling.Progress(characterId);
    }

    public RiftStatusSnapshot Answer(ulong connectionId, Guid characterId, bool ready, bool agree)
    {
        RiftOffer offer;
        lock (offers.Gate)
        {
            if (this.FindLocked(characterId, out int self) is not { } found)
            {
                return RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
            }

            offer = found;
            offer.Seen(characterId, connectionId);
            if (!agree)
            {
                offer.Decline(characterId, connectionId);
            }
            else if (!ready)
            {
                return RiftStatusSnapshot.Refused(OpStatus.Forbidden, RiftError.Busy);
            }
            else if (!RiftRules.IsOpenTo(offer.Tier, ledger.Get(characterId).BestTier))
            {
                return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.TierLocked);
            }
            else
            {
                offer.Agree(characterId, connectionId);
            }

            // The reply goes out last, so it must not show an offer this answer has closed.
            RiftVerdict verdict = offer.Judge(ticks.Now);
            if (verdict.Decision == RiftDecision.Wait)
            {
                RiftStatusSnapshot reply = telling.StatusLocked(offer, self) with { IsReply = true };
                telling.PushLocked(offer);
                return reply;
            }

            if (verdict.Decision == RiftDecision.Over)
            {
                offers.RemoveLocked(offer);
                telling.End(offer, verdict.Reason);
                return new RiftStatusSnapshot { Status = OpStatus.Ok, IsReply = true, Phase = RiftPhase.Ended, EndReason = verdict.Reason };
            }

            offers.SetOutLocked(offer);
        }

        _ = setOut.RunAsync(offer);
        return new RiftStatusSnapshot { Status = OpStatus.Ok, IsReply = true };
    }

    private RiftOffer? FindLocked(Guid characterId, out int self)
    {
        self = -1;
        return attendance.TryGetParty(characterId, out long partyId) ? offers.FindLocked(partyId, characterId, out self) : null;
    }
}
