// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Hud.Social.Invitations;

namespace Carbon.Desktop.Hud.Elements.Notices;

/// <summary>Reads the invitations that wait out of the HUD's state and offers them to the stack.</summary>
internal static class InvitationFeed
{
    /// <summary>Offers every invitation that still runs at <paramref name="now"/>.</summary>
    public static void Offer(HudUiState state, DateTimeOffset now, InvitationStack stack)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(stack);
        if (state.IsAlone)
        {
            return;
        }

        OfferTrades(state, now, stack);
        OfferDuel(state, now, stack);
        OfferParties(state, now, stack);
    }

    private static void OfferTrades(HudUiState state, DateTimeOffset now, InvitationStack stack)
    {
        for (int i = 0; i < state.TradeInvites.Count; i++)
        {
            PlayerTradeInviteView invite = state.TradeInvites[i];
            if (invite.ExpiresAt > now)
            {
                stack.Offer(new Invitation(
                    InvitationKind.Trade, invite.RequesterNetworkId, invite.RequesterName, IsOwn: false, invite.ReceivedAt, invite.ExpiresAt));
            }
        }

        if (state.TradeRequest is { } own && own.ExpiresAt > now)
        {
            stack.Offer(own);
        }
    }

    private static void OfferDuel(HudUiState state, DateTimeOffset now, InvitationStack stack)
    {
        if (state.Duel is { Phase: DuelPhase.Invited } duel && duel.EndsAt > now)
        {
            stack.Offer(new Invitation(
                InvitationKind.Duel, duel.OpponentNetworkId, duel.OpponentName, !duel.Incoming, duel.ReceivedAt, duel.EndsAt));
        }
    }

    // A party invitation is the open offer of its chat line, whose buttons answer by the notice id.
    private static void OfferParties(HudUiState state, DateTimeOffset now, InvitationStack stack)
    {
        ChatLog log = state.Chat.Log;
        for (int i = 0; i < log.Count; i++)
        {
            ChatLine line = log[i];
            if (line is { HasOpenOffer: true, NoticeKind: SystemNoticeKind.PartyInvite, ExpiresAt: { } expires } && expires > now)
            {
                stack.Offer(new Invitation(
                    InvitationKind.Party,
                    line.NoticeId,
                    line.Args.Length > 0 ? line.Args[0] : string.Empty,
                    IsOwn: false,
                    expires.AddSeconds(-OfferLifetimes.InvitationSeconds),
                    expires,
                    line));
            }
        }
    }
}
