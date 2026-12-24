// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of per-character daily bounty progress (<c>character_bounties</c>, ADR-077).</summary>
public sealed class SqliteBountyStore : IBountyStore
{
    private const string LoadSql = """
        SELECT slot_index, state, progress
        FROM character_bounties
        WHERE character_id = @charId AND day_number = @day
        ORDER BY slot_index;
        """;

    private const string UpsertSql = """
        INSERT INTO character_bounties (character_id, day_number, slot_index, state, progress, updated_at_utc)
        VALUES (@charId, @day, @slot, @state, @progress, @updated)
        ON CONFLICT (character_id, day_number, slot_index)
        DO UPDATE SET
            state = excluded.state,
            progress = excluded.progress,
            updated_at_utc = excluded.updated_at_utc;
        """;

    private const string DeleteBeforeSql = """
        DELETE FROM character_bounties
        WHERE day_number < @minDay;
        """;

    private readonly SqliteConnectionFactory _factory;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="SqliteBountyStore"/> class.</summary>
    /// <param name="factory">SQLite connection factory.</param>
    /// <param name="time">Optional time provider for <c>updated_at_utc</c>.</param>
    public SqliteBountyStore(SqliteConnectionFactory factory, TimeProvider? time = null)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<BountyProgressRecord>> LoadByCharacterDayAsync(
        Guid characterId,
        int dayNumber,
        CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(LoadSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@charId", characterId.ToString("D"));
        _ = cmd.Parameters.AddWithValue("@day", dayNumber);

        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        List<BountyProgressRecord> rows = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            byte slotIndex = (byte)reader.GetInt32(0);
            BountySlotState state = (BountySlotState)reader.GetInt32(1);
            ushort progress = (ushort)Math.Clamp(reader.GetInt32(2), 0, ushort.MaxValue);
            rows.Add(new BountyProgressRecord(characterId, dayNumber, slotIndex, state, progress));
        }

        return rows;
    }

    /// <inheritdoc/>
    public async Task UpsertAsync(BountyProgressRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(UpsertSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@charId", record.CharacterId.ToString("D"));
        _ = cmd.Parameters.AddWithValue("@day", record.DayNumber);
        _ = cmd.Parameters.AddWithValue("@slot", (int)record.SlotIndex);
        _ = cmd.Parameters.AddWithValue("@state", (int)record.State);
        _ = cmd.Parameters.AddWithValue("@progress", (int)record.Progress);
        _ = cmd.Parameters.AddWithValue("@updated", _time.GetUtcNow().ToUnixTimeMilliseconds());
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task DeleteBeforeDayAsync(int minDayNumber, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(DeleteBeforeSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@minDay", minDayNumber);
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
