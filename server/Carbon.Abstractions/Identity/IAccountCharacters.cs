// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Contracts.Identity.Characters;

namespace Carbon.Abstractions.Identity;

/// <summary>The characters of an account.</summary>
public interface IAccountCharacters
{
    /// <summary>
    /// Lists all characters belonging to the authenticated account.
    /// </summary>
    Task<IReadOnlyList<CharacterRecord>> ListCharactersAsync(Guid accountId, CancellationToken ct = default);

    /// <summary>
    /// Creates a new classless character with an empty bag at the world's starter spawn tile (ADR-030). Fails with
    /// <c>invalid_look</c> when <paramref name="look"/> names a race, body type or option choice <c>races.json</c> does
    /// not define (ADR-042).
    /// </summary>
    Task<CharacterCreateOutcome> CreateCharacterAsync(
        Guid accountId,
        string characterName,
        CharacterLook look,
        float spawnX,
        float spawnY,
        CancellationToken ct = default);

    /// <summary>
    /// Loads a character belonging to <paramref name="accountId"/>, or returns <see langword="null"/> when unauthorized.
    /// </summary>
    Task<CharacterRecord?> FindOwnedCharacterAsync(Guid accountId, Guid characterId, CancellationToken ct = default);
}
