// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Application.Social.Guilds;

/// <summary>
/// One turn at a time per guild: vault operations (ADR-085) and membership changes that could empty or reorder a guild
/// wait for each other. A turn is taken before the social gate, never under it.
/// </summary>
internal sealed class GuildTurns : IDisposable
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _turns = new();

    /// <summary>Waits for the guild's turn; releasing what is returned ends it.</summary>
    public async Task<SemaphoreSlim> TakeAsync(Guid guildId)
    {
        SemaphoreSlim turn = _turns.GetOrAdd(guildId, static _ => new SemaphoreSlim(1, 1));
        await turn.WaitAsync().ConfigureAwait(false);
        return turn;
    }

    public void Dispose()
    {
        foreach (SemaphoreSlim turn in _turns.Values)
        {
            turn.Dispose();
        }
    }
}
