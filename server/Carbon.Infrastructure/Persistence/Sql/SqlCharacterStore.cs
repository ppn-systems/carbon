// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Characters in SQL (table <c>characters</c>).</summary>
public sealed class SqlCharacterStore : ICharacterStore
{
    private const string ExistsByNameSql = """
        SELECT 1
        FROM characters
        WHERE LOWER(name) = LOWER(@name)
        LIMIT 1;
        """;

    private static readonly string s_listSql =
        $"SELECT {CharacterColumns.SelectList} FROM characters WHERE account_id = @account_id ORDER BY name ASC;";

    private static readonly string s_findSql = $"SELECT {CharacterColumns.SelectList} FROM characters WHERE id = @id LIMIT 1;";

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlCharacterStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlCharacterStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public Task<IReadOnlyList<CharacterRecord>> ListByAccountAsync(Guid accountId, CancellationToken ct = default) =>
        this.ReadAsync(s_listSql, ct, ("@account_id", _database.IdValue(accountId)));

    /// <inheritdoc/>
    public async Task<CharacterRecord?> FindByIdAsync(Guid characterId, CancellationToken ct = default)
    {
        IReadOnlyList<CharacterRecord> rows = await this.ReadAsync(s_findSql, ct, ("@id", _database.IdValue(characterId))).ConfigureAwait(false);
        return rows.Count == 0 ? null : rows[0];
    }

    /// <inheritdoc/>
    public async Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, ExistsByNameSql, ("@name", name));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        return await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false) is not null and not DBNull;
    }

    /// <inheritdoc/>
    public async Task<bool> TryCreateAsync(CharacterRecord character, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(character);
        return await _database.ExecuteAsync(CharacterColumns.InsertSql, ct, CharacterColumns.InsertRow(character, _database))
            .ConfigureAwait(false) == 1;
    }

    /// <inheritdoc/>
    public async Task SaveBatchAsync(IReadOnlyList<CharacterRecord> characters, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(characters);
        if (characters.Count == 0)
        {
            return;
        }

        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        _ = await _database.ExecuteRowsAsync(
            conn, tx, CharacterColumns.UpdateSql, CharacterColumns.UpdateRows(characters, _database), ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<CharacterRecord>> ReadAsync(
        string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, sql, parameters);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);

        List<CharacterRecord> results = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(CharacterColumns.Read(reader, _database));
        }

        return results;
    }
}
