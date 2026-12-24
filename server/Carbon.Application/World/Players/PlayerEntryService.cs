// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Progression;
using Carbon.Application.World.StatusEffects;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;
using Carbon.Progression.Races;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players;

/// <summary>
/// Builds the server state of a character entering the world from its saved record: inventory, level, derived stats,
/// vitals, needs, status effects and wallet. Called only under the world lock, on an entity the world already spawned.
/// </summary>
internal sealed class PlayerEntryService
{
    private const int PlayerInventoryCapacity = PlayerInventoryLayout.TotalCapacity;

    private readonly WorldSimulation _simulation;
    private readonly Func<ItemRules> _itemRules;
    private readonly Func<GameEconomy?> _economy;
    private readonly Func<RaceCatalog> _races;
    private readonly CharacterProgressionService _progression;
    private readonly NeedsService _needs;
    private readonly StatusEffectService _statusEffects;
    private readonly InventoryService _inventory;
    private readonly EconomyService _commerce;

    /// <summary>Initializes a new instance of the <see cref="PlayerEntryService"/> class.</summary>
    /// <param name="simulation">World simulation (the player entity's health and needs).</param>
    /// <param name="itemRules">Returns the current item rules.</param>
    /// <param name="economy">Returns the current economy (wallet caps), if any.</param>
    /// <param name="races">Returns the current race catalog (ADR-042).</param>
    /// <param name="progression">Character progression (level cap, budget refunds, tuning).</param>
    /// <param name="needs">Survival needs.</param>
    /// <param name="statusEffects">Status effects (ADR-029).</param>
    /// <param name="inventory">Inventory rules (harvest tier).</param>
    /// <param name="commerce">Wallet syncs.</param>
    public PlayerEntryService(
        WorldSimulation simulation,
        Func<ItemRules> itemRules,
        Func<GameEconomy?> economy,
        Func<RaceCatalog> races,
        CharacterProgressionService progression,
        NeedsService needs,
        StatusEffectService statusEffects,
        InventoryService inventory,
        EconomyService commerce)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
        _economy = economy ?? throw new ArgumentNullException(nameof(economy));
        _races = races ?? throw new ArgumentNullException(nameof(races));
        _progression = progression ?? throw new ArgumentNullException(nameof(progression));
        _needs = needs ?? throw new ArgumentNullException(nameof(needs));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _commerce = commerce ?? throw new ArgumentNullException(nameof(commerce));
    }

    /// <summary>
    /// Loads <paramref name="character"/> onto <paramref name="entity"/> and returns its player state (not yet registered).
    /// A character saved dead (ADR-031) comes back with full vitals and no status effects.
    /// </summary>
    /// <param name="connectionId">Transport connection of the session.</param>
    /// <param name="networkId">Network id of the spawned entity.</param>
    /// <param name="entity">The spawned player entity.</param>
    /// <param name="character">The saved character; replaced by the record its inventory was loaded from.</param>
    /// <param name="spawnPos">Where the player entered.</param>
    /// <param name="diedBeforeLogout">Whether the character was saved dead.</param>
    /// <param name="debugStartLevel">Minimum start level (debug override; 0 when off).</param>
    /// <param name="debugStatusEffects">Status effects added on entry (debug override; empty when off).</param>
    /// <param name="refunded">Whether an over-budget allocation was refunded (the character must be saved).</param>
    /// <param name="startHp">The health the player enters with.</param>
    /// <returns>The player state.</returns>
    public PlayerState Admit(
        ulong connectionId,
        ulong networkId,
        Entity entity,
        ref CharacterRecord character,
        Vector2 spawnPos,
        bool diedBeforeLogout,
        ushort debugStartLevel,
        string debugStatusEffects,
        out bool refunded,
        out float startHp)
    {
        InventoryContainer inventory = new(PlayerInventoryCapacity);
        character = CharacterPersistenceService.LoadInventory(character, inventory);
        ItemRules itemRules = _itemRules();
        _ = CharacterPersistenceService.ClampDurability(itemRules, inventory);

        ulong startPower = Math.Max(100UL, character.Power);
        if (debugStartLevel > 1)
        {
            startPower = Math.Max(startPower, _progression.Config.GetStagePowerThreshold(debugStartLevel));
        }

        byte selectedSlot = character.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount ? character.SelectedHotbarSlot : (byte)0;
        CharacterProgressionState startProg = CharacterPersistenceService.LoadProgression(character);
        refunded = false;

        StatBlock? raceModifiers = _races().GetStatModifiers(character.Look);
        DerivedCharacterStats stats = CharacterStatCalculator.Compute(itemRules, _progression.Config, 1, inventory, selectedSlot, startProg, raceModifiers);
        startHp = diedBeforeLogout ? stats.MaxHealth : MathF.Min(stats.MaxHealth, MathF.Max(1f, character.CurrentHealth));
        _simulation.Entities.SetHealth(entity, new HealthComponent(startHp, stats.MaxHealth));
        _simulation.Entities.SetComponent(entity, _needs.Restore(character));
        _statusEffects.Restore(entity, character.StatusEffects, _needs.Config);
        if (debugStatusEffects.Length > 0)
        {
            _statusEffects.Restore(entity, debugStatusEffects, _needs.Config, persistedOnly: false);
        }

        _statusEffects.MirrorPoisonIntoNeeds(entity);
        if (diedBeforeLogout)
        {
            _statusEffects.Clear(entity);
            _needs.ResetAfterDeath(entity);
        }

        byte harvestTier = _inventory.ResolveHarvestTier(inventory, selectedSlot, 1);

        ConnectedPlayerSession session = new(
            connectionId,
            character.AccountId,
            character.Id,
            character.Name,
            networkId,
            selectedSlot,
            harvestTier);

        float startMana = diedBeforeLogout ? stats.MaxMana : Math.Clamp(character.CurrentMana, 0f, stats.MaxMana);
        float startStamina = diedBeforeLogout ? stats.MaxStamina : Math.Clamp(character.CurrentStamina, 0f, stats.MaxStamina);

        GameEconomy? economy = _economy();
        PlayerState playerState = new(session, entity, character, inventory)
        {
            RaceModifiers = raceModifiers,
            Power = startPower,
            Potential = character.Potential,
            Stats = stats,
            BlindnessWard = StatusEffects.StatusDurationWard.ResolveBlindnessReduction(inventory, selectedSlot, itemRules.Items),
            CurrentMana = startMana,
            CurrentStamina = startStamina,
            IsStatsDirty = true,
            LastSavedPosition = spawnPos,
            Wallet = economy is null
                ? new Wallet(networkId)
                : new Wallet(networkId, economy.Config.Currencies.GoldCap, economy.Config.Currencies.DiamondCap),
            LootPity = new LootPityState(Math.Max(0, character.DiamondPity)),
        };
        playerState.Wallet.Restore(
            Math.Clamp(character.Gold, 0L, playerState.Wallet.GoldCap),
            Math.Clamp(character.Diamonds, 0L, playerState.Wallet.DiamondCap),
            character.WalletSequence);
        _commerce.QueueWalletSync(playerState);
        startProg.CopyTo(playerState.Progression);
        // Those nearby get the look with the spawn; the first tick derives the stats and enchants from the same gear.
        playerState.LookGear = GearSignature.Of(playerState);
        return playerState;
    }
}
