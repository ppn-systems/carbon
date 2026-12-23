// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>Sqlite store of running treasure hunts (<c>treasure_hunts</c>, ADR-088).</summary>
public sealed class SqliteTreasureHuntStore : ITreasureHuntStore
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

    private readonly SqliteConnectionFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="SqliteTreasureHuntStore"/> class.</summary>
    public SqliteTreasureHuntStore(SqliteConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    public async Task<TreasureHuntRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(LoadSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@charId", characterId.ToString("D"));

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
    public async Task UpsertAsync(TreasureHuntRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(UpsertSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@charId", record.CharacterId.ToString("D"));
        _ = cmd.Parameters.AddWithValue("@tier", (int)record.Tier);
        _ = cmd.Parameters.AddWithValue("@world", record.WorldId);
        _ = cmd.Parameters.AddWithValue("@tileX", record.TileX);
        _ = cmd.Parameters.AddWithValue("@tileY", record.TileY);
        _ = cmd.Parameters.AddWithValue("@centreX", record.CentreX);
        _ = cmd.Parameters.AddWithValue("@centreY", record.CentreY);
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(Guid characterId, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(DeleteSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@charId", characterId.ToString("D"));
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
