// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Testing.Persistence;

/// <summary>
/// The rows store of a test world. It hands each kind of row to the store given for it and keeps none of a kind without
/// one. Nothing here is a transaction: a test of what is written together uses a database.
/// </summary>
public sealed class InMemoryWorldRowsStore(
    ICharacterStore? characters = null, IChunkDeltaStore? chunks = null, IBountyStore? boards = null) : IWorldRowsStore
{
    public async Task CommitAsync(WorldRowsCommit commit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(commit);
        if (chunks is not null && commit.Chunks.Count > 0)
        {
            await chunks.SaveBatchAsync(commit.Chunks, ct).ConfigureAwait(false);
        }

        if (characters is not null && commit.Characters.Count > 0)
        {
            await characters.SaveBatchAsync(commit.Characters, ct).ConfigureAwait(false);
        }

        if (boards is not null && commit.Boards.Count > 0)
        {
            await boards.SaveBoardsAsync(commit.Boards, ct).ConfigureAwait(false);
        }
    }
}
