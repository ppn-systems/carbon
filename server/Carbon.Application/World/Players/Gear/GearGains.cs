// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Currency;
using Carbon.Items.Sockets;
using Carbon.Progression.Rewards;

namespace Carbon.Application.World.Players.Gear;

/// <summary>
/// The one owner of what a player's gems add to their own kills and of the parts carried over (ADR-198). The carry lasts
/// while the player is online. Used only under the world lock.
/// </summary>
public sealed class GearGains
{
    private KillGains _gains;

    /// <summary>Gets a copy of the gains, to read.</summary>
    public KillGains Current => _gains;

    /// <summary>Takes the sums of the worn gems.</summary>
    /// <param name="gems">Summed gem values.</param>
    public void Follow(in GemBonus gems) => _gains.Follow(in gems);

    /// <summary>Gets the power a kill that pays <paramref name="amount"/> gives this player.</summary>
    /// <param name="amount">What the kill pays without gems.</param>
    public ulong Power(ulong amount) => _gains.Power(amount);

    /// <summary>Gets the potential a kill that pays <paramref name="amount"/> gives this player.</summary>
    /// <param name="amount">What the kill pays without gems.</param>
    public ulong Potential(ulong amount) => _gains.Potential(amount);

    /// <summary>
    /// Credits a part of a monster's gold with what the gems add. When the wallet has room for the part but not for the
    /// addition, the part alone is credited, so a gem never leaves gold on the ground. The carry is kept only when the
    /// wallet took the raised amount.
    /// </summary>
    /// <param name="wallet">The player's wallet.</param>
    /// <param name="amount">What the pile holds for this player.</param>
    /// <param name="reason">Audit reason.</param>
    /// <param name="tick">Simulation tick.</param>
    /// <returns><see langword="false"/> when the wallet cannot take even the part itself.</returns>
    public bool TryCreditGold(Wallet wallet, long amount, CurrencyReason reason, ulong tick)
    {
        ArgumentNullException.ThrowIfNull(wallet);
        KillGains raised = _gains;
        long credit = raised.Gold(amount);
        if (!wallet.CanReceive(CurrencyKind.Gold, credit))
        {
            return wallet.TryCredit(CurrencyKind.Gold, amount, reason, tick).IsOk;
        }

        if (!wallet.TryCredit(CurrencyKind.Gold, credit, reason, tick).IsOk)
        {
            return false;
        }

        _gains = raised;
        return true;
    }
}
