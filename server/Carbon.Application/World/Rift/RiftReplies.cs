// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Rift.Offers;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Application.World.Rift.Runs;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Common;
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
    RiftVerdicts verdicts)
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

            // The tick may not have seen yet what calls the offer off. The reply goes out last, so it must not show an
            // offer this answer has closed.
            _ = verdicts.CallOffLocked(offer);
            RiftVerdict verdict = verdicts.CarryOutLocked(offer);
            if (verdict.Decision == RiftDecision.Wait)
            {
                RiftStatusSnapshot reply = telling.StatusLocked(offer, self) with { IsReply = true };
                telling.PushLocked(offer);
                return reply;
            }

            if (verdict.Decision == RiftDecision.Over)
            {
                return new RiftStatusSnapshot { Status = OpStatus.Ok, IsReply = true, Phase = RiftPhase.Ended, EndReason = verdict.Reason };
            }
        }

        _ = setOut.RunAsync(offer);
        return new RiftStatusSnapshot { Status = OpStatus.Ok, IsReply = true };
    }

    private RiftOffer? FindLocked(Guid characterId, out int self) =>
        offers.FindLocked(characterId, attendance.PartyOf(characterId), out self);
}
