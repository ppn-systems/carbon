// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Exchange;
using Carbon.Items.Containers;

namespace Carbon.Abstractions.World.Commerce;

/// <summary>
/// A player-to-player trade as one participant sees it (ADR-059). <see cref="Lines"/> holds the item lines, mine first
/// (<see cref="MyLineCount"/>), then the partner's; each line is the exact item that would change hands.
/// </summary>
/// <param name="SessionId">The trade (0 for a request refused before one existed).</param>
/// <param name="Phase">Where the trade stands.</param>
/// <param name="Result">How it ended.</param>
/// <param name="PartnerNetworkId">Network id of the other player.</param>
/// <param name="PartnerName">Character name of the other player.</param>
/// <param name="Revision">Offer revision.</param>
/// <param name="ConfirmCountdownMs">Milliseconds until Confirm opens.</param>
/// <param name="Flags">Lock and confirm flags (<c>PlayerTradeChangedEvent.FlagMyLocked</c> and friends).</param>
/// <param name="MyGold">Gold I offer.</param>
/// <param name="TheirGold">Gold the partner offers.</param>
/// <param name="MyLineCount">How many of <see cref="Lines"/> are mine.</param>
/// <param name="Lines">The item lines (may be <see langword="null"/> when there are none).</param>
public readonly record struct PlayerTradeStatusSnapshot(
    uint SessionId,
    PlayerTradePhase Phase,
    PlayerTradeResult Result,
    ulong PartnerNetworkId,
    string PartnerName,
    uint Revision,
    ushort ConfirmCountdownMs,
    byte Flags,
    long MyGold,
    long TheirGold,
    int MyLineCount,
    PlayerTradeLine[]? Lines);
