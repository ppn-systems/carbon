// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Data.Tables.Progression;

namespace Carbon.Application.Data.Stores.Progression;

/// <summary>Running treasure hunt per character over <c>Nalix.Database</c> (table <c>treasure_hunts</c>, ADR-088).</summary>
public sealed class TreasureHuntStore
{
    private readonly CarbonDatabase _database;

    internal TreasureHuntStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads the active treasure hunt for <paramref name="characterId"/>.</summary>
    public Task<TreasureHuntRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return _database.ReadAsync(characterId, static (snap, id) =>
            snap.TryFindByKey<Guid, TreasureHunt>(id, out TreasureHunt row)
                ? new TreasureHuntRecord(id, row.Tier, row.WorldId, row.TileX, row.TileY, row.CentreX, row.CentreY)
                : null, ct);
    }

    /// <summary>Upserts a treasure hunt record.</summary>
    public Task UpsertAsync(TreasureHuntRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        return _database.WriteAsync("treasure_hunts", "UPSERT", record, static (tx, r) =>
        {
            tx.Table<Guid, TreasureHunt>().Upsert(new TreasureHunt
            {
                CharacterId = r.CharacterId,
                Tier = r.Tier,
                WorldId = r.WorldId,
                TileX = r.TileX,
                TileY = r.TileY,
                CentreX = r.CentreX,
                CentreY = r.CentreY,
            });
        }, ct);
    }

    /// <summary>Deletes the treasure hunt for <paramref name="characterId"/>.</summary>
    public Task DeleteAsync(Guid characterId, CancellationToken ct = default) =>
        _database.WriteAsync("treasure_hunts", "DELETE", characterId, static (tx, id) =>
        {
            _ = tx.Table<Guid, TreasureHunt>().Delete(id);
        }, ct);
}
