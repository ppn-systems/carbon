// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Per-character daily bounty progress in SQL (table <c>character_bounties</c>, ADR-077).</summary>
public sealed class SqlBountyStore : IBountyStore
{
    private const string LoadSql = """
        SELECT day_number, slot_index, state, progress
        FROM character_bounties
        WHERE character_id = @charId AND day_number = COALESCE(
            (SELECT MAX(day_number) FROM character_bounties WHERE character_id = @charId AND state IN (@held1, @held2)),
            @day)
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
        WHERE day_number < @minDay AND NOT EXISTS (
            SELECT 1 FROM character_bounties AS held
            WHERE held.character_id = character_bounties.character_id
                AND held.day_number = character_bounties.day_number
                AND held.state IN (@held1, @held2));
        """;

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlBountyStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlBountyStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<BountyProgressRecord>> LoadBoardAsync(
        Guid characterId,
        int today,
        CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(
            conn,
            null,
            LoadSql,
            ("@charId", _database.IdValue(characterId)),
            ("@day", today),
            ("@held1", (short)BountyProgressRecord.HoldingStates[0]),
            ("@held2", (short)BountyProgressRecord.HoldingStates[1]));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        List<BountyProgressRecord> rows = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            int dayNumber = reader.GetInt32(0);
            byte slotIndex = (byte)reader.GetInt16(1);
            BountySlotState state = (BountySlotState)reader.GetInt16(2);
            ushort progress = (ushort)Math.Clamp(reader.GetInt32(3), 0, ushort.MaxValue);
            rows.Add(new BountyProgressRecord(characterId, dayNumber, slotIndex, state, progress));
        }

        return rows;
    }

    /// <inheritdoc/>
    public Task UpsertAsync(BountyProgressRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        return _database.ExecuteAsync(
            UpsertSql,
            ct,
            ("@charId", _database.IdValue(record.CharacterId)),
            ("@day", record.DayNumber),
            ("@slot", (short)record.SlotIndex),
            ("@state", (short)record.State),
            ("@progress", (int)record.Progress),
            ("@updated", _database.TimeValue(DateTimeOffset.UtcNow)));
    }

    /// <inheritdoc/>
    public Task DeleteBeforeDayAsync(int minDayNumber, CancellationToken ct = default) =>
        _database.ExecuteAsync(
            DeleteBeforeSql,
            ct,
            ("@minDay", minDayNumber),
            ("@held1", (short)BountyProgressRecord.HoldingStates[0]),
            ("@held2", (short)BountyProgressRecord.HoldingStates[1]));
}
