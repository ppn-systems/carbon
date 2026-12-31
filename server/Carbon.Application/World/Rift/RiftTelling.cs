// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Abstractions.World.Sinks.Combat;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Rift.Offers;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social.Notices;
using Carbon.Items.Rift;

namespace Carbon.Application.World.Rift;

/// <summary>
/// What a player is told of offers: an offer's state, its end and the chat lines, and their own limits. The members
/// with an offer under the lock of the offers; <see cref="End"/> and <see cref="Progress"/> need no lock.
/// </summary>
internal sealed class RiftTelling(
    IRiftOutboundSink outbound,
    Late<ISystemNoticeService> notices,
    RiftLedger ledger,
    TimeProvider time,
    WorldTicks ticks)
{
    // What each member of a waiting offer was last sent, and on which connection.
    private readonly ConditionalWeakTable<RiftOffer, (ulong Connection, RiftStatusSnapshot Status)[]> _sent = [];

    /// <summary>The answer to a player with no offer: their own progress.</summary>
    public RiftStatusSnapshot Progress(Guid characterId)
    {
        (byte best, byte max, byte today) = this.Limits(characterId);
        return new RiftStatusSnapshot { Status = OpStatus.Ok, IsReply = true, BestTier = best, MaxTier = max, RewardsToday = today };
    }

    /// <summary>The offer as the member at <paramref name="self"/> sees it.</summary>
    public RiftStatusSnapshot StatusLocked(RiftOffer offer, int self)
    {
        int agreed = 0;
        int away = 0;
        for (int i = 0; i < offer.Count; i++)
        {
            agreed |= offer[i].HasAgreed ? 1 << i : 0;
            away |= offer[i].ConnectionId == 0UL || offer[i].HasDeclined ? 1 << i : 0;
        }

        (byte best, byte max, byte today) = this.Limits(offer[self].CharacterId);
        return new RiftStatusSnapshot
        {
            Status = OpStatus.Ok,
            Phase = RiftPhase.Offer,
            Tier = (byte)offer.Tier,
            Level = (byte)RiftRules.LevelOf(offer.Tier),
            FirstModifier = offer.First,
            SecondModifier = offer.Second,
            SecondsLeft = (ushort)ticks.SecondsUntil(offer.ExpiresTick),
            BestTier = best,
            MaxTier = max,
            RewardsToday = today,
            SelfIndex = (byte)self,
            MemberCount = (byte)offer.Count,
            AgreedMask = (byte)agreed,
            AwayMask = (byte)away,
            Member0 = offer[0].Name,
            Member1 = offer.Count > 1 ? offer[1].Name : null,
            Member2 = offer.Count > 2 ? offer[2].Name : null,
            Member3 = offer.Count > 3 ? offer[3].Name : null,
            Member4 = offer.Count > 4 ? offer[4].Name : null,
        };
    }

    /// <summary>Tells those asked, the leader aside, that they were offered a rift.</summary>
    public void OfferedLocked(RiftOffer offer)
    {
        int leader = offer.IndexOf(offer.LeaderId);
        for (int i = 0; i < offer.Count; i++)
        {
            if (i != leader)
            {
                notices.OrNull?.Notify(offer[i].ConnectionId, SystemNoticeKind.RiftOffered, offer[leader].Name);
            }
        }
    }

    /// <summary>Sends each member who is there the offer's state when it changed for them.</summary>
    public void PushLocked(RiftOffer offer)
    {
        (ulong Connection, RiftStatusSnapshot Status)[] sent =
            _sent.GetValue(offer, static o => new (ulong, RiftStatusSnapshot)[o.Count]);
        for (int i = 0; i < offer.Count; i++)
        {
            ulong connection = offer[i].ConnectionId;
            if (connection == 0UL)
            {
                sent[i] = default;
                continue;
            }

            RiftStatusSnapshot status = this.StatusLocked(offer, i);
            if (sent[i] != (connection, status))
            {
                sent[i] = (connection, status);
                outbound.SendRiftChangedEvent(connection, in status);
            }
        }
    }

    /// <summary>Closes the window of a member who is still online but no longer part of the offer's doing.</summary>
    public void Closed(ulong connectionId)
    {
        RiftStatusSnapshot closed = new() { Status = OpStatus.Ok, Phase = RiftPhase.Ended, EndReason = RiftEndReason.Cancelled };
        outbound.SendRiftChangedEvent(connectionId, in closed);
    }

    /// <summary>
    /// Tells that an offer is over. With <paramref name="except"/>, the members who are on their way in: they hear
    /// nothing, and the others get the state without a chat line.
    /// </summary>
    public void End(RiftOffer offer, RiftEndReason reason, IReadOnlyList<Guid>? except = null)
    {
        RiftStatusSnapshot status = new() { Status = OpStatus.Ok, Phase = RiftPhase.Ended, EndReason = reason, Tier = (byte)offer.Tier };
        for (int i = 0; i < offer.Count; i++)
        {
            RiftCandidate member = offer[i];
            if (member.ConnectionId == 0UL || Contains(except, member.CharacterId))
            {
                continue;
            }

            outbound.SendRiftChangedEvent(member.ConnectionId, in status);
            if (except is null)
            {
                notices.OrNull?.Notify(member.ConnectionId, reason == RiftEndReason.Full ? SystemNoticeKind.RiftFull : SystemNoticeKind.RiftCancelled);
            }
        }
    }

    private static bool Contains(IReadOnlyList<Guid>? ids, Guid id)
    {
        for (int i = 0; ids is not null && i < ids.Count; i++)
        {
            if (ids[i] == id)
            {
                return true;
            }
        }

        return false;
    }

    // The player's own limits, the same in the bare answer and in an offer.
    private (byte Best, byte Max, byte Today) Limits(Guid characterId)
    {
        RiftProgressRecord row = ledger.Get(characterId);
        return ((byte)row.BestTier, (byte)RiftRules.OpenTierFor(row.BestTier),
            (byte)Math.Min(row.TakenOn(RiftRules.DayOf(time.GetUtcNow())), byte.MaxValue));
    }
}
