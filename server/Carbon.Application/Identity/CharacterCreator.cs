// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Identity.Characters;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;
using Carbon.Progression.Races;
using Carbon.Items.Serialization;
using Carbon.Progression.Config;

namespace Carbon.Application.Identity;

/// <summary>
/// Creates characters: checks the name, the look (ADR-042) and the per-account limit, computes the starting stats and
/// stores the new record with its (empty, ADR-030) inventory.
/// </summary>
internal sealed class CharacterCreator
{
    private const byte SelectedSlot = 2;

    private readonly ICharacterStore _characters;
    private readonly TimeProvider _time;
    private readonly Func<ItemRules> _itemRules;
    private readonly Func<ProgressionConfig> _progression;
    private readonly Func<RaceCatalog> _races;
    private readonly HouseholdHeroes _household;

    public CharacterCreator(ICharacterStore characters, TimeProvider time, Func<ItemRules> itemRules, Func<ProgressionConfig> progression, Func<RaceCatalog> races, HouseholdHeroes household)
    {
        _characters = characters ?? throw new ArgumentNullException(nameof(characters));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
        _progression = progression ?? throw new ArgumentNullException(nameof(progression));
        _races = races ?? throw new ArgumentNullException(nameof(races));
        _household = household ?? throw new ArgumentNullException(nameof(household));
    }

    public async Task<CharacterCreateOutcome> CreateAsync(
        Guid accountId,
        string characterName,
        CharacterLook look,
        float spawnX,
        float spawnY,
        DebugStarterKit kit,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(kit);
        if (!CharacterNameRules.IsValid(characterName))
        {
            return new CharacterCreateOutcome(false, "invalid_name", null);
        }

        // ADR-042: the server never trusts a look; every id and index must exist in the races.json it runs.
        RaceCatalog races = _races();
        if (races.Check(in look) != CharacterLookStatus.Valid)
        {
            return new CharacterCreateOutcome(false, "invalid_look", null);
        }

        IReadOnlyList<CharacterRecord> existing = await _characters.ListByAccountAsync(accountId, ct).ConfigureAwait(false);
        bool isHousehold = await _household.IsHouseholdAsync(accountId, ct).ConfigureAwait(false);
        if (existing.Count >= _household.Allowed(isHousehold))
        {
            return new CharacterCreateOutcome(false, "character_limit_reached", null);
        }

        // Every character starts with nothing (ADR-030); only Debug hosts add review items.
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        kit.Apply(_itemRules(), inv, SelectedSlot);

        DerivedCharacterStats stats = CharacterStatCalculator.Compute(
            _itemRules(), _progression(), inv, SelectedSlot, progression: null, races.GetStatModifiers(in look));
        byte[] invBlob = InventoryBinaryCodec.Serialize(inv);

        CharacterRecord created = new(
            Guid.NewGuid(),
            accountId,
            characterName,
            Power: 100UL,
            look,
            spawnX,
            spawnY,
            CurrentHealth: stats.MaxHealth,
            MaxHealth: stats.MaxHealth,
            SelectedHotbarSlot: SelectedSlot,
            InventoryBlob: invBlob,
            UpdatedAtUtc: _time.GetUtcNow(),
            Potential: 0UL,
            CurrentMana: stats.MaxMana,
            MaxMana: stats.MaxMana,
            CurrentStamina: stats.MaxStamina,
            MaxStamina: stats.MaxStamina,
            Class: HeroArchetypeClass.None,
            Flags: CharacterTraits.StarterLoadoutGranted | (existing.Count > 0 ? CharacterTraits.LaterHero : CharacterTraits.None),
            ProgressionBlob: [],
            Gold: kit.StartingGold,
            Pets: kit.StartingPets);

        bool inserted = await _characters.TryCreateAsync(created, ct).ConfigureAwait(false);
        if (inserted && isHousehold)
        {
            _household.TakeIn([.. existing, created]);
        }

        return inserted
            ? new CharacterCreateOutcome(true, null, created)
            : new CharacterCreateOutcome(false, "name_taken", null);
    }
}
