// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>The running treasure hunt per character in SQL (table <c>treasure_hunts</c>, ADR-088).</summary>
public sealed class SqlTreasureHuntStore : ITreasureHuntStore
{
    private const string LoadSql = """
        SELECT tier, world_id, tile_x, tile_y, centre_x, centre_y
        FROM treasure_hunts
        WHERE character_id = @charId;
        """;

    private const string UpsertSql = """
        INSERT INTO treasure_hunts (character_id, tier, world_id, tile_x, tile_y, centre_x, centre_y)
        VALUES (@charId, @tier, @world, @tileX, @tileY, @centreX, @centreY)
        ON CONFLICT (character_id)
        DO UPDATE SET
            tier = excluded.tier,
            world_id = excluded.world_id,
            tile_x = excluded.tile_x,
            tile_y = excluded.tile_y,
            centre_x = excluded.centre_x,
            centre_y = excluded.centre_y;
        """;

    private const string DeleteSql = "DELETE FROM treasure_hunts WHERE character_id = @charId;";

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlTreasureHuntStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlTreasureHuntStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<TreasureHuntRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, LoadSql, ("@charId", _database.IdValue(characterId)));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        return await reader.ReadAsync(ct).ConfigureAwait(false)
            ? new TreasureHuntRecord(
                characterId,
                (byte)reader.GetInt32(0),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetInt32(3),
                reader.GetInt32(4),
                reader.GetInt32(5))
            : null;
    }

    /// <inheritdoc/>
    public Task UpsertAsync(TreasureHuntRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        return _database.ExecuteAsync(
            UpsertSql,
            ct,
            ("@charId", _database.IdValue(record.CharacterId)),
            ("@tier", (int)record.Tier),
            ("@world", record.WorldId),
            ("@tileX", record.TileX),
            ("@tileY", record.TileY),
            ("@centreX", record.CentreX),
            ("@centreY", record.CentreY));
    }

    /// <inheritdoc/>
    public Task DeleteAsync(Guid characterId, CancellationToken ct = default) =>
        _database.ExecuteAsync(DeleteSql, ct, ("@charId", _database.IdValue(characterId)));
}
