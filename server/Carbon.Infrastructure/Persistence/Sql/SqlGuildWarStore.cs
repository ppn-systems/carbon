// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Guild war results and renown in SQL (ADR-097 D9, table <c>guild_war_results</c>).</summary>
public sealed class SqlGuildWarStore : IGuildWarStore
{
    private const string LoadSql = """
        SELECT war_id, first_guild_id, second_guild_id, ended_at_ms, first_score, second_score, first_renown, second_renown
        FROM guild_war_results
        WHERE ended_at_ms >= @since
        ORDER BY ended_at_ms;
        """;

    private const string InsertSql = """
        INSERT INTO guild_war_results (war_id, first_guild_id, second_guild_id, ended_at_ms, first_score, second_score, first_renown, second_renown)
        VALUES (@war, @first, @second, @ended, @firstScore, @secondScore, @firstRenown, @secondRenown);
        """;

    private const string RenownSql = "UPDATE guilds SET renown = renown + @renown WHERE guild_id = @guild;";

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlGuildWarStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlGuildWarStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<GuildWarResultRecord>> LoadResultsSinceAsync(long sinceUnixMs, CancellationToken ct = default) =>
        await _database.RowsAsync(
            LoadSql,
            static reader => new GuildWarResultRecord(
                reader.ReadId(0),
                reader.ReadId(1),
                reader.ReadId(2),
                reader.Number(3),
                (int)reader.Number(4),
                (int)reader.Number(5),
                (int)reader.Number(6),
                (int)reader.Number(7)),
            ct,
            ("@since", sinceUnixMs)).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task SaveResultAsync(GuildWarResultRecord result, CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(
            conn,
            tx,
            InsertSql,
            ct,
            ("@war", _database.IdValue(result.WarId)),
            ("@first", _database.IdValue(result.FirstGuildId)),
            ("@second", _database.IdValue(result.SecondGuildId)),
            ("@ended", result.EndedUnixMs),
            ("@firstScore", result.FirstScore),
            ("@secondScore", result.SecondScore),
            ("@firstRenown", result.FirstRenown),
            ("@secondRenown", result.SecondRenown)).ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, RenownSql, ct, ("@renown", result.FirstRenown), ("@guild", _database.IdValue(result.FirstGuildId))).ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, RenownSql, ct, ("@renown", result.SecondRenown), ("@guild", _database.IdValue(result.SecondGuildId))).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }
}
