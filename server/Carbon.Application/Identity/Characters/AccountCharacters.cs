// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Contracts.Identity.Characters;
using Carbon.Items.Catalog;
using Carbon.Progression.Config;
using Carbon.Progression.Races;

namespace Carbon.Application.Identity.Characters;

/// <summary>Lists, makes and finds the characters of an account.</summary>
public sealed class AccountCharacters : IAccountCharacters
{
    private readonly CharacterStore _characters;
    private readonly CharacterCreator _creator;
    private readonly DebugStarterKit _debugKit;

    /// <summary>Initializes a new instance of the <see cref="AccountCharacters"/> class.</summary>
    /// <param name="characters">The character store.</param>
    /// <param name="time">The clock a new character is stamped with.</param>
    /// <param name="itemRules">Returns the world's current item rules, so a hot reload applies.</param>
    /// <param name="progression">Returns the world's current progression tuning.</param>
    /// <param name="races">Returns the world's current race catalog (ADR-042).</param>
    /// <param name="debugKit">
    /// The review items new characters are granted. Only Debug hosts hand in anything but <see cref="DebugStarterKit.None"/>.
    /// </param>
    public AccountCharacters(
        CharacterStore characters,
        TimeProvider time,
        Func<ItemRules> itemRules,
        Func<ProgressionConfig> progression,
        Func<RaceCatalog> races,
        DebugStarterKit debugKit)
    {
        _characters = characters ?? throw new ArgumentNullException(nameof(characters));
        _creator = new CharacterCreator(characters, time, itemRules, progression, races);
        _debugKit = debugKit ?? throw new ArgumentNullException(nameof(debugKit));
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<CharacterRecord>> ListCharactersAsync(Guid accountId, CancellationToken ct = default) =>
        _characters.ListByAccountAsync(accountId, ct);

    /// <inheritdoc/>
    public Task<CharacterCreateOutcome> CreateCharacterAsync(
        Guid accountId,
        string characterName,
        CharacterLook look,
        float spawnX,
        float spawnY,
        CancellationToken ct = default) =>
        characterName is null
            ? Task.FromResult(new CharacterCreateOutcome(false, "invalid_name", null))
            : _creator.CreateAsync(accountId, characterName, look, spawnX, spawnY, _debugKit, ct);

    /// <inheritdoc/>
    public async Task<CharacterRecord?> FindOwnedCharacterAsync(Guid accountId, Guid characterId, CancellationToken ct = default)
    {
        CharacterRecord? character = await _characters.FindByIdAsync(characterId, ct).ConfigureAwait(false);
        return character is not null && character.AccountId == accountId ? character : null;
    }
}
