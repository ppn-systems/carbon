// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items;
using Carbon.Economy.Bounties;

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
        INSERT INTO character_bounties (character_id, day_number, slot_index, state, progress)
        VALUES (@charId, @day, @slot, @state, @progress)
        ON CONFLICT (character_id, day_number, slot_index)
        DO UPDATE SET
            state = excluded.state,
            progress = excluded.progress;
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
        return await _database.RowsAsync(
            LoadSql,
            reader => new BountyProgressRecord(
                characterId,
                (int)reader.Number(0),
                (byte)reader.Number(1),
                (BountySlotState)reader.Number(2),
                (ushort)Math.Clamp(reader.Number(3), 0, ushort.MaxValue)),
            ct,
            ("@charId", _database.IdValue(characterId)),
            ("@day", today),
            ("@held1", (int)BountySlotStates.Holding[0]),
            ("@held2", (int)BountySlotStates.Holding[1])).ConfigureAwait(false);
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
            ("@slot", (int)record.SlotIndex),
            ("@state", (int)record.State),
            ("@progress", (int)record.Progress));
    }

    /// <inheritdoc/>
    public Task DeleteBeforeDayAsync(int minDayNumber, CancellationToken ct = default) =>
        _database.ExecuteAsync(
            DeleteBeforeSql,
            ct,
            ("@minDay", minDayNumber),
            ("@held1", (int)BountySlotStates.Holding[0]),
            ("@held2", (int)BountySlotStates.Holding[1]));
}
