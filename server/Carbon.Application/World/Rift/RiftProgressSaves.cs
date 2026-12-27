// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.Persistence;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Rift;

/// <summary>
/// Stores what a won run earned. The day's count and the best tier are stored before the wallet and the bag they paid into
/// (the flush and the move home both await this first), and before a reward letter is sent: a crash between the two loses
/// that one reward, never pays it twice.
/// </summary>
internal sealed class RiftProgressSaves(RiftLedger ledger, RiftItemRewards items, ILogger logger)
{
    /// <summary>Gets whether the character's row is not stored yet.</summary>
    public bool IsUnsaved(Guid characterId) => ledger.IsUnsaved(characterId);

    public void Start() => _ = this.SaveAsync(CancellationToken.None);

    public async Task SaveAsync(CancellationToken ct)
    {
        await ledger.SaveAsync(ex => logger.StoreFailed(ex, "Rift progress"), ct).ConfigureAwait(false);

        await items.SendAsync(ledger, ex => logger.StoreFailed(ex, "Rift reward mail"), ct).ConfigureAwait(false);
    }
}
