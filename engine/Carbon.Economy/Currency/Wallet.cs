// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Economy.Currency;

/// <summary>
/// Server-authoritative currency balances of one character, kept outside the inventory.
/// Balances are signed 64-bit, never negative and never above their cap; every mutation is overflow-checked,
/// all-or-nothing, and recorded in the <see cref="ICurrencyLedger"/> with a gap-free <see cref="Sequence"/>.
/// Not thread-safe by design: wallets are mutated only on the world tick thread.
/// </summary>
public sealed class Wallet
{
    private readonly ICurrencyLedger? _ledger;
    private long _gold;
    private long _diamonds;

    /// <summary>
    /// Initializes a new instance of the <see cref="Wallet"/> class with zero balances.
    /// </summary>
    /// <param name="ownerId">Owning character id (written into ledger entries).</param>
    /// <param name="goldCap">Maximum gold balance.</param>
    /// <param name="diamondCap">Maximum diamond balance.</param>
    /// <param name="ledger">Optional audit ledger.</param>
    public Wallet(ulong ownerId, long goldCap = long.MaxValue, long diamondCap = long.MaxValue, ICurrencyLedger? ledger = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(goldCap);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(diamondCap);
        this.OwnerId = ownerId;
        this.GoldCap = goldCap;
        this.DiamondCap = diamondCap;
        _ledger = ledger;
    }

    /// <summary>Gets the owning character id.</summary>
    public ulong OwnerId { get; }

    /// <summary>Gets the maximum gold balance.</summary>
    public long GoldCap { get; }

    /// <summary>Gets the maximum diamond balance.</summary>
    public long DiamondCap { get; }

    /// <summary>Gets the current gold balance.</summary>
    public long Gold => _gold;

    /// <summary>Gets the current diamond balance.</summary>
    public long Diamonds => _diamonds;

    /// <summary>Gets the number of committed mutations (sequence of the last ledger entry).</summary>
    public ulong Sequence { get; private set; }

    /// <summary>
    /// Gets the gold room kept free under <see cref="GoldCap"/> for a request whose commit is not yet known; every
    /// credit treats it as taken. Never saved and not a ledger event.
    /// </summary>
    public long ReservedGold { get; private set; }

    /// <summary>
    /// Keeps <paramref name="amount"/> of gold room free, replacing what was kept before; <c>0</c> releases it.
    /// </summary>
    /// <param name="amount">Non-negative amount.</param>
    public void ReserveGold(long amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        this.ReservedGold = amount;
    }

    /// <summary>
    /// Gets the balance of <paramref name="currency"/>.
    /// </summary>
    /// <param name="currency">Currency.</param>
    /// <returns>Current balance.</returns>
    public long GetBalance(CurrencyKind currency) => currency == CurrencyKind.Diamond ? _diamonds : _gold;

    /// <summary>
    /// Gets the cap of <paramref name="currency"/>.
    /// </summary>
    /// <param name="currency">Currency.</param>
    /// <returns>Maximum balance.</returns>
    public long GetCap(CurrencyKind currency) => currency == CurrencyKind.Diamond ? this.DiamondCap : this.GoldCap;

    /// <summary>
    /// Checks whether <paramref name="amount"/> can be spent.
    /// </summary>
    /// <param name="currency">Currency.</param>
    /// <param name="amount">Non-negative amount.</param>
    /// <returns><see langword="true"/> when the balance covers the amount.</returns>
    public bool CanAfford(CurrencyKind currency, long amount) => amount >= 0 && this.GetBalance(currency) >= amount;

    /// <summary>
    /// Checks whether <paramref name="amount"/> can be credited without exceeding the cap or the reserved gold room.
    /// </summary>
    /// <param name="currency">Currency.</param>
    /// <param name="amount">Non-negative amount.</param>
    /// <returns><see langword="true"/> when the credit fits.</returns>
    public bool CanReceive(CurrencyKind currency, long amount) =>
        amount >= 0 && amount <= Math.Max(
            0L,
            this.GetCap(currency) - this.GetBalance(currency) - (currency == CurrencyKind.Gold ? this.ReservedGold : 0L));

    /// <summary>
    /// Credits <paramref name="amount"/>. Rejected entirely (no partial credit) when it would exceed the cap.
    /// </summary>
    /// <param name="currency">Currency.</param>
    /// <param name="amount">Non-negative amount (<c>0</c> is a successful no-op).</param>
    /// <param name="reason">Audit reason.</param>
    /// <param name="tick">Simulation tick.</param>
    /// <param name="counterpartyId">Other party for trades.</param>
    /// <returns>The outcome.</returns>
    public EconomyOutcome TryCredit(CurrencyKind currency, long amount, CurrencyReason reason, ulong tick = 0, ulong counterpartyId = 0)
    {
        EconomyOutcome check = this.ValidateCredit(currency, amount);
        if (!check.IsOk || amount == 0)
        {
            return check;
        }

        this.Apply(currency, amount, reason, tick, counterpartyId);
        return EconomyOutcome.Ok;
    }

    /// <summary>
    /// Atomically checks and debits <paramref name="amount"/>. Nothing changes when funds are insufficient.
    /// </summary>
    /// <param name="currency">Currency.</param>
    /// <param name="amount">Non-negative amount (<c>0</c> is a successful no-op).</param>
    /// <param name="reason">Audit reason.</param>
    /// <param name="tick">Simulation tick.</param>
    /// <param name="counterpartyId">Other party for trades.</param>
    /// <returns>The outcome.</returns>
    public EconomyOutcome TrySpend(CurrencyKind currency, long amount, CurrencyReason reason, ulong tick = 0, ulong counterpartyId = 0)
    {
        EconomyOutcome check = this.ValidateSpend(currency, amount);
        if (!check.IsOk || amount == 0)
        {
            return check;
        }

        this.Apply(currency, -amount, reason, tick, counterpartyId);
        return EconomyOutcome.Ok;
    }

    /// <summary>
    /// Atomically debits gold and diamonds together: both are debited or neither is.
    /// </summary>
    /// <param name="gold">Gold amount.</param>
    /// <param name="diamonds">Diamond amount.</param>
    /// <param name="reason">Audit reason.</param>
    /// <param name="tick">Simulation tick.</param>
    /// <returns>The outcome.</returns>
    public EconomyOutcome TrySpend(long gold, long diamonds, CurrencyReason reason, ulong tick = 0)
    {
        EconomyOutcome goldCheck = this.ValidateSpend(CurrencyKind.Gold, gold);
        if (!goldCheck.IsOk)
        {
            return goldCheck;
        }

        EconomyOutcome diamondCheck = this.ValidateSpend(CurrencyKind.Diamond, diamonds);
        if (!diamondCheck.IsOk)
        {
            return diamondCheck;
        }

        if (gold > 0)
        {
            this.Apply(CurrencyKind.Gold, -gold, reason, tick, 0);
        }

        if (diamonds > 0)
        {
            this.Apply(CurrencyKind.Diamond, -diamonds, reason, tick, 0);
        }

        return EconomyOutcome.Ok;
    }

    /// <summary>
    /// Atomically moves currency between two wallets (player trade). Fails without changes when the source lacks
    /// funds or the destination would exceed its cap.
    /// </summary>
    /// <param name="from">Paying wallet.</param>
    /// <param name="to">Receiving wallet.</param>
    /// <param name="currency">Currency.</param>
    /// <param name="amount">Positive amount.</param>
    /// <param name="tick">Simulation tick.</param>
    /// <returns>The outcome.</returns>
    public static EconomyOutcome TryTransfer(Wallet from, Wallet to, CurrencyKind currency, long amount, ulong tick = 0)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (ReferenceEquals(from, to))
        {
            return EconomyOutcome.Fail(EconomyError.SameWallet);
        }

        if (amount <= 0)
        {
            return EconomyOutcome.Fail(EconomyError.InvalidAmount);
        }

        EconomyOutcome spend = from.ValidateSpend(currency, amount);
        if (!spend.IsOk)
        {
            return spend;
        }

        EconomyOutcome credit = to.ValidateCredit(currency, amount);
        if (!credit.IsOk)
        {
            return credit;
        }

        from.Apply(currency, -amount, CurrencyReason.Trade, tick, to.OwnerId);
        to.Apply(currency, amount, CurrencyReason.Trade, tick, from.OwnerId);
        return EconomyOutcome.Ok;
    }

    /// <summary>
    /// Restores persisted balances (character load). Not a ledger event.
    /// </summary>
    /// <param name="gold">Persisted gold.</param>
    /// <param name="diamonds">Persisted diamonds.</param>
    /// <param name="sequence">Persisted ledger sequence.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a balance is negative or above its cap.</exception>
    public void Restore(long gold, long diamonds, ulong sequence)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(gold);
        ArgumentOutOfRangeException.ThrowIfNegative(diamonds);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(gold, this.GoldCap);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(diamonds, this.DiamondCap);
        _gold = gold;
        _diamonds = diamonds;
        this.Sequence = sequence;
    }

    private EconomyOutcome ValidateCredit(CurrencyKind currency, long amount)
    {
        if (amount < 0 || currency is not (CurrencyKind.Gold or CurrencyKind.Diamond))
        {
            return EconomyOutcome.Fail(EconomyError.InvalidAmount);
        }

        return this.CanReceive(currency, amount) ? EconomyOutcome.Ok : EconomyOutcome.Fail(EconomyError.BalanceCapExceeded);
    }

    private EconomyOutcome ValidateSpend(CurrencyKind currency, long amount)
    {
        if (amount < 0 || currency is not (CurrencyKind.Gold or CurrencyKind.Diamond))
        {
            return EconomyOutcome.Fail(EconomyError.InvalidAmount);
        }

        return this.CanAfford(currency, amount) ? EconomyOutcome.Ok : EconomyOutcome.Fail(EconomyError.InsufficientFunds);
    }

    private void Apply(CurrencyKind currency, long delta, CurrencyReason reason, ulong tick, ulong counterpartyId)
    {
        long balance;
        if (currency == CurrencyKind.Diamond)
        {
            _diamonds += delta;
            balance = _diamonds;
        }
        else
        {
            _gold += delta;
            balance = _gold;
        }

        this.Sequence++;
        _ledger?.Record(new CurrencyLedgerEntry(this.OwnerId, this.Sequence, currency, delta, balance, reason, tick, counterpartyId));
    }
}
