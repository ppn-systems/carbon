// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Persistence.Handover;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Application.World.Treasure.Hunts;

namespace Carbon.Application.World.Persistence.Characters;

/// <summary>Persists a single departing player's record and dirty sidecar state during a cross-world transfer (ADR-050, ADR-077).</summary>
internal sealed class TransferredPlayerFlush(
    Lock gate,
    OwedCharacters owed,
    HuntFlush huntFlush,
    RiftProgressSaves? riftSaves,
    WorldSaveService saves,
    BountyProgressBook? bountyBook,
    CodexSaver codexSaver)
{
    private readonly Lock _gate = gate;
    private readonly OwedCharacters _owed = owed;
    private readonly HuntFlush _huntFlush = huntFlush;
    private readonly RiftProgressSaves? _riftSaves = riftSaves;
    private readonly WorldSaveService _saves = saves;
    private readonly BountyProgressBook? _bountyBook = bountyBook;
    private readonly CodexSaver _codexSaver = codexSaver;

    /// <summary>Holds the transfer under the world lock and flushes the transferred character's stores.</summary>
    public async Task FlushAsync(CharacterRecord transferredRecord, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transferredRecord);

        // Before the first await: a save that fails must leave the record to be retried with the plots.
        lock (_gate)
        {
            _owed.HoldTransfer(transferredRecord);
        }

        await _huntFlush.FlushAsync(ct).ConfigureAwait(false);
        if (_riftSaves is { } rifts)
        {
            await rifts.SaveAsync(ct).ConfigureAwait(false); // Before the wallet it paid into.
        }

        await _saves.SaveTransferredAsync(transferredRecord, ct).ConfigureAwait(false);
        if (_bountyBook is { } bounties)
        {
            await bounties.Writer.FlushAsync(transferredRecord.Id, ct).ConfigureAwait(false);
        }

        await _codexSaver.FlushCharacterDirtyAsync(transferredRecord.Id, ct).ConfigureAwait(false);
    }
}
