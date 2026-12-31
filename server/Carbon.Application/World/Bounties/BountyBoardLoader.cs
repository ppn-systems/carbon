// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.Data.Stores.Progression;
using Carbon.Economy.Bounties;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Bounties;

/// <summary>Brings a character's board into memory, off the tick and once however many ask.</summary>
internal sealed class BountyBoardLoader(BountyBoardMemory memory, BountyStore store, IBountyDealer dealer)
{
    private readonly ConcurrentDictionary<Guid, Task> _pending = new();

    /// <summary>Starts loading the board of a character, unless it is here or on its way.</summary>
    public void LoadInBackground(Guid characterId, int today, ILogger logger)
    {
        lock (memory.Gate)
        {
            BountyBoardEntry entry = memory.GetOrCreateLocked(characterId);
            if (entry.IsHydrating || entry.Day.IsLoaded)
            {
                return;
            }

            // Marked before the read starts, so that no kill or request takes the board for a loaded one.
            entry.IsHydrating = true;
        }

        _pending[characterId] = this.InBackgroundAsync(characterId, today, logger);
    }

    /// <summary>Awaits the loads that entering players started.</summary>
    public async Task WaitForPendingAsync()
    {
        foreach (KeyValuePair<Guid, Task> pending in _pending)
        {
            await pending.Value.ConfigureAwait(false);
        }
    }

    /// <summary>Loads the day of a character if it is not here, and starts the day it should stand on.</summary>
    public async Task EnsureAsync(Guid characterId, int today, CancellationToken ct)
    {
        lock (memory.Gate)
        {
            if (memory.TryGetLocked(characterId, out BountyBoardEntry? loaded) && !loaded.IsHydrating && loaded.Day.IsLoaded)
            {
                _ = loaded.Day.MoveTo(characterId, today, dealer);
                return;
            }
        }

        SemaphoreSlim sem = memory.LoadTurnOf(characterId);
        await sem.WaitAsync(ct).ConfigureAwait(false);
        bool filled = false;
        try
        {
            lock (memory.Gate)
            {
                BountyBoardEntry entry = memory.GetOrCreateLocked(characterId);
                if (!entry.IsHydrating && entry.Day.IsLoaded)
                {
                    filled = true;
                    return;
                }

                entry.IsHydrating = true;
            }

            BountyBoardState? stored = await store.LoadBoardAsync(characterId, ct).ConfigureAwait(false);
            lock (memory.Gate)
            {
                BountyBoardEntry entry = memory.GetOrCreateLocked(characterId);
                entry.Day.Load(characterId, stored, today, dealer);
                entry.IsHydrating = false;
                filled = true;

                // The character may have left while the board was read.
                memory.DropIfSavedLocked(characterId);
            }
        }
        finally
        {
            // A load that failed or was cancelled must not leave the entry loading: no kill would count in any world.
            if (!filled)
            {
                lock (memory.Gate)
                {
                    if (memory.TryGetLocked(characterId, out BountyBoardEntry? unfilled))
                    {
                        unfilled.IsHydrating = false;
                        memory.DropIfSavedLocked(characterId);
                    }
                }
            }

            _ = sem.Release();
        }
    }

    private async Task InBackgroundAsync(Guid characterId, int today, ILogger logger)
    {
        try
        {
            await this.EnsureAsync(characterId, today, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.LogWarning(ex, "Background bounty hydration failed for character {CharacterId}.", characterId);
        }
        finally
        {
            _ = _pending.TryRemove(characterId, out _);
        }
    }
}
