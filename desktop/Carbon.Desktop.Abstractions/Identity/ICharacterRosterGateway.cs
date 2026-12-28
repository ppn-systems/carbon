// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;

namespace Carbon.Desktop.Abstractions.Identity;

/// <summary>
/// Role-segregated character roster management and world-entry port (ISP).
/// Consumed exclusively by character selection and creation scenes.
/// </summary>
public interface ICharacterRosterGateway : ICharacterProfile
{
    /// <summary>Queries all characters owned by the currently authenticated account.</summary>
    Task<IReadOnlyList<CharacterRosterEntry>> ListCharactersAsync(CancellationToken ct = default);

    /// <summary>
    /// Creates a new classless character with an empty bag on the currently authenticated account (ADR-030), with the
    /// look picked in the creator; the server rejects a look <c>races.json</c> does not define (ADR-042).
    /// </summary>
    Task<CharacterCreationOutcome> CreateCharacterAsync(string characterName, CharacterLook look, CancellationToken ct = default);

    /// <summary>
    /// Takes the hero out of the world and keeps the sign-in, to play another (ADR-204 D3).
    /// <see cref="OpStatus.Ok"/> when the hero left.
    /// </summary>
    Task<OpStatus> LeaveHeroAsync(CancellationToken ct = default);

    /// <summary>
    /// Selects a character, optionally applies the player's updated <paramref name="look"/> skin (ADR-074),
    /// enters the authoritative world, syncs inventory/chunks, and opens Authenticated UDP.
    /// </summary>
    Task<(bool Succeeded, string Message)> EnterWorldAsync(Guid characterId, CharacterLook? look = null, CancellationToken ct = default);
}
