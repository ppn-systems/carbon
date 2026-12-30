// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Commerce.Trading;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Inventory;
using Carbon.Contracts.Items.Exchange;
using Carbon.Economy.Trading;
using Carbon.Items.Containers;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>What the two players of a trade are told, each from their own side.</summary>
/// <param name="players">Players in the world.</param>
/// <param name="outbound">Outbound tick buffer.</param>
/// <param name="clock">The world clock.</param>
/// <param name="tickRate">World ticks per second.</param>
internal sealed class PlayerTradeAnnouncer(PlayerRegistry players, OutboundTickBuffer outbound, IWorldClock clock, ushort tickRate)
{
    /// <summary>Puts a request on the invited player's screen.</summary>
    public void Invite(ulong connectionId, PlayerState requester) =>
        outbound.Pending.PlayerTradeInvites.Add(new OutboundPlayerTradeInvite(
            connectionId,
            new PlayerTradeInviteSnapshot(requester.Session.PlayerNetworkId, requester.Session.CharacterName, PlayerTradeTable.RequestTimeoutSeconds)));

    /// <summary>Tells one player why there is no trade.</summary>
    public void Refusal(ulong connectionId, PlayerTradeResult result, PlayerState? partner) =>
        outbound.Pending.PlayerTradeStatuses.Add(new OutboundPlayerTradeStatus(
            connectionId,
            new PlayerTradeStatusSnapshot(
                0,
                PlayerTradePhase.Closed,
                result,
                partner?.Session.PlayerNetworkId ?? 0UL,
                partner?.Session.CharacterName ?? string.Empty,
                0,
                0,
                0,
                0,
                0,
                0,
                null)));

    /// <summary>Tells both players how the trade stands.</summary>
    public void Both(ActivePlayerTrade trade, PlayerTradeResult result)
    {
        this.Status(trade, 0, result);
        this.Status(trade, 1, result);
    }

    /// <summary>Queues the trade as <paramref name="side"/> sees it, when that player is still in the world.</summary>
    public void Status(ActivePlayerTrade trade, int side, PlayerTradeResult result)
    {
        ulong connectionId = trade.ConnectionOf(side);
        int other = 1 - side;
        if (!players.TryGetByConnection(connectionId, out _))
        {
            return;
        }

        // An unanswered request is shown to the requester as a status; the invited player only hears its end.
        TradeAgreement agreement = trade.Agreement;
        if (side == 1 && agreement.Phase == PlayerTradePhase.Requested)
        {
            return;
        }

        _ = players.TryGetByConnection(trade.ConnectionOf(other), out PlayerState? partner);
        TradeOffer mine = agreement.OfferOf(side);
        TradeOffer theirs = agreement.OfferOf(other);
        int total = mine.Lines.Count + theirs.Lines.Count;
        PlayerTradeLine[]? lines = total == 0 ? null : new PlayerTradeLine[total];
        for (int i = 0; i < mine.Lines.Count; i++)
        {
            lines![i] = mine.Lines[i];
        }

        for (int i = 0; i < theirs.Lines.Count; i++)
        {
            lines![mine.Lines.Count + i] = theirs.Lines[i];
        }

        outbound.Pending.PlayerTradeStatuses.Add(new OutboundPlayerTradeStatus(
            connectionId,
            new PlayerTradeStatusSnapshot(
                trade.Id,
                agreement.Phase,
                result,
                partner?.Session.PlayerNetworkId ?? 0UL,
                partner?.Session.CharacterName ?? string.Empty,
                agreement.Revision,
                this.CountdownMs(agreement),
                Consent(agreement, side),
                mine.Gold,
                theirs.Gold,
                mine.Lines.Count,
                lines)));
    }

    private static TradeConsent Consent(TradeAgreement agreement, int side) =>
        (agreement.IsLocked(side) ? TradeConsent.MyLocked : TradeConsent.None) |
        (agreement.IsLocked(1 - side) ? TradeConsent.TheirLocked : TradeConsent.None) |
        (agreement.IsConfirmed(side) ? TradeConsent.MyConfirmed : TradeConsent.None) |
        (agreement.IsConfirmed(1 - side) ? TradeConsent.TheirConfirmed : TradeConsent.None);

    private ushort CountdownMs(TradeAgreement agreement)
    {
        if (agreement.Phase != PlayerTradePhase.Locked)
        {
            return 0;
        }

        ulong now = clock.CurrentTick;
        ulong opens = agreement.ConfirmOpensAt;
        return opens > now ? (ushort)Math.Min(ushort.MaxValue, (opens - now) * 1000UL / tickRate) : (ushort)0;
    }
}
