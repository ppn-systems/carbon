// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Core.Persistence;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.Persistence.Handover;

namespace Carbon.Application.World.Persistence;

/// <summary>Saves a world's rows, or one record of a character that left it, in the world's save turn.</summary>
internal sealed class WorldSaveService(
    Lock gate, FlushTurns turns, WorldSaveOrder order, OwedCharacters owed, CharacterRows characters)
{
    /// <summary>Saves trader sales, hunts, characters, chunks and plots.</summary>
    /// <returns>The failures of the stores that failed, or null.</returns>
    public async Task<List<Exception>?> SaveAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        List<Exception>? failures = null;
        await turns.RunAsync(async token => failures = await order.SaveAsync(token).ConfigureAwait(false), ct).ConfigureAwait(false);
        return failures;
    }

    /// <summary>
    /// Saves the record of a character that moved to another world: on its own, or, while it is owed, with everything it
    /// is owed with.
    /// </summary>
    public async Task SaveTransferredAsync(CharacterRecord character, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await turns.RunAsync(token => this.SaveLeaverAsync(character, token), ct).ConfigureAwait(false);
    }

    private async Task SaveLeaverAsync(CharacterRecord character, CancellationToken ct)
    {
        bool isOwed;
        lock (gate)
        {
            isOwed = owed.Owes(character.Id);
        }

        if (!isOwed)
        {
            await characters.SaveOneAsync(character, ct).ConfigureAwait(false);
            return;
        }

        if (await order.SaveAsync(ct).ConfigureAwait(false) is { } failures)
        {
            throw new AggregateException("The transferred character was not saved.", failures);
        }
    }
}
