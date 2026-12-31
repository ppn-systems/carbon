// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.World;
using Carbon.Application.Data.Tables.World;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.World;

/// <summary>Serialized <c>ChunkDelta</c> records over <c>Nalix.Database</c> (table <c>world_chunk_deltas</c>).</summary>
public sealed class ChunkDeltaStore
{
    private readonly CarbonDatabase _database;

    internal ChunkDeltaStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads all stored chunk delta records across all worlds.</summary>
    public Task<IReadOnlyList<ChunkDeltaRecord>> LoadAllAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<ChunkDeltaRecord>>(_database.Read(static snap =>
        {
            List<ChunkDeltaRecord> rows = [];
            foreach (ChunkDelta row in snap.Scan<ulong, ChunkDelta>())
            {
                rows.Add(new ChunkDeltaRecord(
                    row.ChunkX, row.ChunkY, row.Revision, row.GeneratorVersion, row.Payload, row.WorldId));
            }

            return rows;
        }));
    }

    /// <summary>Upserts a batch of chunk delta records in one transaction.</summary>
    public Task SaveBatchAsync(List<ChunkDeltaRecord> deltas, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(deltas);
        if (deltas.Count == 0)
        {
            return Task.CompletedTask;
        }

        return _database.WriteAsync(deltas, WriteBatch, ct);
    }

    internal static void WriteBatch(DatabaseTransaction tx, IReadOnlyList<ChunkDeltaRecord> deltas)
    {
        TableSet<ulong, ChunkDelta> table = tx.Table<ulong, ChunkDelta>();
        for (int i = 0; i < deltas.Count; i++)
        {
            ChunkDeltaRecord d = deltas[i];
            if (table.TryFindByUniqueIndex(ChunkDelta.IndexByWorldIdAndChunkXAndChunkY, (d.WorldId, d.ChunkX, d.ChunkY), out ChunkDelta existing))
            {
                existing.Revision = d.Revision;
                existing.GeneratorVersion = d.GeneratorVersion;
                existing.Payload = d.Payload;
                _ = table.Update(in existing);
            }
            else
            {
                _ = table.Insert(new ChunkDelta
                {
                    WorldId = d.WorldId,
                    ChunkX = d.ChunkX,
                    ChunkY = d.ChunkY,
                    Revision = d.Revision,
                    GeneratorVersion = d.GeneratorVersion,
                    Payload = d.Payload,
                });
            }
        }
    }
}
