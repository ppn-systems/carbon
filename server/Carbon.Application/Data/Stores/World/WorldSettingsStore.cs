// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Data.Tables.World;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.World;

/// <summary>Stored world generation settings over <c>Nalix.Database</c> (table <c>world_settings</c>, ADR-175 D1).</summary>
public sealed class WorldSettingsStore
{
    private readonly CarbonDatabase _database;

    internal WorldSettingsStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads all stored world settings.</summary>
    public Task<IReadOnlyList<WorldSettingsRecord>> LoadAllAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<WorldSettingsRecord>>(_database.Read(static snap =>
        {
            List<WorldSettingsRecord> rows = [];
            foreach (WorldSettings row in snap.Scan<string, WorldSettings>())
            {
                rows.Add(new WorldSettingsRecord(
                    row.WorldId, row.Seed, row.Frequency, row.TileSize, row.Generator, row.GeneratorVersion));
            }

            return rows;
        }));
    }

    /// <summary>Inserts any world settings that do not yet exist.</summary>
    public Task AddAsync(IReadOnlyList<WorldSettingsRecord> worlds, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(worlds);
        if (worlds.Count == 0)
        {
            return Task.CompletedTask;
        }

        return _database.WriteAsync("world_settings", "INSERT", worlds, static (tx, items) =>
        {
            TableSet<string, WorldSettings> table = tx.Table<string, WorldSettings>();
            for (int i = 0; i < items.Count; i++)
            {
                WorldSettingsRecord w = items[i];
                if (table.ContainsKey(w.WorldId))
                {
                    continue;
                }

                _ = table.Insert(new WorldSettings
                {
                    WorldId = w.WorldId,
                    Seed = w.Seed,
                    Frequency = w.Frequency,
                    TileSize = w.TileSize,
                    Generator = w.Generator,
                    GeneratorVersion = w.GeneratorVersion,
                });
            }
        }, ct);
    }
}
