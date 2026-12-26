// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Farm plots in SQL (ADR-103; table <c>farm_plots</c>).</summary>
public sealed class SqlFarmPlotStore : IFarmPlotStore
{
    private const string LoadSql = """
        SELECT tile_x, tile_y, owner_id, crop, planted_at, grown_seconds, settled_at, watered_until
        FROM farm_plots
        WHERE world_id = @world;
        """;

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlFarmPlotStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlFarmPlotStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<FarmPlotRecord>> LoadAsync(string worldId, CancellationToken ct = default) =>
        await _database.RowsAsync(
            LoadSql,
            reader => new FarmPlotRecord(
                worldId,
                (int)reader.Number(0),
                (int)reader.Number(1),
                unchecked((ulong)reader.Number(2)),
                (byte)reader.Number(3),
                reader.Number(4),
                reader.Number(5),
                reader.Number(6),
                reader.Number(7)),
            ct,
            ("@world", worldId)).ConfigureAwait(false);
}
