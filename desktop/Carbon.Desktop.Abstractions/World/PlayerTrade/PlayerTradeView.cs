// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items.Exchange;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Abstractions.World.PlayerTrade;

/// <summary>
/// A player-to-player trade as the server last pushed it (ADR-059). Confirm opens at <see cref="ConfirmOpensAt"/>,
/// counted on the client clock from the push.
/// </summary>
/// <param name="SessionId">The trade.</param>
/// <param name="Phase">Where it stands.</param>
/// <param name="PartnerNetworkId">Network id of the other player.</param>
/// <param name="PartnerName">Character name of the other player.</param>
/// <param name="Revision">Offer revision (Lock and Confirm name it).</param>
/// <param name="ConfirmOpensAt">Client time Confirm opens (while locked).</param>
/// <param name="MyLocked">Whether my offer is locked.</param>
/// <param name="TheirLocked">Whether the partner's offer is locked.</param>
/// <param name="MyConfirmed">Whether I confirmed.</param>
/// <param name="TheirConfirmed">Whether the partner confirmed.</param>
/// <param name="MyGold">Gold I offer.</param>
/// <param name="TheirGold">Gold the partner offers.</param>
/// <param name="MyLines">My offered lines.</param>
/// <param name="TheirLines">The partner's offered lines.</param>
/// <param name="Refusal">Why the server refused the last request of mine, or <see cref="PlayerTradeResult.None"/>.</param>
public sealed record PlayerTradeView(
    uint SessionId,
    PlayerTradePhase Phase,
    ulong PartnerNetworkId,
    string PartnerName,
    uint Revision,
    DateTimeOffset ConfirmOpensAt,
    bool MyLocked,
    bool TheirLocked,
    bool MyConfirmed,
    bool TheirConfirmed,
    long MyGold,
    long TheirGold,
    IReadOnlyList<PlayerTradeLine> MyLines,
    IReadOnlyList<PlayerTradeLine> TheirLines,
    PlayerTradeResult Refusal = PlayerTradeResult.None)
{
    /// <summary>Gets whether the trade window is open (the partner accepted).</summary>
    public bool IsWindowOpen => this.Phase is PlayerTradePhase.Open or PlayerTradePhase.Locked;

    /// <summary>Gets the seconds left until Confirm opens (0 when it is open or the trade is not locked).</summary>
    /// <param name="now">Client time.</param>
    /// <returns>Seconds, never negative.</returns>
    public float ConfirmSecondsLeft(DateTimeOffset now) =>
        this.Phase == PlayerTradePhase.Locked ? (float)Math.Max(0d, (this.ConfirmOpensAt - now).TotalSeconds) : 0f;

    /// <summary>Gets whether Confirm can be pressed now.</summary>
    /// <param name="now">Client time.</param>
    /// <returns><see langword="true"/> once both offers are locked and the countdown ended.</returns>
    public bool CanConfirm(DateTimeOffset now) => this.Phase == PlayerTradePhase.Locked && !this.MyConfirmed && now >= this.ConfirmOpensAt;
}
