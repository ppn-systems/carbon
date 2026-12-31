// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Persistence.World;
using Carbon.Application.Data.Stores.World;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Farming;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Persistence;

/// <summary>
/// Commits the rows of one world's save that belong together, with the bounty boards that paid a character among them
/// (ADR-175 D7): the pay is never saved without its board, nor the board without the pay.
/// </summary>
internal sealed class WorldRowsSaver(
    WorldRowsStore store, CharacterWriteLedger writes, string worldId, BountyPaidBoards? paid, PlayerRegistry players)
{
    /// <summary>
    /// Takes the paid boards of the characters from <paramref name="first"/> on. Call under the world lock that took their
    /// records.
    /// </summary>
    public void TakeBoardsLocked(List<CharacterRecord> characters, int first, List<PaidBoard> into) =>
        paid?.TakeLocked(players, characters, first, into);

    public Task SaveAsync(
        FarmPlotBatch? farm, List<ChunkDeltaRecord> chunks, List<CharacterRecord> characters, List<PaidBoard> boards, CancellationToken ct)
    {
        // A record that was held back since its board was taken keeps the board back with it.
        _ = boards.RemoveAll(b => !characters.Exists(c => c.Id == b.Row.CharacterId));
        return boards.Count == 0
            ? this.CommitAsync(farm, chunks, characters, boards, ct)
            : paid!.InTurnAsync(token => this.CommitAsync(farm, chunks, characters, boards, token), ct);
    }

    private async Task CommitAsync(
        FarmPlotBatch? farm, List<ChunkDeltaRecord> chunks, List<CharacterRecord> characters, List<PaidBoard> boards, CancellationToken ct)
    {
        List<PaidBoard> written = [];
        await writes.WriteAsync(
            characters,
            current =>
            {
                written = boards.FindAll(b => current.Exists(c => c.Id == b.Row.CharacterId));
                return store.CommitAsync(
                    new WorldRowsCommit(
                        worldId, farm?.Plots ?? [], farm?.Removed ?? [], chunks, current, written.ConvertAll(b => b.Row)),
                    ct);
            },
            ct).ConfigureAwait(false);
        paid?.Saved(written);
    }
}
