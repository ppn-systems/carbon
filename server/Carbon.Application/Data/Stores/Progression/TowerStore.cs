// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Data.Tables.Progression;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.Progression;

/// <summary>Challenge tower progress over <c>Nalix.Database</c> (table <c>tower_progress</c>, ADR-095).</summary>
public sealed class TowerStore
{
    private readonly CarbonDatabase _database;

    internal TowerStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads tower progress for <paramref name="characterId"/>.</summary>
    public Task<TowerProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return _database.ReadAsync(characterId, static (snap, id) =>
            snap.TryFindByKey<Guid, TowerProgress>(id, out TowerProgress row)
                ? new TowerProgressRecord(row.HighestFloor, row.Week, row.ClaimedMask)
                : default, ct);
    }

    /// <summary>Records the highest cleared floor monotonically.</summary>
    public Task SaveHighestFloorAsync(Guid characterId, int floor, CancellationToken ct = default) =>
        _database.WriteAsync("tower_progress", "UPSERT", (characterId, floor), static (tx, state) =>
        {
            TableSet<Guid, TowerProgress> table = tx.Table<Guid, TowerProgress>();
            if (table.TryFindByKey(state.characterId, out TowerProgress row))
            {
                if (state.floor > row.HighestFloor)
                {
                    row.HighestFloor = state.floor;
                    _ = table.Update(in row);
                }

                return;
            }

            _ = table.Insert(new TowerProgress
            {
                CharacterId = state.characterId,
                HighestFloor = state.floor,
                Week = 0,
                ClaimedMask = 0,
            });
        }, ct);

    /// <summary>Atomically claims a weekly milestone bit if not yet claimed for <paramref name="week"/>.</summary>
    public Task<bool> TryClaimAsync(Guid characterId, int week, int milestoneBit, CancellationToken ct = default) =>
        _database.WriteAsync("tower_progress", "UPDATE", (characterId, week, milestoneBit), static (tx, state) =>
        {
            TableSet<Guid, TowerProgress> table = tx.Table<Guid, TowerProgress>();
            if (!table.TryFindByKey(state.characterId, out TowerProgress row))
            {
                _ = table.Insert(new TowerProgress
                {
                    CharacterId = state.characterId,
                    HighestFloor = 0,
                    Week = state.week,
                    ClaimedMask = state.milestoneBit,
                });
                return true;
            }

            if (row.Week < state.week)
            {
                row.Week = state.week;
                row.ClaimedMask = state.milestoneBit;
                return table.Update(in row);
            }

            if (row.Week == state.week && (row.ClaimedMask & state.milestoneBit) == 0)
            {
                row.ClaimedMask |= state.milestoneBit;
                return table.Update(in row);
            }

            return false;
        }, ct);

    /// <summary>Releases a milestone bit when a claim roll-back occurs.</summary>
    public Task ReleaseClaimAsync(Guid characterId, int week, int milestoneBit, CancellationToken ct = default) =>
        _database.WriteAsync("tower_progress", "UPDATE", (characterId, week, milestoneBit), static (tx, state) =>
        {
            TableSet<Guid, TowerProgress> table = tx.Table<Guid, TowerProgress>();
            if (table.TryFindByKey(state.characterId, out TowerProgress row) && row.Week == state.week)
            {
                row.ClaimedMask &= ~state.milestoneBit;
                _ = table.Update(in row);
            }
        }, ct);
}
