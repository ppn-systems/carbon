// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.Data.Tables.Progression;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.Progression;

/// <summary>Challenge tower progress over <c>Nalix.Database</c> (table <c>tower_progress</c>, ADR-225 D8).</summary>
public sealed class TowerStore
{
    private const int HoldingBytes = 8;
    private readonly CarbonDatabase _database;

    internal TowerStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads tower progress for <paramref name="characterId"/>.</summary>
    public Task<TowerProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return _database.ReadAsync(characterId, static (snap, id) =>
            snap.TryFindByKey<Guid, TowerProgress>(id, out TowerProgress row)
                ? new TowerProgressRecord(row.HighestFloor, row.WaitingGold, Decode(row.WaitingItems))
                : default, ct);
    }

    /// <summary>
    /// Records that every floor up to <paramref name="floor"/> is passed, and puts what each floor not passed before pays
    /// among what waits, in one write. A floor that was already passed pays nothing, however often it is told.
    /// </summary>
    /// <param name="characterId">The character.</param>
    /// <param name="floor">The highest floor passed.</param>
    /// <param name="pay">What one floor pays.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The floors this call paid, lowest first.</returns>
    public Task<IReadOnlyList<TowerPaidFloor>> PassAsync(
        Guid characterId, int floor, Func<Guid, int, TowerProgressRecord> pay, CancellationToken ct = default) =>
        _database.WriteAsync((characterId, floor, pay), static (tx, state) =>
        {
            TableSet<Guid, TowerProgress> table = tx.Table<Guid, TowerProgress>();
            bool exists = table.TryFindByKey(state.characterId, out TowerProgress row);
            if (state.floor <= (exists ? row.HighestFloor : 0))
            {
                return (IReadOnlyList<TowerPaidFloor>)[];
            }

            if (!exists)
            {
                row = new TowerProgress { CharacterId = state.characterId, WaitingItems = [] };
            }

            List<TowerPaidFloor> paid = [];
            List<TowerHolding> waiting = Decode(row.WaitingItems);
            for (int at = row.HighestFloor + 1; at <= state.floor; at++)
            {
                TowerProgressRecord owed = state.pay(state.characterId, at);
                paid.Add(new TowerPaidFloor(at, owed));
                row.WaitingGold += owed.WaitingGold;
                Add(waiting, owed.WaitingItems);
            }

            row.HighestFloor = state.floor;
            row.WaitingItems = Encode(waiting);
            if (exists)
            {
                _ = table.Update(in row);
            }
            else
            {
                _ = table.Insert(row);
            }

            return paid;
        }, ct);

    /// <summary>
    /// Takes up to <paramref name="most"/> out of what waits, or everything when <paramref name="most"/> is null, and
    /// returns what was taken. Two callers cannot take the same.
    /// </summary>
    public Task<TowerProgressRecord> TakeWaitingAsync(Guid characterId, TowerProgressRecord? most = null, CancellationToken ct = default) =>
        _database.WriteAsync((characterId, most), static (tx, state) =>
        {
            TableSet<Guid, TowerProgress> table = tx.Table<Guid, TowerProgress>();
            if (!table.TryFindByKey(state.characterId, out TowerProgress row))
            {
                return default;
            }

            List<TowerHolding> waiting = Decode(row.WaitingItems);
            long gold = state.most is { } limit ? Math.Min(row.WaitingGold, limit.WaitingGold) : row.WaitingGold;
            List<TowerHolding> taken = [];
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                TowerHolding held = waiting[i];
                int count = state.most is { } bound ? Math.Min(held.Count, CountOf(bound.WaitingItems, held.ItemId)) : held.Count;
                if (count <= 0)
                {
                    continue;
                }

                taken.Add(new TowerHolding(held.ItemId, count));
                if (count == held.Count)
                {
                    waiting.RemoveAt(i);
                }
                else
                {
                    waiting[i] = held with { Count = held.Count - count };
                }
            }

            if (gold == 0L && taken.Count == 0)
            {
                return default;
            }

            row.WaitingGold -= gold;
            row.WaitingItems = Encode(waiting);
            _ = table.Update(in row);
            return new TowerProgressRecord(row.HighestFloor, gold, taken);
        }, ct);

    /// <summary>Puts back among what waits what could not be handed over.</summary>
    public Task HoldAsync(Guid characterId, TowerProgressRecord held, CancellationToken ct = default) =>
        _database.WriteAsync((characterId, held), static (tx, state) =>
        {
            TableSet<Guid, TowerProgress> table = tx.Table<Guid, TowerProgress>();
            if (table.TryFindByKey(state.characterId, out TowerProgress row))
            {
                List<TowerHolding> waiting = Decode(row.WaitingItems);
                Add(waiting, state.held.WaitingItems);
                row.WaitingGold += state.held.WaitingGold;
                row.WaitingItems = Encode(waiting);
                _ = table.Update(in row);
            }
        }, ct);

    private static int CountOf(IReadOnlyList<TowerHolding>? items, uint itemId)
    {
        for (int i = 0; i < (items?.Count ?? 0); i++)
        {
            if (items![i].ItemId == itemId)
            {
                return items[i].Count;
            }
        }

        return 0;
    }

    private static void Add(List<TowerHolding> waiting, IReadOnlyList<TowerHolding>? more)
    {
        for (int i = 0; i < (more?.Count ?? 0); i++)
        {
            TowerHolding added = more![i];
            int at = waiting.FindIndex(h => h.ItemId == added.ItemId);
            if (at < 0)
            {
                waiting.Add(added);
            }
            else
            {
                waiting[at] = added with { Count = waiting[at].Count + added.Count };
            }
        }
    }

    private static List<TowerHolding> Decode(byte[]? blob)
    {
        List<TowerHolding> items = [];
        for (int at = 0; blob is not null && at + HoldingBytes <= blob.Length; at += HoldingBytes)
        {
            items.Add(new TowerHolding(
                BinaryPrimitives.ReadUInt32LittleEndian(blob.AsSpan(at)),
                BinaryPrimitives.ReadInt32LittleEndian(blob.AsSpan(at + 4))));
        }

        return items;
    }

    private static byte[] Encode(List<TowerHolding> items)
    {
        byte[] blob = new byte[items.Count * HoldingBytes];
        for (int i = 0; i < items.Count; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(i * HoldingBytes), items[i].ItemId);
            BinaryPrimitives.WriteInt32LittleEndian(blob.AsSpan((i * HoldingBytes) + 4), items[i].Count);
        }

        return blob;
    }
}
