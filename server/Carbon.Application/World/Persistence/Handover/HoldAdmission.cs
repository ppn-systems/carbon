// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Persistence;
using Carbon.Application.World.Persistence.Characters;

namespace Carbon.Application.World.Persistence.Handover;

/// <summary>Whether a character may be held now, and what has to be saved first (ADR-182 D4). Under the world lock.</summary>
internal sealed class HoldAdmission(
    Func<ulong, bool> isBagLocked, CharacterSaveQueue queued, CharacterExchanges exchanges, Late<SaveSoon> saves)
{
    /// <summary>
    /// Gets whether the character may be held: not while its bag is in a trade, a duel or another held commit, nor while
    /// a hold would split a save from its pair.
    /// </summary>
    public bool Admits(ulong connectionId, Guid characterId) => !isBagLocked(connectionId) && !queued.OwesSave(characterId);

    /// <summary>
    /// Gets the save a commit has to wait for before it may change the bag, or null: the commit writes the bag alone, so
    /// what the character exchanged items with is saved together with it first.
    /// </summary>
    public Task? SaveExchangesFirstAsync(Guid characterId) => exchanges.OwesExchange(characterId) ? saves.Value.AskAsync() : null;
}
