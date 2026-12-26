// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Economy.Bounties;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>The daily bounty boards in SQL (table <c>bounty_boards</c>, ADR-077): one row per character.</summary>
public sealed class SqlBountyStore : IBountyStore
{
    private const string LoadSql = """
        SELECT day_number, stamp, turns_used, slot_index, target_id, required_count, progress
        FROM bounty_boards
        WHERE character_id = @charId;
        """;

    private const string SaveSql = """
        INSERT INTO bounty_boards (character_id, day_number, stamp, turns_used, slot_index, target_id, required_count, progress)
        VALUES (@charId, @day, @stamp, @turns, @slot, @target, @required, @progress)
        ON CONFLICT (character_id)
        DO UPDATE SET
            day_number = excluded.day_number,
            stamp = excluded.stamp,
            turns_used = excluded.turns_used,
            slot_index = excluded.slot_index,
            target_id = excluded.target_id,
            required_count = excluded.required_count,
            progress = excluded.progress;
        """;

    private const string ForgetSql = "DELETE FROM bounty_boards WHERE slot_index IS NULL;";

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlBountyStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlBountyStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public Task<BountyBoardState?> LoadBoardAsync(Guid characterId, CancellationToken ct = default) =>
        _database.FirstAsync(LoadSql, ReadBoard, ct, ("@charId", _database.IdValue(characterId)));

    /// <inheritdoc/>
    public async Task SaveBoardsAsync(IReadOnlyList<BountyBoardRecord> boards, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(boards);
        if (boards.Count == 0)
        {
            return;
        }

        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        await this.WriteAsync(conn, tx, boards, ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task ForgetBoardsWithoutContractAsync(CancellationToken ct = default) => _database.ExecuteAsync(ForgetSql, ct);

    /// <summary>Upserts the boards in a transaction of the caller.</summary>
    internal async Task WriteAsync(DbConnection conn, DbTransaction tx, IReadOnlyList<BountyBoardRecord> boards, CancellationToken ct)
    {
        (string Name, object Value)[][] rows = new (string, object)[boards.Count][];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = this.Parameters(boards[i]);
        }

        _ = await _database.ExecuteRowsAsync(conn, tx, SaveSql, rows, ct).ConfigureAwait(false);
    }

    private static BountyBoardState? ReadBoard(DbDataReader reader)
    {
        BountyHeldContract? held = reader.IsDBNull(3)
            ? null
            : new BountyHeldContract((byte)reader.Number(3), (ushort)reader.Number(4), (ushort)reader.Number(5), (ushort)reader.Number(6));
        return new BountyBoardState((int)reader.Number(0), (ushort)reader.Number(1), (byte)reader.Number(2), held);
    }

    private (string Name, object Value)[] Parameters(BountyBoardRecord record)
    {
        BountyBoardState board = record.Board;
        BountyHeldContract? held = board.Held;
        return
        [
            ("@charId", _database.IdValue(record.CharacterId)),
            ("@day", board.DayNumber),
            ("@stamp", (int)board.Stamp),
            ("@turns", (int)board.TurnsUsed),
            ("@slot", held is { } a ? (int)a.SlotIndex : DBNull.Value),
            ("@target", held is { } b ? (int)b.TargetId : DBNull.Value),
            ("@required", held is { } c ? (int)c.RequiredCount : DBNull.Value),
            ("@progress", held is { } d ? (int)d.Progress : DBNull.Value),
        ];
    }
}
