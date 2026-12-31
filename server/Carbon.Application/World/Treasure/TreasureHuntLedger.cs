// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.Data.Stores.Progression;
using Carbon.Application.World.Treasure.Rewards;

namespace Carbon.Application.World.Treasure;

/// <summary>
/// Unsaved hunt writes of one world. A write stays pending until the store took it, so a relog before the flush still sees
/// it, and a payment is released only once its delete is saved. The <c>*Locked</c> members run under the world lock.
/// </summary>
internal sealed class TreasureHuntLedger(Lock gate, TreasureHuntStore? store)
{
    private readonly Dictionary<Guid, Write> _pending = [];
    private readonly Queue<TreasurePayment> _payable = new();

    /// <summary>Gets the number of payments ready to drop.</summary>
    public int PayableCount => _payable.Count;

    public void UpsertLocked(TreasureHuntRecord record) => _pending[record.CharacterId] = new Write(record.CharacterId, record, null);

    public void DeleteLocked(Guid characterId, TreasurePayment? payment = null) =>
        _pending[characterId] = new Write(characterId, null, payment);

    /// <summary>Whether a won treasure of this character has not dropped yet.</summary>
    public bool HasPaymentLocked(Guid characterId) => _pending.TryGetValue(characterId, out Write? write) && write.Payment is not null;

    /// <summary>Whether a running hunt of this character waits for the store, so its bag may lack the map.</summary>
    public bool HasUnsavedHuntLocked(Guid characterId) => _pending.TryGetValue(characterId, out Write? write) && write.Waits;

    public bool TryDequeuePayableLocked(out TreasurePayment? payment) => _payable.TryDequeue(out payment);

    /// <summary>Gets the newest state of a character's hunt: the pending write, else the stored row.</summary>
    public async Task<TreasureHuntRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (_pending.TryGetValue(characterId, out Write? write))
            {
                return write.Record;
            }
        }

        return store is null ? null : await store.LoadAsync(characterId, ct).ConfigureAwait(false);
    }

    /// <summary>Takes the pending writes. Hold the world's save turn from here to the end of <see cref="SaveAsync"/>.</summary>
    public Batch CollectLocked() => new([.. _pending.Values]);

    /// <summary>Saves a batch outside the world lock. A failed write stays pending for the next flush.</summary>
    public async Task SaveAsync(Batch batch, CancellationToken ct)
    {
        foreach (Write write in batch.Writes)
        {
            if (store is not null)
            {
                if (write.Record is null)
                {
                    await store.DeleteAsync(write.CharacterId, ct).ConfigureAwait(false);
                }
                else
                {
                    await store.UpsertAsync(write.Record, ct).ConfigureAwait(false);
                }
            }

            lock (gate)
            {
                // Without a store the rows stay here: they are the only copy.
                if (_pending.TryGetValue(write.CharacterId, out Write? current) && ReferenceEquals(current, write))
                {
                    if (store is not null)
                    {
                        _ = _pending.Remove(write.CharacterId);
                    }
                    else
                    {
                        _pending[write.CharacterId] = write with { Payment = null };
                    }

                    if (write.Payment is not null)
                    {
                        _payable.Enqueue(write.Payment);
                    }
                }
            }
        }
    }

    internal sealed record Write(Guid CharacterId, TreasureHuntRecord? Record, TreasurePayment? Payment)
    {
        /// <summary>Gets whether this write is a running hunt.</summary>
        public bool Waits => this.Record is not null;
    }

    internal readonly record struct Batch(Write[] Writes)
    {
        /// <summary>Whether this batch writes a running hunt of the character, so its bag may lack the map.</summary>
        public bool HasHuntOf(Guid characterId)
        {
            for (int i = 0; i < this.Writes.Length; i++)
            {
                if (this.Writes[i].Waits && this.Writes[i].CharacterId == characterId)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
