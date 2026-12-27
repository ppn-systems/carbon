// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Economy.Currency;

namespace Carbon.BalanceSim;

/// <summary>
/// The wallet's ledger: sums every gold movement by reason and closes one <see cref="GoldBandRow"/> per gear-tier
/// level band, so the report is the real ledger, not a formula.
/// </summary>
internal sealed class BandLedger(GearLadder ladder) : ICurrencyLedger
{
    private readonly long[] _gold = new long[256];
    private readonly List<GoldBandRow> _rows = [];
    private int _bandStart = 1;
    private double _bandStartHours;
    private double _bandStartSourceHours;
    private long _faucetTotal;
    private long _faucetAtLastHour;

    /// <summary>Gets the closed bands.</summary>
    public IReadOnlyList<GoldBandRow> Rows => _rows;

    /// <inheritdoc/>
    public void Record(in CurrencyLedgerEntry entry)
    {
        if (entry.Currency != CurrencyKind.Gold)
        {
            return;
        }

        _gold[(byte)entry.Reason] += entry.Delta;
        if (entry.Reason is CurrencyReason.MonsterLoot or CurrencyReason.VendorSale)
        {
            _faucetTotal += entry.Delta;
        }
    }

    /// <summary>Gets the faucet gold since the previous call.</summary>
    /// <returns>Gold.</returns>
    public long LastHourFaucet()
    {
        long delta = _faucetTotal - _faucetAtLastHour;
        _faucetAtLastHour = _faucetTotal;
        return delta;
    }

    /// <summary>Closes the band when <paramref name="finishedLevel"/> is its last level.</summary>
    /// <param name="finishedLevel">Level just finished.</param>
    /// <param name="hours">Play hours so far.</param>
    /// <param name="sourceHours">Hours of them spent on sources beside hunting.</param>
    /// <param name="gold">Wallet gold.</param>
    public void Close(int finishedLevel, double hours, double sourceHours, long gold)
    {
        if (finishedLevel < _bandStart || finishedLevel != ladder.BandEnd(ladder.TierAt(finishedLevel)))
        {
            return;
        }

        _rows.Add(new GoldBandRow(
            _bandStart,
            finishedLevel,
            hours - _bandStartHours,
            this.Take(CurrencyReason.MonsterLoot),
            this.Take(CurrencyReason.VendorSale),
            -this.Take(CurrencyReason.CraftingFee),
            -this.Take(CurrencyReason.VendorPurchase),
            -this.Take(CurrencyReason.Repair),
            -this.Take(CurrencyReason.Enhancement),
            -this.Take(CurrencyReason.Enchanting),
            -this.Take(CurrencyReason.DeathDrop),
            gold,
            this.Take(CurrencyReason.Quest) + this.Take(CurrencyReason.Tower) + this.Take(CurrencyReason.WorldBoss) + this.Take(CurrencyReason.Treasure),
            sourceHours - _bandStartSourceHours));
        _bandStart = finishedLevel + 1;
        _bandStartHours = hours;
        _bandStartSourceHours = sourceHours;
    }

    private long Take(CurrencyReason reason)
    {
        long value = _gold[(byte)reason];
        _gold[(byte)reason] = 0;
        return value;
    }
}
