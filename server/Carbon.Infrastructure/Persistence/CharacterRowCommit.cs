// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence.Caching;
using Carbon.Infrastructure.Persistence.Sql;

namespace Carbon.Infrastructure.Persistence;

/// <summary>
/// The character rows one commit writes itself, together with its own tables (ADR-085, ADR-086). The commit ends through
/// <see cref="CommitAsync"/>; disposing then puts the records into the cache, and otherwise drops the cached ones, as
/// their stored state did not change or is not known.
/// </summary>
internal sealed class CharacterRowCommit : IDisposable
{
    private readonly SqlDatabase _database;
    private readonly CachedCharacterStore _cache;
    private readonly IReadOnlyList<CharacterRecord> _characters;
    private bool _committed;

    public CharacterRowCommit(SqlDatabase database, CachedCharacterStore cache, IReadOnlyList<CharacterRecord> characters)
    {
        _database = database;
        _cache = cache;
        _characters = characters;
    }

    /// <summary>Updates the rows; a record without a row fails the commit.</summary>
    public async Task WriteAsync(DbConnection conn, DbTransaction tx, CancellationToken ct)
    {
        if (await this.WriteExistingAsync(conn, tx, ct).ConfigureAwait(false) < _characters.Count)
        {
            throw new InvalidOperationException("A character of the commit is not saved.");
        }
    }

    /// <summary>Updates the rows that exist and answers how many those were.</summary>
    public Task<int> WriteExistingAsync(DbConnection conn, DbTransaction tx, CancellationToken ct) =>
        _database.ExecuteRowsAsync(conn, tx, CharacterColumns.UpdateSql, CharacterColumns.UpdateRows(_characters, _database), ct);

    /// <summary>Commits the transaction the rows were written in.</summary>
    public async Task CommitAsync(DbTransaction tx, CancellationToken ct)
    {
        await tx.CommitAsync(ct).ConfigureAwait(false);
        _committed = true;
    }

    public void Dispose()
    {
        if (_committed)
        {
            _cache.Publish(_characters);
            return;
        }

        for (int i = 0; i < _characters.Count; i++)
        {
            _cache.Evict(_characters[i]);
        }
    }
}
