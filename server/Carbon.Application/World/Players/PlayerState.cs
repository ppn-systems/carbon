// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Construction;
using Carbon.Combat.Cooldowns;
using Carbon.Contracts.Entities;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Items.Containers;
using Carbon.Items.Progression;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS;
using Carbon.Survival.Stamina;

namespace Carbon.Application.World.Players;

/// <summary>
/// Server-side state of one player in the world: session, entity, inventory, pending input, progression, stats,
/// survival and build state, wallet. Owned by <see cref="AuthoritativeWorld"/> and only touched under its lock.
/// </summary>
internal sealed class PlayerState(
    ConnectedPlayerSession session,
    Entity entity,
    CharacterRecord sourceCharacter,
    InventoryContainer inventory)
{
    public ConnectedPlayerSession Session { get; set; } = session;
    public Entity Entity { get; } = entity;
    public CharacterRecord SourceCharacter { get; set; } = sourceCharacter;
    public InventoryContainer Inventory { get; } = inventory;
    public CooldownTracker Cooldowns { get; } = new();
    public Vector2 PendingDirection { get; set; }
    public Vector2 LastSavedPosition { get; set; }
    public bool PendingSprint { get; set; }
    public uint LastClientTick { get; set; }
    public bool HasPendingInput { get; set; }
    public bool HasPendingAttack { get; set; }
    public ulong PendingAttackTargetId { get; set; }
    public Vector2 PendingAttackAim { get; set; }
    public byte PendingAttackAbility { get; set; }
    public ulong PendingPickupLootId { get; set; }
    /// <summary>Gets or sets the last tick this player took or dealt combat damage (gates out-of-combat regeneration).</summary>
    public ulong LastCombatDamageTick { get; set; }
    public ushort Level { get; set; } = 1;
    public uint Experience { get; set; }
    public CharacterProgressionState Progression { get; } = new();

    /// <summary>Gets or sets the stat changes of this character's race from <c>races.json</c> (ADR-042).</summary>
    public StatBlock? RaceModifiers { get; set; }
    public uint CombatRollNonce { get; set; }
    public DerivedCharacterStats Stats { get; set; } = new(100f, 80f, 100f, 2f, 1f, 1f);
    public float CurrentMana { get; set; } = 80f;
    private StaminaMeter _stamina = new(100f);

    /// <summary>Gets the stamina meter (ADR-033); mutate through the reference.</summary>
    public ref StaminaMeter Stamina => ref _stamina;

    /// <summary>Gets or sets the current stamina (the meter's value).</summary>
    public float CurrentStamina
    {
        get => _stamina.Current;
        set => _stamina.Current = value;
    }

    /// <summary>Gets or sets how many actions were refused for lack of stamina this session (ADR-033).</summary>
    public uint StaminaRefusals { get; set; }

    /// <summary>Gets or sets the exhaustion and refusal count last pushed to the client.</summary>
    public (bool Exhausted, uint Refusals) StaminaStatusSent { get; set; }
    public bool StatsDirty { get; set; }
    public bool LeveledUpPending { get; set; }
    public bool PersistenceDirty { get; set; }

    /// <summary>Gets or sets the status effect buffer version last sent to the owner (ADR-029 D9); max forces a send.</summary>
    public uint StatusSyncedVersion { get; set; } = uint.MaxValue;

    /// <summary>Gets or sets the derived status signature last sent to the owner; -1 forces a send.</summary>
    public int StatusSyncedDerived { get; set; } = -1;
    public bool InventoryDirty { get; set; }
    public int EatingSlot { get; set; } = -1;
    public uint EatingItemId { get; set; }
    public RestMode RestMode { get; set; }
    public int RestBedTileX { get; set; }
    public int RestBedTileY { get; set; }
    public BuildJob Build { get; } = new();

    /// <summary>Server-authoritative gold/diamond balances (in-memory until a persistence ADR lands).</summary>
    public Wallet Wallet { get; init; } = new(session.PlayerNetworkId);

    /// <summary>Diamond bad-luck protection counter.</summary>
    public LootPityState LootPity { get; set; }

    /// <summary>
    /// Gets or sets whether the player is dead and waiting to respawn (ADR-031): health stays at 0, and every action
    /// except a respawn request is refused until the player asks to respawn.
    /// </summary>
    public bool IsDead { get; set; }

    /// <summary>
    /// Gets or sets the oxygen left in seconds of diving (ADR-032 D11); NaN until the first water tick fills it.
    /// Not persisted: a player always enters the world with a full breath.
    /// </summary>
    public float OxygenSeconds { get; set; } = float.NaN;

    /// <summary>Gets or sets how the player moves through the water under them, as of the last tick.</summary>
    public SwimState SwimState { get; set; }

    /// <summary>Gets or sets the depth tier under the player, as of the last tick.</summary>
    public WaterDepthTier WaterTier { get; set; }

    /// <summary>Gets or sets the oxygen percent last sent to the owner; -1 forces a send.</summary>
    public int OxygenSyncedPercent { get; set; } = -1;

    /// <summary>Gets or sets the swim state and tier last sent to the owner, packed as <c>(state &lt;&lt; 8) | tier</c>.</summary>
    public int OxygenSyncedWater { get; set; } = -1;

    /// <summary>
    /// Spends <paramref name="cost"/> mana when available, marking stats dirty on spend.
    /// </summary>
    /// <param name="cost">Mana cost.</param>
    /// <returns><see langword="true"/> if the player had enough mana (or cost was non-positive); otherwise <see langword="false"/>.</returns>
    public bool TrySpendMana(float cost)
    {
        if (cost <= 0f)
        {
            return true;
        }

        if (this.CurrentMana < cost)
        {
            return false;
        }

        this.CurrentMana = MathF.Max(0f, this.CurrentMana - cost);
        this.StatsDirty = true;
        return true;
    }

    /// <summary>Restores up to <paramref name="amount"/> mana, returning whether any mana increased.</summary>
    public bool RestoreMana(float amount)
    {
        if (amount <= 0f || this.CurrentMana >= this.Stats.MaxMana)
        {
            return false;
        }

        this.CurrentMana = MathF.Min(this.Stats.MaxMana, this.CurrentMana + amount);
        return true;
    }

    /// <summary>Regenerates mana over <paramref name="deltaSeconds"/> using the player's derived regen rate.</summary>
    public void RegenerateMana(float deltaSeconds)
    {
        if (deltaSeconds > 0f && this.CurrentMana < this.Stats.MaxMana)
        {
            this.CurrentMana = MathF.Min(this.Stats.MaxMana, this.CurrentMana + (this.Stats.ManaRegenPerSecond * deltaSeconds));
        }
    }

    /// <summary>Restores up to <paramref name="amount"/> stamina, returning whether any stamina increased.</summary>
    public bool RestoreStamina(float amount)
    {
        if (amount <= 0f || this.CurrentStamina >= this.Stats.MaxStamina)
        {
            return false;
        }

        this.CurrentStamina = MathF.Min(this.Stats.MaxStamina, this.CurrentStamina + amount);
        return true;
    }

    /// <summary>Refills mana and stamina to their current maxima (e.g. respawn).</summary>
    public void RefillVitals()
    {
        this.CurrentMana = this.Stats.MaxMana;
        _stamina.Refill(this.Stats.MaxStamina);
    }

    /// <summary>Clamps current mana and stamina to the current derived maxima.</summary>
    public void ClampVitalsToStats()
    {
        this.CurrentMana = Math.Clamp(this.CurrentMana, 0f, this.Stats.MaxMana);
        _stamina.Current = Math.Clamp(_stamina.Current, 0f, this.Stats.MaxStamina);
    }

    /// <summary>Adds positive maximum mana/stamina growth to the current pools, clamped to the new maxima.</summary>
    public void ApplyVitalGrowth(float previousMaxMana, float previousMaxStamina)
    {
        this.CurrentMana = MathF.Min(this.Stats.MaxMana, this.CurrentMana + MathF.Max(0f, this.Stats.MaxMana - previousMaxMana));
        _stamina.Current = MathF.Min(this.Stats.MaxStamina, _stamina.Current + MathF.Max(0f, this.Stats.MaxStamina - previousMaxStamina));
    }

    /// <summary>Gets whether the player dealt or took combat damage within the last <paramref name="windowSeconds"/>.</summary>
    public bool IsInCombat(ulong currentTick, ushort tickRate, float windowSeconds = 6f) =>
        this.LastCombatDamageTick != 0UL &&
        (currentTick - this.LastCombatDamageTick) < (ulong)(tickRate * windowSeconds);
}
