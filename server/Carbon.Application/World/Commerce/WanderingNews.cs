// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Scene;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy.Trading;

namespace Carbon.Application.World.Commerce;

/// <summary>Tells players once that the wandering trader is at a village, and once that it is about to leave.</summary>
internal sealed class WanderingNews(OutboundTickBuffer outbound)
{
    // One notice at a time (ADR-089 D3): whoever first comes in the last minutes hears only that the trader is leaving.
    public void Notify(WanderingVillage village, PlayerState state, long now)
    {
        Guid character = state.SourceCharacter.Id;
        long left = village.DepartsAt - now;
        if (left > WanderingSchedule.WarningSeconds)
        {
            if (village.Told.Add(character))
            {
                this.Queue(state.Session.ConnectionId, SystemNoticeKind.WanderingTraderArrived, village.Args);
            }
        }
        else if (village.Warned.Add(character))
        {
            this.Queue(state.Session.ConnectionId, SystemNoticeKind.WanderingTraderLeaving, [.. village.Args, MinutesLeft(left)]);
        }
    }

    // Whole minutes, rounded up as the world boss counts them; "0" stands for less than one.
    private static string MinutesLeft(long seconds) => (seconds < 60L ? 0L : (seconds + 59L) / 60L).ToString(CultureInfo.InvariantCulture);

    private void Queue(ulong connectionId, SystemNoticeKind kind, string[] args)
    {
        (int offset, int count) = outbound.Pending.AddRecipient(connectionId);
        outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, count, kind, args));
    }
}
