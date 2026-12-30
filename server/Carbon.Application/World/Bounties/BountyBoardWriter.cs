// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.Data.Stores.Progression;
using Carbon.Application.World.Core.Persistence;

namespace Carbon.Application.World.Bounties;

/// <summary>
/// Writes the changed boards, but not one that has paid a claim which is not saved yet: the world save writes that one with
/// the pay (ADR-175 D7). Every write of a board takes its turn here: an older board written after a claimed one would pay the
/// bounty again. A board that could not be written is still changed, and the next flush takes it as it is then, so nothing
/// older covers it.
/// </summary>
internal sealed class BountyBoardWriter(BountyBoardMemory memory, BountyStore store)
{
    private readonly FlushTurns _flushes = new();

    // Only the one flush whose turn it is fills, writes and ends the batch.
    private readonly List<BountyBoardRecord> _batch = new();

    /// <summary>Writes every changed board, or only the one of <paramref name="only"/>.</summary>
    public Task FlushAsync(Guid? only = null, CancellationToken ct = default) => _flushes.RunAsync(token => this.WriteAsync(only, token), ct);

    /// <summary>Runs another write of boards in its turn.</summary>
    public Task InTurnAsync(Func<CancellationToken, Task> write, CancellationToken ct) => _flushes.RunAsync(write, ct);

    private async Task WriteAsync(Guid? only, CancellationToken ct)
    {
        lock (memory.Gate)
        {
            this.TakeChangedLocked(only);
        }

        if (_batch.Count == 0)
        {
            return;
        }

        bool written = false;
        try
        {
            await store.SaveBoardsAsync(_batch, ct).ConfigureAwait(false);
            written = true;
        }
        finally
        {
            lock (memory.Gate)
            {
                this.EndWriteLocked(written);
            }
        }
    }

    private void TakeChangedLocked(Guid? only)
    {
        if (only is { } one)
        {
            if (memory.TryGetLocked(one, out BountyBoardEntry? entry))
            {
                this.TakeLocked(one, entry);
            }

            return;
        }

        Dictionary<Guid, BountyBoardEntry>.Enumerator entries = memory.EntriesLocked();
        while (entries.MoveNext())
        {
            this.TakeLocked(entries.Current.Key, entries.Current.Value);
        }
    }

    private void TakeLocked(Guid characterId, BountyBoardEntry entry)
    {
        if (entry.Day.HasChanges && entry.PaidBy is null)
        {
            _batch.Add(new BountyBoardRecord(characterId, entry.Day.TakeState()));
            entry.IsWriting = true;
        }
    }

    // A board being written is not dropped, so each is still here.
    private void EndWriteLocked(bool written)
    {
        for (int i = 0; i < _batch.Count; i++)
        {
            Guid characterId = _batch[i].CharacterId;
            if (memory.TryGetLocked(characterId, out BountyBoardEntry? entry))
            {
                entry.IsWriting = false;
                if (!written)
                {
                    entry.Day.KeepUnsaved();
                }

                memory.DropIfSavedLocked(characterId);
            }
        }

        _batch.Clear();
    }
}
