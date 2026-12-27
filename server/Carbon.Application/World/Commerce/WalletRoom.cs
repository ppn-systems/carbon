// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using Carbon.Application.World.Players;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy.Currency;
using Carbon.Application.World.WorldChat;

namespace Carbon.Application.World.Commerce;

/// <summary>
/// The room a wallet has for a reward's money (ADR-120): money of a reward is never dropped, so it is asked about before
/// anything changes. Call under the world lock.
/// </summary>
internal static class WalletRoom
{
    /// <summary>Whether the wallet takes both amounts.</summary>
    public static bool Fits(PlayerState state, long gold, long diamonds) =>
        state.Wallet.CanReceive(CurrencyKind.Gold, gold) && state.Wallet.CanReceive(CurrencyKind.Diamond, diamonds);

    /// <summary>Tells the player which amounts do not fit, one line a currency.</summary>
    public static void Tell(WorldChatService notices, PlayerState state, long gold, long diamonds)
    {
        if (!state.Wallet.CanReceive(CurrencyKind.Gold, gold))
        {
            Queue(notices, state, "gold", gold);
        }

        if (!state.Wallet.CanReceive(CurrencyKind.Diamond, diamonds))
        {
            Queue(notices, state, "diamond", diamonds);
        }
    }

    private static void Queue(WorldChatService notices, PlayerState state, string currency, long amount) =>
        notices.QueueSystemNoticeLocked(state.Session.ConnectionId, SystemNoticeKind.WalletFull, [currency, amount.ToString(CultureInfo.InvariantCulture)]);
}
