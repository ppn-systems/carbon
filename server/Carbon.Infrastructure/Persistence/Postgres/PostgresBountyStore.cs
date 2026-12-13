// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items;
using Npgsql;
using NpgsqlTypes;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of per-character daily bounty progress (<c>character_bounties</c>, ADR-077).</summary>
public sealed class PostgresBountyStore : IBountyStore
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
            state = EXCLUDED.state,
            progress = EXCLUDED.progress,
            updated_at_utc = EXCLUDED.updated_at_utc;
        """;

    private const string DeleteBeforeSql = """
        DELETE FROM character_bounties
        WHERE day_number < @minDay;
        """;

    private readonly NpgsqlDataSource _dataSource;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="PostgresBountyStore"/> class.</summary>
    /// <param name="dataSource">Npgsql data source.</param>
    /// <param name="time">Optional time provider for <c>updated_at_utc</c>.</param>
    public PostgresBountyStore(NpgsqlDataSource dataSource, TimeProvider? time = null)
    {
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<BountyProgressRecord>> LoadByCharacterDayAsync(
        Guid characterId,
        int dayNumber,
        CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        NpgsqlCommand cmd = new(LoadSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("charId", NpgsqlDbType.Uuid) { Value = characterId });
        _ = cmd.Parameters.Add(new NpgsqlParameter("day", NpgsqlDbType.Integer) { Value = dayNumber });

        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        List<BountyProgressRecord> rows = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            byte slotIndex = (byte)reader.GetInt16(0);
            BountySlotState state = (BountySlotState)reader.GetInt16(1);
            ushort progress = (ushort)Math.Clamp(reader.GetInt32(2), 0, ushort.MaxValue);
            rows.Add(new BountyProgressRecord(characterId, dayNumber, slotIndex, state, progress));
        }

        return rows;
    }

    /// <inheritdoc/>
    public async Task UpsertAsync(BountyProgressRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        NpgsqlCommand cmd = new(UpsertSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("charId", NpgsqlDbType.Uuid) { Value = record.CharacterId });
        _ = cmd.Parameters.Add(new NpgsqlParameter("day", NpgsqlDbType.Integer) { Value = record.DayNumber });
        _ = cmd.Parameters.Add(new NpgsqlParameter("slot", NpgsqlDbType.Smallint) { Value = (short)record.SlotIndex });
        _ = cmd.Parameters.Add(new NpgsqlParameter("state", NpgsqlDbType.Smallint) { Value = (short)record.State });
        _ = cmd.Parameters.Add(new NpgsqlParameter("progress", NpgsqlDbType.Integer) { Value = (int)record.Progress });
        _ = cmd.Parameters.Add(new NpgsqlParameter("updated", NpgsqlDbType.TimestampTz) { Value = _time.GetUtcNow() });
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task DeleteBeforeDayAsync(int minDayNumber, CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        NpgsqlCommand cmd = new(DeleteBeforeSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("minDay", NpgsqlDbType.Integer) { Value = minDayNumber });
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
