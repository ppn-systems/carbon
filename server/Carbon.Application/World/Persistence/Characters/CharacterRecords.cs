// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Survival.Components;

namespace Carbon.Application.World.Persistence.Characters;

/// <summary>Makes the record of a player as they are now. Call under the world lock.</summary>
internal sealed class CharacterRecords(
    WorldSimulation simulation,
    NeedsService needs,
    StatusEffectService statusEffects,
    StatusSaveCodec savedStatuses,
    TimeProvider time,
    CharacterWriteLedger writes)
{
    /// <summary>Builds the player's current record (position, health, stats, inventory, progression, wallet, needs).</summary>
    public CharacterRecord Build(PlayerState state, bool serializeInventory)
    {
        ArgumentNullException.ThrowIfNull(state);
        Vector2 pos = simulation.Entities.IsAlive(state.Entity) && simulation.Entities.HasTransform(state.Entity)
            ? simulation.Entities.GetTransform(state.Entity).Position
            : new Vector2(state.SourceCharacter.PositionX, state.SourceCharacter.PositionY);

        HealthComponent health = simulation.Entities.IsAlive(state.Entity) && simulation.Entities.HasHealth(state.Entity)
            ? simulation.Entities.GetHealth(state.Entity)
            : new HealthComponent(state.SourceCharacter.CurrentHealth, state.SourceCharacter.MaxHealth);

        byte[] blob = serializeInventory
            ? InventoryBinaryCodec.Serialize(state.Inventory)
            : state.SourceCharacter.InventoryBlob;

        NeedsComponent hunger = needs.GetForPersistence(state.Entity);
        DateTimeOffset now = time.GetUtcNow();
        CharacterRecord record = state.SourceCharacter with
        {
            Power = state.Power,
            Potential = state.Potential,
            PositionX = pos.X,
            PositionY = pos.Y,
            CurrentHealth = health.Current,
            MaxHealth = health.Max,
            CurrentMana = state.CurrentMana,
            MaxMana = state.Stats.MaxMana,
            CurrentStamina = state.CurrentStamina,
            MaxStamina = state.Stats.MaxStamina,
            SelectedHotbarSlot = state.Session.SelectedHotbarSlot,
            InventoryBlob = blob,
            UpdatedAtUtc = writes.Stamp(now),
            ProgressionBlob = CharacterProgressionBinaryCodec.GetOrSerializeShared(state.Progression),
            Gold = state.Wallet.Gold,
            Diamonds = state.Wallet.Diamonds,
            WalletSequence = state.Wallet.Sequence,
            DiamondPity = state.LootPity.KillsSinceDiamond,
            NeedsFood = hunger.Food,
            NeedsMalnutrition = hunger.Malnutrition,
            NeedsRest = hunger.Rest,
            StatusEffects = statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer held) ? savedStatuses.Write(held.ActiveEffects) : string.Empty,
            LastOnlineUtcMs = now.ToUnixTimeMilliseconds(),
            Quest = state.Quest,
            Shrines = state.Shrines,
            Home = state.Home,
            Pets = state.Pets.Serialize(),
        };

        // ADR-084 D5, ADR-097 D5: a bout's state is never saved, only the values from before it.
        return state.Bout is { } bout ? bout.ApplyHeld(record, savedStatuses) : record;
    }
}
