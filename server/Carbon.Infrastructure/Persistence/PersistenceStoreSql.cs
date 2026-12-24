// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence;
using Nalix.Abstractions.Primitives;

namespace Carbon.Infrastructure.Persistence;

/// <summary>
/// Shared SQL statements and <see cref="DbDataReader"/> row mappers used across SQLite and PostgreSQL stores.
/// </summary>
internal static class PersistenceStoreSql
{
    internal const string AccountFindSql = """
        SELECT id, username, normalized_username, password_hash, password_salt, created_at_utc, is_banned, role_id
        FROM accounts
        WHERE normalized_username = @norm
        LIMIT 1;
        """;

    internal const string AccountFindByIdSql = """
        SELECT id, username, normalized_username, password_hash, password_salt, created_at_utc, is_banned, role_id
        FROM accounts
        WHERE id = @id
        LIMIT 1;
        """;

    internal const string AccountInsertSql = """
        INSERT INTO accounts (id, username, normalized_username, password_hash, password_salt, created_at_utc, is_banned, role_id)
        VALUES (@id, @name, @norm, @hash, @salt, @created, @banned, @role)
        ON CONFLICT (normalized_username) DO NOTHING;
        """;

    internal const string AccountSetBannedSql = "UPDATE accounts SET is_banned = @banned WHERE id = @id;";

    internal const string AccountSetRoleSql = "UPDATE accounts SET role_id = @role WHERE id = @id;";

    internal const string AccountSetPasswordSql =
        "UPDATE accounts SET password_hash = @hash, password_salt = @salt WHERE id = @id AND password_salt = @expected;";

    internal const string ChunkDeltaLoadAllSql = """
        SELECT chunk_x, chunk_y, revision, generator_version, payload, updated_at_utc, world_id
        FROM world_chunk_deltas;
        """;

    internal const string ChunkDeltaUpsertSql = """
        INSERT INTO world_chunk_deltas (world_id, chunk_x, chunk_y, revision, generator_version, payload, updated_at_utc)
        VALUES (@world_id, @cx, @cy, @rev, @ver, @payload, @updated)
        ON CONFLICT (world_id, chunk_x, chunk_y) DO UPDATE
        SET revision = excluded.revision,
            generator_version = excluded.generator_version,
            payload = excluded.payload,
            updated_at_utc = excluded.updated_at_utc;
        """;

    internal const string ChatModerationLoadSql = """
        SELECT blocked_names, muted_until_utc, mute_level
        FROM chat_moderation
        WHERE character_id = @id
        LIMIT 1;
        """;

    internal const string ChatModerationUpsertSql = """
        INSERT INTO chat_moderation (character_id, blocked_names, muted_until_utc, mute_level, updated_at_utc)
        VALUES (@id, @blocked, @muted, @level, @updated)
        ON CONFLICT (character_id) DO UPDATE
        SET blocked_names = excluded.blocked_names,
            muted_until_utc = excluded.muted_until_utc,
            mute_level = excluded.mute_level,
            updated_at_utc = excluded.updated_at_utc;
        """;

    internal const string TraderStockLoadAllSql = "SELECT trader_key, epoch, sold FROM trader_stock;";

    internal const string TraderStockUpsertSql = """
        INSERT INTO trader_stock (trader_key, epoch, sold, updated_at_utc)
        VALUES (@key, @epoch, @sold, @updated)
        ON CONFLICT (trader_key) DO UPDATE
        SET epoch = excluded.epoch, sold = excluded.sold, updated_at_utc = excluded.updated_at_utc;
        """;

    internal const string BuildPermissionLoadAllSql = "SELECT owner_id, guest_id FROM build_permissions;";

    internal const string BuildPermissionGrantSql = """
        INSERT INTO build_permissions (owner_id, guest_id, updated_at_utc)
        VALUES (@owner, @guest, @updated)
        ON CONFLICT (owner_id, guest_id) DO UPDATE
        SET updated_at_utc = excluded.updated_at_utc;
        """;

    internal const string BuildPermissionRevokeSql = "DELETE FROM build_permissions WHERE owner_id = @owner AND guest_id = @guest;";

    internal const string GameplaySecretInsertIfAbsentSql = """
        INSERT INTO gameplay_secret (id, secret, created_at_utc)
        VALUES (1, @secret, @created)
        ON CONFLICT (id) DO NOTHING;
        """;

    internal const string GameplaySecretSelectSql = "SELECT secret FROM gameplay_secret WHERE id = 1;";

    internal const string WorldSettingsInsertIfAbsentSql = """
        INSERT INTO world_settings (id, seed, frequency, tile_size, created_at_utc)
        VALUES (1, @seed, @frequency, @tile, @created)
        ON CONFLICT (id) DO NOTHING;
        """;

    internal const string WorldSettingsSelectSql = "SELECT seed, frequency, tile_size FROM world_settings WHERE id = 1;";

    internal const string RememberTokenFindSql = """
        SELECT account_id, expires_at_utc FROM remember_tokens WHERE token_hash = @hash LIMIT 1;
        """;

    internal const string RememberTokenDeleteSql = "DELETE FROM remember_tokens WHERE token_hash = @hash;";

    internal const string RememberTokenRevokeAccountSql = "DELETE FROM remember_tokens WHERE account_id = @account;";

    internal static async Task<AccountRecord?> ReadAccountAsync(DbCommand cmd, bool isSqlite, CancellationToken ct)
    {
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return null;
        }

        Guid id = isSqlite ? Guid.Parse(reader.GetString(0)) : reader.GetGuid(0);
        Bytes32 hash = PasswordHashColumn.Read(await reader.GetFieldValueAsync<byte[]>(3, ct).ConfigureAwait(false));
        byte[] salt = await reader.GetFieldValueAsync<byte[]>(4, ct).ConfigureAwait(false);
        DateTimeOffset created = isSqlite
            ? DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(5))
            : await reader.GetFieldValueAsync<DateTimeOffset>(5, ct).ConfigureAwait(false);
        bool isBanned = isSqlite ? reader.GetInt64(6) != 0 : reader.GetBoolean(6);
        string roleId = await reader.IsDBNullAsync(7, ct).ConfigureAwait(false) ? "player" : reader.GetString(7);

        return new AccountRecord(
            id,
            reader.GetString(1),
            reader.GetString(2),
            hash,
            salt,
            created,
            isBanned,
            roleId);
    }

    internal static async Task<IReadOnlyList<ChunkDeltaRecord>> ReadChunkDeltasAsync(DbCommand cmd, bool isSqlite, CancellationToken ct)
    {
        List<ChunkDeltaRecord> results = [];
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            byte[] payload = await reader.GetFieldValueAsync<byte[]>(4, ct).ConfigureAwait(false);
            DateTimeOffset updated = isSqlite
                ? DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(5))
                : await reader.GetFieldValueAsync<DateTimeOffset>(5, ct).ConfigureAwait(false);
            results.Add(new ChunkDeltaRecord(
                reader.GetInt32(0),
                reader.GetInt32(1),
                (uint)reader.GetInt64(2),
                (ushort)reader.GetInt32(3),
                payload,
                updated,
                reader.GetString(6)));
        }

        return results;
    }

    internal static async Task<IReadOnlyList<TraderStockRecord>> ReadTraderStocksAsync(DbCommand cmd, CancellationToken ct)
    {
        List<TraderStockRecord> results = [];
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            byte[] sold = await reader.GetFieldValueAsync<byte[]>(2, ct).ConfigureAwait(false);
            results.Add(new TraderStockRecord(reader.GetInt64(0), reader.GetInt64(1), sold));
        }

        return results;
    }

    internal static async Task<IReadOnlyList<(ulong OwnerId, ulong GuestId)>> ReadBuildPermissionsAsync(DbCommand cmd, CancellationToken ct)
    {
        List<(ulong OwnerId, ulong GuestId)> results = [];
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            ulong ownerId = unchecked((ulong)reader.GetInt64(0));
            ulong guestId = unchecked((ulong)reader.GetInt64(1));
            results.Add((ownerId, guestId));
        }

        return results;
    }

    internal static async Task<RememberTokenRecord?> ReadRememberTokenAsync(DbCommand cmd, Bytes32 tokenHash, bool isSqlite, CancellationToken ct)
    {
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return null;
        }

        Guid accountId = isSqlite ? Guid.Parse(reader.GetString(0)) : reader.GetGuid(0);
        DateTimeOffset expires = isSqlite
            ? DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(1))
            : await reader.GetFieldValueAsync<DateTimeOffset>(1, ct).ConfigureAwait(false);
        return new RememberTokenRecord(tokenHash, accountId, expires);
    }

    internal static async Task<byte[]> GetOrCreateGameplaySecretAsync(
        DbConnection conn,
        ReadOnlyMemory<byte> candidate,
        bool isSqlite,
        CancellationToken ct)
    {
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        DbCommand insert = conn.CreateCommand();
        await using (ConfiguredAsyncDisposable insertScope = insert.ConfigureAwait(false))
        {
            insert.Transaction = tx;
            insert.CommandText = GameplaySecretInsertIfAbsentSql;

            DbParameter secretParam = insert.CreateParameter();
            secretParam.ParameterName = "@secret";
            secretParam.Value = candidate.ToArray();
            _ = insert.Parameters.Add(secretParam);

            DbParameter createdParam = insert.CreateParameter();
            createdParam.ParameterName = "@created";
            createdParam.Value = isSqlite ? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() : DateTimeOffset.UtcNow;
            _ = insert.Parameters.Add(createdParam);

            _ = await insert.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        byte[] secret;
        DbCommand select = conn.CreateCommand();
        await using (ConfiguredAsyncDisposable selectScope = select.ConfigureAwait(false))
        {
            select.Transaction = tx;
            select.CommandText = GameplaySecretSelectSql;
            secret = await select.ExecuteScalarAsync(ct).ConfigureAwait(false) as byte[]
                ?? throw new InvalidOperationException("gameplay_secret has no row after insert.");
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
        return secret;
    }

    internal static async Task<WorldSettingsRecord> GetOrCreateWorldSettingsAsync(
        DbConnection conn,
        WorldSettingsRecord candidate,
        bool isSqlite,
        CancellationToken ct)
    {
        DbCommand insert = conn.CreateCommand();
        await using (ConfiguredAsyncDisposable insertScope = insert.ConfigureAwait(false))
        {
            insert.CommandText = WorldSettingsInsertIfAbsentSql;
            AddParameter(insert, "@seed", unchecked((long)candidate.Seed));
            AddParameter(insert, "@frequency", (double)candidate.Frequency);
            AddParameter(insert, "@tile", (double)candidate.TileSize);
            AddParameter(insert, "@created", isSqlite ? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() : DateTimeOffset.UtcNow);
            _ = await insert.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        DbCommand select = conn.CreateCommand();
        await using ConfiguredAsyncDisposable selectScope = select.ConfigureAwait(false);
        select.CommandText = WorldSettingsSelectSql;
        DbDataReader reader = await select.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        return await reader.ReadAsync(ct).ConfigureAwait(false)
            ? new WorldSettingsRecord(unchecked((ulong)reader.GetInt64(0)), (float)reader.GetDouble(1), (float)reader.GetDouble(2))
            : throw new InvalidOperationException("world_settings has no row after insert.");
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        DbParameter parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        _ = command.Parameters.Add(parameter);
    }

    /// <summary>Joins block-list names into the <c>chat_moderation.blocked_names</c> column (one name per line).</summary>
    internal static string JoinBlockedNames(IReadOnlyList<string> names) => string.Join('\n', names);

    /// <summary>Reads one <c>chat_moderation</c> row, or <see langword="null"/>.</summary>
    internal static async Task<ChatModerationRecord?> ReadChatModerationAsync(DbCommand cmd, Guid characterId, CancellationToken ct)
    {
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return null;
        }

        string blocked = reader.GetString(0);
        string[] names = blocked.Length == 0 ? [] : blocked.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        long mutedMs = reader.GetInt64(1);
        DateTimeOffset muted = mutedMs <= 0 ? DateTimeOffset.MinValue : DateTimeOffset.FromUnixTimeMilliseconds(mutedMs);
        return new ChatModerationRecord(characterId, names, muted, (byte)reader.GetInt32(2));
    }

    /// <summary>Converts a mute end to the <c>muted_until_utc</c> column (Unix ms; 0 when never muted).</summary>
    internal static long ToMutedUntilColumn(DateTimeOffset mutedUntil) =>
        mutedUntil <= DateTimeOffset.UnixEpoch ? 0L : mutedUntil.ToUnixTimeMilliseconds();
}
