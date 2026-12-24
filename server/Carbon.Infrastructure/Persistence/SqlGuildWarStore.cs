// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;

namespace Carbon.Infrastructure.Persistence;

/// <summary>Guild war results and renown in SQL (ADR-097 D9, table <c>guild_war_results</c>, migration <c>0038_guild_war</c>).</summary>
public abstract class SqlGuildWarStore : IGuildWarStore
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

    /// <inheritdoc/>
    public async Task<IReadOnlyList<GuildWarResultRecord>> LoadResultsSinceAsync(long sinceUnixMs, CancellationToken ct = default)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = Command(conn, null, LoadSql, ("@since", sinceUnixMs));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        List<GuildWarResultRecord> results = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(new GuildWarResultRecord(
                Id(reader, 0),
                Id(reader, 1),
                Id(reader, 2),
                Convert.ToInt64(reader.GetValue(3), CultureInfo.InvariantCulture),
                Number(reader, 4),
                Number(reader, 5),
                Number(reader, 6),
                Number(reader, 7)));
        }

        return results;
    }

    /// <inheritdoc/>
    public async Task SaveResultAsync(GuildWarResultRecord result, CancellationToken ct = default)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        await ExecuteAsync(
            conn,
            tx,
            InsertSql,
            ct,
            ("@war", this.IdValue(result.WarId)),
            ("@first", this.IdValue(result.FirstGuildId)),
            ("@second", this.IdValue(result.SecondGuildId)),
            ("@ended", result.EndedUnixMs),
            ("@firstScore", result.FirstScore),
            ("@secondScore", result.SecondScore),
            ("@firstRenown", result.FirstRenown),
            ("@secondRenown", result.SecondRenown)).ConfigureAwait(false);
        await ExecuteAsync(conn, tx, RenownSql, ct, ("@renown", result.FirstRenown), ("@guild", this.IdValue(result.FirstGuildId))).ConfigureAwait(false);
        await ExecuteAsync(conn, tx, RenownSql, ct, ("@renown", result.SecondRenown), ("@guild", this.IdValue(result.SecondGuildId))).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Opens a connection.</summary>
    protected abstract Task<DbConnection> OpenAsync(CancellationToken ct);

    /// <summary>Gets the parameter value of an id column.</summary>
    protected abstract object IdValue(Guid id);

    private static Guid Id(DbDataReader reader, int ordinal)
    {
        object value = reader.GetValue(ordinal);
        return value is Guid id ? id : Guid.Parse((string)value, CultureInfo.InvariantCulture);
    }

    private static int Number(DbDataReader reader, int ordinal) => Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static DbCommand Command(DbConnection conn, DbTransaction? tx, string sql, params (string Name, object Value)[] parameters)
    {
        DbCommand cmd = conn.CreateCommand();
#pragma warning disable CA2100 // SQL is a compile-time constant; values are parameters.
        cmd.CommandText = sql;
#pragma warning restore CA2100
        cmd.Transaction = tx;
        for (int i = 0; i < parameters.Length; i++)
        {
            DbParameter p = cmd.CreateParameter();
            p.ParameterName = parameters[i].Name;
            p.Value = parameters[i].Value;
            _ = cmd.Parameters.Add(p);
        }

        return cmd;
    }

    private static async Task ExecuteAsync(DbConnection conn, DbTransaction tx, string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbCommand cmd = Command(conn, tx, sql, parameters);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
