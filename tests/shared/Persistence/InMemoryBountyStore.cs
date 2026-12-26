// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Economy.Bounties;

namespace Carbon.Testing.Persistence;

/// <summary>In-memory <see cref="IBountyStore"/> of the tests.</summary>
public sealed class InMemoryBountyStore : IBountyStore
{
    private readonly Dictionary<Guid, BountyBoardState> _boards = new();
    private readonly Lock _gate = new();

    /// <summary>Gets or sets whether every write of progress fails, as with a database that is down.</summary>
    public bool Down { get; set; }

    /// <inheritdoc/>
    public Task<BountyBoardState?> LoadBoardAsync(Guid characterId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult<BountyBoardState?>(_boards.TryGetValue(characterId, out BountyBoardState board) ? board : null);
        }
    }

    /// <inheritdoc/>
    public Task SaveBoardsAsync(IReadOnlyList<BountyBoardRecord> boards, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(boards);
        if (this.Down)
        {
            return Task.FromException(new IOException("the store is down"));
        }

        lock (_gate)
        {
            for (int i = 0; i < boards.Count; i++)
            {
                _boards[boards[i].CharacterId] = boards[i].Board;
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task ForgetBoardsWithoutContractAsync(CancellationToken ct = default)
    {
        lock (_gate)
        {
            List<Guid> empty = [];
            foreach (KeyValuePair<Guid, BountyBoardState> board in _boards)
            {
                if (board.Value.Held is null)
                {
                    empty.Add(board.Key);
                }
            }

            for (int i = 0; i < empty.Count; i++)
            {
                _ = _boards.Remove(empty[i]);
            }
        }

        return Task.CompletedTask;
    }
}
