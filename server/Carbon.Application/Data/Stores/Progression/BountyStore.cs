// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Data.Tables.Progression;
using Carbon.Economy.Bounties;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.Progression;

/// <summary>Daily bounty boards over <c>Nalix.Database</c> (table <c>bounty_boards</c>, ADR-077, ADR-167 D5).</summary>
public sealed class BountyStore
{
    private readonly CarbonDatabase _database;

    internal BountyStore(CarbonDatabase database) => _database = database;

    internal CarbonDatabase Database => _database;

    /// <summary>Loads the bounty board state for <paramref name="characterId"/>.</summary>
    public Task<BountyBoardState?> LoadBoardAsync(Guid characterId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return _database.ReadAsync(characterId, static (snap, id) =>
        {
            if (!snap.TryFindByKey<Guid, BountyBoard>(id, out BountyBoard row))
            {
                return (BountyBoardState?)null;
            }

            BountyHeldContract? held = row.SlotIndex is { } slot &&
                                       row.TargetId is { } target &&
                                       row.RequiredCount is { } req &&
                                       row.Progress is { } prog
                ? new BountyHeldContract(slot, target, req, prog)
                : null;
            return new BountyBoardState(row.DayNumber, row.Stamp, row.TurnsUsed, held);
        }, ct);
    }

    /// <summary>Upserts a batch of bounty boards in one transaction.</summary>
    public Task SaveBoardsAsync(List<BountyBoardRecord> boards, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(boards);
        if (boards.Count == 0)
        {
            return Task.CompletedTask;
        }

        return _database.WriteAsync("bounty_boards", "UPSERT", boards, WriteBatch, ct);
    }

    /// <summary>Removes stored boards that hold no active contract.</summary>
    public Task ForgetBoardsWithoutContractAsync(CancellationToken ct = default) =>
        _database.WriteAsync("bounty_boards", "DELETE", static tx =>
            _ = tx.Table<Guid, BountyBoard>().ExecuteDelete(static (in row) => !row.SlotIndex.HasValue), ct);

    internal static void WriteBatch(DatabaseTransaction tx, IReadOnlyList<BountyBoardRecord> boards)
    {
        TableSet<Guid, BountyBoard> table = tx.Table<Guid, BountyBoard>();
        for (int i = 0; i < boards.Count; i++)
        {
            BountyBoardRecord r = boards[i];
            BountyBoardState b = r.Board;
            BountyHeldContract? held = b.Held;
            table.Upsert(new BountyBoard
            {
                CharacterId = r.CharacterId,
                DayNumber = b.DayNumber,
                Stamp = b.Stamp,
                TurnsUsed = b.TurnsUsed,
                SlotIndex = held?.SlotIndex,
                TargetId = held?.TargetId,
                RequiredCount = held?.RequiredCount,
                Progress = held?.Progress,
            });
        }
    }
}
