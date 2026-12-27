// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Contracts.Entities.Vitals.S2C;

namespace Carbon.Desktop.Networking.Player;

/// <summary>The hero's gold and diamonds, and the number of the last message that told them.</summary>
internal sealed class HeroPurse
{
    private long _gold;
    private long _diamonds;

    public long Gold => Interlocked.Read(ref _gold);

    public long Diamonds => Interlocked.Read(ref _diamonds);

    public ulong WalletSequence { get; private set; }

    public bool HasWalletSync { get; private set; }

    /// <summary>
    /// Empties the purse of the character played before. Call it before asking to enter the world: the server pushes it
    /// on entry, and it may arrive before the reply (issue #410).
    /// </summary>
    public void Empty()
    {
        _ = Interlocked.Exchange(ref _gold, 0L);
        _ = Interlocked.Exchange(ref _diamonds, 0L);
        this.ForgetNumber();
    }

    /// <summary>
    /// Forgets the number of the last wallet message, since a new link counts afresh. The purse stays as it was until the
    /// server tells it again.
    /// </summary>
    public void ForgetNumber()
    {
        this.WalletSequence = 0UL;
        this.HasWalletSync = false;
    }

    /// <summary>Applies an authoritative wallet update if its sequence is current, returning whether it was applied.</summary>
    public bool Take(WalletChangedEvent wallet)
    {
        ArgumentNullException.ThrowIfNull(wallet);
        if (this.HasWalletSync && wallet.Sequence < this.WalletSequence)
        {
            return false;
        }

        this.HasWalletSync = true;
        this.WalletSequence = wallet.Sequence;
        _ = Interlocked.Exchange(ref _gold, Math.Max(0L, wallet.Gold));
        _ = Interlocked.Exchange(ref _diamonds, Math.Max(0L, wallet.Diamonds));
        return true;
    }
}
