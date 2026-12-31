// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Bounties;

/// <summary>
/// The boards that paid a claim which is not saved yet (ADR-175 D7). Only the save of the world that paid writes such a
/// board, in one commit with the record that holds the pay; <see cref="BountyBoardWriter"/> leaves it alone until then.
/// </summary>
internal sealed class BountyPaidBoards(BountyBoardMemory memory, BountyBoardWriter writer)
{
    /// <summary>
    /// Takes the boards the world of <paramref name="players"/> paid these characters from, as they are now. Call under the
    /// world lock that took their records.
    /// </summary>
    public void TakeLocked(PlayerRegistry players, List<CharacterRecord> characters, int first, List<PaidBoard> into)
    {
        lock (memory.Gate)
        {
            for (int i = first; i < characters.Count; i++)
            {
                Guid characterId = characters[i].Id;
                if (memory.TryGetLocked(characterId, out BountyBoardEntry? entry) && ReferenceEquals(entry.PaidBy, players))
                {
                    into.Add(new PaidBoard(new BountyBoardRecord(characterId, entry.Day.TakeState()), entry.Claims));
                }
            }
        }
    }

    /// <summary>Runs a commit that carries paid boards, after every earlier write of a board.</summary>
    public Task InTurnAsync(Func<CancellationToken, Task> commit, CancellationToken ct) => writer.InTurnAsync(commit, ct);

    /// <summary>The boards are saved with their pay. One that has paid again since it was taken stays.</summary>
    public void Saved(List<PaidBoard> boards)
    {
        lock (memory.Gate)
        {
            for (int i = 0; i < boards.Count; i++)
            {
                Guid characterId = boards[i].Row.CharacterId;
                if (memory.TryGetLocked(characterId, out BountyBoardEntry? entry))
                {
                    entry.RecordPaymentSaved(boards[i].Claims);
                    memory.DropIfSavedLocked(characterId);
                }
            }
        }
    }
}
