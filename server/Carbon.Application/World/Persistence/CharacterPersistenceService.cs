// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using Carbon.Items.Serialization;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Survival.Components;
using Carbon.Items.Enhancement;
using Carbon.Progression.Serialization;

namespace Carbon.Application.World.Persistence;

/// <summary>
/// Character persistence for the world (audit SOLID-1, extracted from <see cref="AuthoritativeWorld"/>): turns live player
/// state into <see cref="CharacterRecord"/>s, keeps the records waiting for the next save (dirty) and the ones handed to
/// the store whose save has not committed yet (in flight), and reads a record's inventory and progression back on join.
/// Called only under the world lock.
/// </summary>
internal sealed class CharacterPersistenceService
{
    private readonly WorldSimulation _simulation;
    private readonly StatusEffectService _statusEffects;
    private readonly StatusSaveCodec _savedStatuses;
    private readonly NeedsService _needs;
    private readonly TimeProvider _time;
    private readonly Dictionary<Guid, CharacterRecord> _dirty = new();

    /// <summary>
    /// Records handed to <see cref="ICharacterStore.SaveBatchAsync"/> whose save has not committed yet. They stay visible
    /// to <see cref="TryGetPending"/> so a re-select during the save never loads the stale row.
    /// </summary>
    private readonly Dictionary<Guid, CharacterRecord> _inFlight = new();

    /// <summary>Characters whose saves wait for a guild vault commit (ADR-085).</summary>
    private readonly HashSet<Guid> _held = [];
    private readonly CharacterWriteLedger _writes;

    /// <summary>Characters that traded and are not yet part of a save batch with their partner (ADR-059 D4).</summary>
    private readonly HashSet<Guid> _traded = [];

    /// <summary>
    /// Characters that exchanged items with a chest, a furnace, a plot, a build or a trade partner whose row is not yet
    /// saved: <see cref="_exchanged"/> until collected, <see cref="_exchangeSaving"/> until that save commits.
    /// </summary>
    private readonly HashSet<Guid> _exchanged = [];
    private readonly Dictionary<Guid, CharacterRecord> _exchangeSaving = new();

    /// <summary>Initializes a new instance of the <see cref="CharacterPersistenceService"/> class.</summary>
    public CharacterPersistenceService(
        WorldSimulation simulation,
        NeedsService needs,
        StatusEffectService statusEffects,
        StatusSaveCodec savedStatuses,
        TimeProvider time,
        CharacterWriteLedger? writes = null)
    {
        _writes = writes ?? new CharacterWriteLedger();
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _savedStatuses = savedStatuses ?? throw new ArgumentNullException(nameof(savedStatuses));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _needs = needs ?? throw new ArgumentNullException(nameof(needs));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    /// <summary>Records queued or being written. Read under the world lock.</summary>
    public int PendingCount => _dirty.Count + _inFlight.Count;

    /// <summary>
    /// Loads the record's inventory into <paramref name="inventory"/>; a record without a readable inventory gets the
    /// starter loadout of its class (nothing for a classless character, ADR-030) and is returned flagged
    /// <see cref="CharacterTraits.StarterLoadoutGranted"/>.
    /// </summary>
    public static CharacterRecord LoadInventory(CharacterRecord character, InventoryContainer inventory)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (InventoryBinaryCodec.TryDeserializeInto(character.InventoryBlob, inventory))
        {
            return character;
        }

        if (character.Class == HeroArchetypeClass.None)
        {
            inventory.Clear();
        }
        else
        {
            StarterGameCatalog.GrantStarterLoadout(inventory, (byte)character.Class);
        }

        return character with { Flags = character.Flags | CharacterTraits.StarterLoadoutGranted };
    }

    /// <summary>
    /// Caps every item's durability at its effective maximum (enhancement included), so gear saved before a config
    /// lowered an item's <c>maxDurability</c> loads as full rather than above 100 %. Returns how many slots changed.
    /// </summary>
    public static int ClampDurability(ItemRules rules, InventoryContainer inventory)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(inventory);
        int clamped = 0;
        for (int i = 0; i < inventory.Capacity; i++)
        {
            ItemSlot slot = inventory.GetSlot(i);
            if (slot.IsEmpty || !rules.Items.TryGet(slot.ItemId, out ItemArchetype? def) || def.MaxDurability <= 0f)
            {
                continue;
            }

            float max = ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, def, ItemEnhancementPolicy.GetUpgradeLevel(in slot));
            if (slot.Durability > max)
            {
                inventory.SetSlot(i, slot with { Durability = max });
                clamped++;
            }
        }

        return clamped;
    }

    /// <summary>Reads the record's progression (empty when unreadable).</summary>
    public static CharacterProgressionState LoadProgression(CharacterRecord character)
    {
        ArgumentNullException.ThrowIfNull(character);
        CharacterProgressionState progression = new();
        if (!CharacterProgressionBinaryCodec.TryDeserializeInto(character.ProgressionBlob, progression))
        {
            progression.Clear();
        }

        return progression;
    }

    /// <summary>
    /// Flags the player for saving. The record is built once, by the next <see cref="CollectBatch"/> (audit ALLOC-13),
    /// or by <see cref="SnapshotOnLeave"/> when the player leaves first.
    /// </summary>
    public void MarkDirty(PlayerState state, bool inventoryChanged)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (inventoryChanged)
        {
            state.IsInventoryDirty = true;
        }

        state.IsPersistenceDirty = true;
    }

    /// <summary>
    /// A player is leaving the world: snapshots its record, inventory included, while its entity still holds the live
    /// position and health, so the next flush saves the state at leave.
    /// </summary>
    public void SnapshotOnLeave(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.IsInventoryDirty = true;
        state.IsPersistenceDirty = true;
        if (_simulation.Entities.IsAlive(state.Entity) && _simulation.Entities.HasTransform(state.Entity))
        {
            this.Snapshot(state, serializeInventory: true);
        }
    }

    /// <summary>Builds the player's current record (position, health, stats, inventory, progression, wallet, needs).</summary>
    public CharacterRecord BuildRecord(PlayerState state, bool serializeInventory)
    {
        ArgumentNullException.ThrowIfNull(state);
        Vector2 pos = _simulation.Entities.IsAlive(state.Entity) && _simulation.Entities.HasTransform(state.Entity)
            ? _simulation.Entities.GetTransform(state.Entity).Position
            : new Vector2(state.SourceCharacter.PositionX, state.SourceCharacter.PositionY);

        HealthComponent health = _simulation.Entities.IsAlive(state.Entity) && _simulation.Entities.HasHealth(state.Entity)
            ? _simulation.Entities.GetHealth(state.Entity)
            : new HealthComponent(state.SourceCharacter.CurrentHealth, state.SourceCharacter.MaxHealth);

        byte[] blob = serializeInventory
            ? InventoryBinaryCodec.Serialize(state.Inventory)
            : state.SourceCharacter.InventoryBlob;

        NeedsComponent needs = _needs.GetForPersistence(state.Entity);
        DateTimeOffset now = _time.GetUtcNow();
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
            UpdatedAtUtc = _writes.Stamp(now),
            ProgressionBlob = CharacterProgressionBinaryCodec.GetOrSerializeShared(state.Progression),
            Gold = state.Wallet.Gold,
            Diamonds = state.Wallet.Diamonds,
            WalletSequence = state.Wallet.Sequence,
            DiamondPity = state.LootPity.KillsSinceDiamond,
            NeedsFood = needs.Food,
            NeedsMalnutrition = needs.Malnutrition,
            NeedsRest = needs.Rest,
            StatusEffects = _statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer held) ? _savedStatuses.Write(held.ActiveEffects) : string.Empty,
            LastOnlineUtcMs = now.ToUnixTimeMilliseconds(),
            Quest = state.Quest,
            Shrines = state.Shrines,
            Home = state.Home,
            Pets = state.Pets.Serialize(),
        };

        // ADR-084 D5, ADR-097 D5: a bout's state is never saved, only the values from before it.
        return state.Bout is { } bout ? bout.ApplyHeld(record, _savedStatuses) : record;
    }

    /// <summary>
    /// Snapshots every player that is flagged, changed its inventory or moved at least 4px since its last save, then moves
    /// all dirty records into <paramref name="batch"/> and marks them in flight.
    /// </summary>
    public void CollectBatch(Dictionary<ulong, PlayerState>.ValueCollection players, List<CharacterRecord> batch)
    {
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(batch);
        foreach (PlayerState state in players)
        {
            if (this.NeedsSnapshot(state))
            {
                this.Snapshot(state, state.IsInventoryDirty);
                state.IsPersistenceDirty = false;
            }
        }

        if (_dirty.Count > 0)
        {
            foreach (KeyValuePair<Guid, CharacterRecord> kvp in _dirty)
            {
                if (_held.Contains(kvp.Key) || this.IsOwedElsewhere(kvp.Key))
                {
                    continue;
                }

                batch.Add(kvp.Value);
                _inFlight[kvp.Key] = kvp.Value;
                _writes.Begin(kvp.Key);
                _ = _traded.Remove(kvp.Key);
                if (_exchanged.Remove(kvp.Key))
                {
                    _exchangeSaving[kvp.Key] = kvp.Value;
                }

                _ = _dirty.Remove(kvp.Key);
            }
        }
    }

    /// <summary>Adds to <paramref name="unsaved"/> the characters whose newest state the store does not hold yet.</summary>
    public void AddUnsaved(Dictionary<ulong, PlayerState>.ValueCollection players, HashSet<Guid> unsaved)
    {
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(unsaved);
        foreach (PlayerState state in players)
        {
            if (this.NeedsSnapshot(state))
            {
                _ = unsaved.Add(state.SourceCharacter.Id);
            }
        }

        unsaved.UnionWith(_dirty.Keys);
        unsaved.UnionWith(_inFlight.Keys);
    }

    /// <summary>Drops the in-flight entries of a finished save. An entry replaced by a newer flush meanwhile is kept.</summary>
    public void Release(List<CharacterRecord> batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < batch.Count; i++)
        {
            CharacterRecord saved = batch[i];
            _writes.End(saved.Id);
            if (_inFlight.TryGetValue(saved.Id, out CharacterRecord? current) && ReferenceEquals(current, saved))
            {
                _ = _inFlight.Remove(saved.Id);
            }

            if (_exchangeSaving.TryGetValue(saved.Id, out CharacterRecord? exchange) && ReferenceEquals(exchange, saved))
            {
                _ = _exchangeSaving.Remove(saved.Id);
            }
        }
    }

    /// <summary>A save failed: queues its records again (unless a newer snapshot is already waiting) and releases them.</summary>
    public void Requeue(List<CharacterRecord> batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < batch.Count; i++)
        {
            CharacterRecord failed = batch[i];
            if (_exchangeSaving.ContainsKey(failed.Id))
            {
                _ = _exchanged.Add(failed.Id);
            }

            // A record that was handed on (DiscardPending) is no longer this world's to write.
            if (_inFlight.ContainsKey(failed.Id))
            {
                _ = _dirty.TryAdd(failed.Id, failed);
            }
        }

        this.Release(batch);
    }

    /// <summary>
    /// Gets the newest unsaved state of a character: built live when the character is in the world, otherwise the record
    /// waiting for the next save, otherwise the one being saved.
    /// </summary>
    public bool TryGetPending(Dictionary<ulong, PlayerState>.ValueCollection players, Guid characterId, out CharacterRecord? character)
    {
        ArgumentNullException.ThrowIfNull(players);
        foreach (PlayerState state in players)
        {
            if (state.SourceCharacter.Id == characterId)
            {
                character = this.BuildRecord(state, serializeInventory: true);
                return true;
            }
        }

        if (_dirty.TryGetValue(characterId, out CharacterRecord? cached))
        {
            character = cached;
            return true;
        }

        if (_inFlight.TryGetValue(characterId, out CharacterRecord? inFlight))
        {
            character = inFlight;
            return true;
        }

        character = null;
        return false;
    }

    /// <summary>This world alone may save the character, with its plots, until <see cref="Settle"/>.</summary>
    public void Owe(Guid characterId) => _writes.Owe(characterId, this);

    /// <summary>The owed save is committed.</summary>
    public void Settle(Guid characterId) => _writes.Settle(characterId);

    /// <summary>Gets whether another world has to save the character first.</summary>
    public bool IsOwedElsewhere(Guid characterId) => _writes.IsOwedElsewhere(characterId, this);

    /// <summary>Stops handing this character to the store until <see cref="Unhold"/>.</summary>
    public void Hold(Guid characterId) => _ = _held.Add(characterId);

    /// <summary>The character traded: it and its partner are dirty and go into the next batch together.</summary>
    public void MarkTraded(Guid characterId)
    {
        _ = _traded.Add(characterId);
        _ = _exchanged.Add(characterId);
    }

    /// <summary>The character's bag and a chunk or plot row changed against each other: both go into one save.</summary>
    public void MarkExchanged(Guid characterId) => _ = _exchanged.Add(characterId);

    /// <summary>Gets whether something the character exchanged items with is not yet saved together with it.</summary>
    public bool OwesExchange(Guid characterId) => _exchanged.Contains(characterId) || _exchangeSaving.ContainsKey(characterId);

    /// <summary>Gets whether a trade of the character is not yet in a save batch.</summary>
    public bool HasTraded(Guid characterId) => _traded.Contains(characterId);

    /// <summary>
    /// Gets whether holding the character now could save its trade partner without it: a trade not yet in a batch, or a
    /// failed save waiting to be retried.
    /// </summary>
    public bool OwesSave(Guid characterId) => _traded.Contains(characterId) || _dirty.ContainsKey(characterId);

    /// <summary>Lets the character be saved again.</summary>
    public void Unhold(Guid characterId) => _ = _held.Remove(characterId);

    /// <summary>Gets whether the character's saves are held.</summary>
    public bool IsHeld(Guid characterId) => _held.Contains(characterId);

    /// <summary>
    /// Rewrites the record waiting to be saved for a player who has left. The result is a later state of the character
    /// and gets a later time, so a copy read before it is known as older.
    /// </summary>
    public bool TryPatchPending(Guid characterId, Func<CharacterRecord, CharacterRecord> patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        if (!_dirty.TryGetValue(characterId, out CharacterRecord? record))
        {
            return false;
        }

        _dirty[characterId] = patch(record) with { UpdatedAtUtc = _writes.Stamp(_time.GetUtcNow()) };
        return true;
    }

    /// <summary>Discards any queued dirty snapshot for <paramref name="characterId"/> when transferring to another world.</summary>
    public void DiscardPending(Guid characterId)
    {
        _ = _dirty.Remove(characterId);
        _ = _inFlight.Remove(characterId);
        _ = _traded.Remove(characterId);
        _ = _exchanged.Remove(characterId);
        _ = _exchangeSaving.Remove(characterId);
    }

    private bool NeedsSnapshot(PlayerState state) =>
        state.IsPersistenceDirty || state.IsInventoryDirty ||
        (_simulation.Entities.IsAlive(state.Entity) &&
            _simulation.Entities.HasTransform(state.Entity) &&
            Vector2.DistanceSquared(_simulation.Entities.GetTransform(state.Entity).Position, state.LastSavedPosition) >= 16f);

    private void Snapshot(PlayerState state, bool serializeInventory)
    {
        CharacterRecord updated = this.BuildRecord(state, serializeInventory);
        state.SourceCharacter = updated;
        state.LastSavedPosition = new Vector2(updated.PositionX, updated.PositionY);
        state.IsInventoryDirty = false;
        _dirty[updated.Id] = updated;
    }
}
