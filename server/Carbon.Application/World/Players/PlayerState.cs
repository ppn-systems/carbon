// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Gear;
using Carbon.Application.World.Players.Pets;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Maps.Days;
using Carbon.Creatures.Pets;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Hydrology;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Progression.Quests;
using Carbon.Simulation.ECS;
using Carbon.Survival.Stamina;

namespace Carbon.Application.World.Players;

/// <summary>
/// Server-side state of one player in the world: session, entity, inventory, pending input, progression, stats,
/// survival and build state, wallet. Owned by <see cref="AuthoritativeWorld"/> and only touched under its lock.
/// </summary>
internal sealed class PlayerState
{
    public PlayerState(ConnectedPlayerSession session, Entity entity, CharacterRecord sourceCharacter, InventoryContainer inventory)
    {
        this.Session = session;
        this.Entity = entity;
        this.SourceCharacter = sourceCharacter;
        this.Quest = sourceCharacter.Quest;
        this.Home = sourceCharacter.Home;
        this.Inventory = inventory;
        this.Wallet = new(session.PlayerNetworkId);
        this.ForgetSent();
    }

    public ConnectedPlayerSession Session { get; set; }
    public Entity Entity { get; }
    public CharacterRecord SourceCharacter { get; set; }

    /// <summary>Gets or sets the place in the quest chain (ADR-107); the persistence snapshot writes it back.</summary>
    public CharacterQuest Quest { get; set; }

    /// <summary>Gets or sets the bed called home (ADR-139); the persistence snapshot writes it back.</summary>
    public CharacterHome Home { get; set; }

    /// <summary>Gets or sets the shrines used today (ADR-126); the persistence snapshot writes it back.</summary>
    public CharacterShrines Shrines { get; set; }

    /// <summary>Gets or sets the prayer in progress, or <see langword="null"/>.</summary>
    public Players.Activities.ShrinePrayer? Prayer { get; set; }

    /// <summary>Gets or sets the soak in a hot spring being counted (ADR-213), or <see langword="null"/>.</summary>
    public SpringSoak? Soak { get; set; }

    /// <summary>Gets or sets the journey being prepared (ADR-187), or <see langword="null"/>.</summary>
    public Players.Activities.PreparingJourney? Journey { get; set; }

    public InventoryContainer Inventory { get; }

    /// <summary>Forgets what the owner was last sent, so that all of it goes out again.</summary>
    public void ForgetSent()
    {
        this.LastClientTick = 0U;
        this.StatusSyncedVersion = uint.MaxValue;
        this.StatusSyncedDerived = -1;
        this.OxygenSyncedPercent = -1;
        this.OxygenSyncedWater = -1;
        this.StaminaStatusSent = default;
        this.ToldSeason = -1;
        this.KnowsWorld = false;
    }

    /// <summary>
    /// Gets or sets a value indicating whether the client has said that it draws this world (ADR-138): from then on it is
    /// told what belongs to the visit.
    /// </summary>
    public bool KnowsWorld { get; set; }

    public Vector2 PendingDirection { get; set; }
    public Vector2 LastSavedPosition { get; set; }
    public bool IsPendingSprint { get; set; }
    public bool IsPendingJump { get; set; }
    public uint LastClientTick { get; set; }
    public bool HasPendingInput { get; set; }
    public bool HasPendingAttack { get; set; }

    /// <summary>The hotbar slot of an attack that waits for the swing cooldown; -1 for an input not yet looked at.</summary>
    public int HeldAttackSlot { get; set; } = -1;

    /// <summary>The share of a tick the swing cooldowns so far still owe, so attack speed counts below a whole tick.</summary>
    public float AttackCooldownCarry { get; set; }

    /// <summary>Thorns damage not yet reflected, under one point.</summary>
    public float ThornsCarry { get; set; }
    public ulong PendingAttackTargetId { get; set; }
    public Vector2 PendingAttackAim { get; set; }
    public byte PendingAttackAbility { get; set; }
    public ulong PendingPickupLootId { get; set; }
    /// <summary>Gets or sets the last tick this player took or dealt combat damage (gates out-of-combat regeneration).</summary>
    public ulong LastCombatDamageTick { get; set; }

    /// <summary>Gets or sets the first tick at which the protection of ADR-124 is over; 0 when there is none.</summary>
    public ulong ProtectedUntilTick { get; set; }

    /// <summary>Gets or sets until when a blow on a held war banner is refused without saying so again.</summary>
    public ulong BannerRefusalQuietUntilTick { get; set; }

    /// <summary>Gets whether nothing but the player and the water can hurt them at <paramref name="currentTick"/>.</summary>
    public bool IsProtected(ulong currentTick) => currentTick < this.ProtectedUntilTick;

    /// <summary>Gets whether the character's one life ended and it only looks on (ADR-202 D11).</summary>
    public bool IsSpectator => this.SourceCharacter.IsLifeEnded;

    /// <summary>Gets whether nothing hurts this player at <paramref name="currentTick"/>: dead, past harm by an operator or a mode, or protected.</summary>
    public bool IsUnharmable(ulong currentTick) => this.IsDead || this.IsGodMode || this.IsCreative || this.IsProtected(currentTick);

    /// <summary>Gets or sets the tick a player who quit in combat leaves the world (ADR-124 D5); 0 while connected.</summary>
    public ulong LingerUntilTick { get; set; }

    /// <summary>Gets whether no connection drives this player any more and they only wait to leave.</summary>
    public bool IsLingering => this.LingerUntilTick != 0UL;

    /// <summary>Gets or sets whether this player leaves at once when the connection closes: kicked or banned.</summary>
    public bool MustLeaveAtOnce { get; set; }

    /// <summary>Gets or sets this player's place in a bout, a duel (ADR-084) or a guild war (ADR-097); <see langword="null"/> otherwise.</summary>
    public Players.Activities.BoutFighter? Bout { get; set; }

    /// <summary>Gets or sets the earliest tick at which lava takes its next share of this player (ADR-227 D8).</summary>
    public ulong NextLavaTick { get; set; }

    /// <summary>Gets or sets whether the next step of the world carries this player out of lava.</summary>
    public bool IsBoundAshore { get; set; }

    /// <summary>Gets or sets the last tick of the fire lava set on this player: a death by it is a death by lava.</summary>
    public ulong LavaFireUntilTick { get; set; }

    /// <summary>Gets or sets the earliest tick at which a subterranean floor trap may next trigger on this player (ADR-077).</summary>
    public long NextTrapTriggerTick { get; set; }

    /// <summary>Gets or sets the tick of the next lightning strike near this player; 0 outside a storm (ADR-091).</summary>
    public ulong NextStrikeTick { get; set; }

    /// <summary>Gets or sets the last tile X verified safe from subterranean floor hazards (ADR-077).</summary>
    public int LastSafeHazardTileX { get; set; } = int.MinValue;

    /// <summary>Gets or sets the last tile Y verified safe from subterranean floor hazards (ADR-077).</summary>
    public int LastSafeHazardTileY { get; set; } = int.MinValue;

    /// <summary>Gets or sets the cached blindness duration reduction from held/equipped light sources (ADR-052).</summary>
    public float BlindnessWard { get; set; }
    public ulong Power { get; set; } = 100UL;
    public ulong Potential { get; set; }

    /// <summary>Gets or sets the fraction of a party reward point not paid yet (ADR-101 D4).</summary>
    public double PartyRewardCarry { get; set; }
    public CharacterProgressionState Progression { get; } = new();

    /// <summary>Gets or sets the stat changes of this character's race from <c>races.json</c> (ADR-042).</summary>
    public StatBlock? RaceModifiers { get; set; }
    public uint CombatRollNonce { get; set; }

    /// <summary>Gets or sets the stable and the chosen pet (ADR-104).</summary>
    public PetRoster Pets { get; set; } = new();

    /// <summary>Gets the following pet's place in this world (ADR-104).</summary>
    public PetCompanion Companion { get; } = new();
    public DerivedCharacterStats Stats { get; set; } = new(100f, 80f, 100f, 2f, 1f, 1f);

    /// <summary>Gets the summed enchant lines of what the player wields and wears (ADR-052), recomputed with <see cref="Stats"/>.</summary>
    public ref readonly EnchantProfile Enchants => ref _enchants;

    /// <summary>Replaces <see cref="Enchants"/> (derived-stat recompute only).</summary>
    /// <param name="profile">New profile.</param>
    public void SetEnchants(in EnchantProfile profile) => _enchants = profile;

    /// <summary>Gets what the worn gems add to what this player's own kills pay (ADR-198), recomputed with <see cref="Stats"/>.</summary>
    public GearGains Gains { get; } = new();

    /// <summary>Gets or sets the gear <see cref="Stats"/> were last computed from.</summary>
    public GearSignature StatsGear { get => _statsGear; set => _statsGear = value; }

    /// <summary>Gets whether <see cref="StatsGear"/> is still what is held and worn.</summary>
    public bool IsStatsGearWorn => _statsGear.Fits(this);

    /// <summary>Gets or sets the gear of the look last sent to those nearby.</summary>
    public GearSignature LookGear { get => _lookGear; set => _lookGear = value; }

    /// <summary>Gets whether <see cref="LookGear"/> is still what is held and worn.</summary>
    public bool IsLookGearWorn => _lookGear.Fits(this);

    /// <summary>Gets or sets the seconds since the last Renewal Weave repair (ADR-052).</summary>
    public float MendSeconds { get; set; }
    public float CurrentMana { get; set; } = 80f;
    private StaminaMeter _stamina = new(100f);
    private EnchantProfile _enchants;
    private GearSignature _statsGear;
    private GearSignature _lookGear;

    /// <summary>Gets the stamina meter (ADR-033); mutate through the reference.</summary>
    public ref StaminaMeter Stamina => ref _stamina;

    /// <summary>Gets or sets the current stamina (the meter's value).</summary>
    public float CurrentStamina
    {
        get => _stamina.Current;
        set => _stamina.Sync(value, _stamina.IsExhausted);
    }

    /// <summary>Gets or sets how many actions were refused for lack of stamina this session (ADR-033).</summary>
    public uint StaminaRefusals { get; set; }

    /// <summary>Gets or sets the exhaustion and refusal count last pushed to the client.</summary>
    public (bool Exhausted, uint Refusals) StaminaStatusSent { get; set; }
    public bool IsStatsDirty { get; set; }
    public int LastStreamedChunkX { get; set; } = int.MinValue;
    public int LastStreamedChunkY { get; set; } = int.MinValue;
    public int LastCodexTileX { get; set; } = int.MinValue;
    public int LastCodexTileY { get; set; } = int.MinValue;

    /// <summary>Gets the player's Bestiary, World Atlas, Item Compendium, and Cosmetic Wardrobe state (ADR-079).</summary>
    public PlayerCodexState Codex { get; } = new();
    /// <summary>Gets or sets whether this session is temporarily invulnerable via <c>/god</c> (ephemeral, ADR-065).</summary>
    public bool IsGodMode { get; set; }

    /// <summary>Gets whether this player is currently in Creative Mode (ADR-078).</summary>
    public bool IsCreative => (this.SourceCharacter.Flags & Contracts.Common.Characters.CharacterTraits.CreativeMode) != 0;

    /// <summary>Gets whether this player is currently flying with no-clip in Creative Mode (ADR-078).</summary>
    public bool IsCreativeFlying =>
        (this.SourceCharacter.Flags & (Contracts.Common.Characters.CharacterTraits.CreativeMode | Contracts.Common.Characters.CharacterTraits.CreativeFlying)) ==
        (Contracts.Common.Characters.CharacterTraits.CreativeMode | Contracts.Common.Characters.CharacterTraits.CreativeFlying);
    public bool HasLeveledUpPending { get; set; }
    public bool IsPersistenceDirty { get; set; }

    /// <summary>Gets or sets the status effect buffer version last sent to the owner (ADR-029 D9); max forces a send.</summary>
    public uint StatusSyncedVersion { get; set; }

    /// <summary>Gets or sets the derived status signature last sent to the owner; -1 forces a send.</summary>
    public int StatusSyncedDerived { get; set; }
    public bool IsInventoryDirty { get; set; }

    /// <summary>
    /// Flags the player for saving. The record is built once, by the next save that collects them (audit ALLOC-13), or when
    /// they leave first.
    /// </summary>
    public void MarkDirty(bool inventoryChanged)
    {
        if (inventoryChanged)
        {
            this.IsInventoryDirty = true;
        }

        this.IsPersistenceDirty = true;
    }

    public int EatingSlot { get; set; } = -1;

    /// <summary>Gets or sets the last act the others were told (ADR-135).</summary>
    public PlayerActMemory LastAct { get; set; }

    /// <summary>The season this player was last told in this world (ADR-109); -1 before the first update.</summary>
    public int ToldSeason { get; set; }

    /// <summary>Gets or sets whether the pending attack input was pressed in a town, where only some items act.</summary>
    public bool PendingAttackInTown { get; set; }
    public uint EatingItemId { get; set; }
    public RestMode RestMode { get; set; }

    /// <summary>Gets or sets where the player stands with sleeping until dawn, as they were last told (ADR-200 D5).</summary>
    public NightSleepState NightSleep { get; set; }

    /// <summary>Gets or sets the tick at which the player asked to sleep until dawn.</summary>
    public ulong DozedSinceTick { get; set; }

    /// <summary>Gets or sets what was last told of this player's rest (ADR-206 D4).</summary>
    public Players.Activities.ToldRest ToldRest { get; set; }

    /// <summary>Gets or sets the anchor of the bed slept in; meaningless unless sleeping.</summary>
    public int RestBedTileX { get; set; }
    public int RestBedTileY { get; set; }
    public int RestRoomRevision { get; set; } = -1;
    public int RestRoomBedX { get; set; }
    public int RestRoomBedY { get; set; }
    public bool RestIsBedroom { get; set; }
    public BuildJob Build { get; } = new();

    private FishingLine _fishing;

    /// <summary>Gets the running cast (ADR-083); never persisted. Mutate through the reference.</summary>
    public ref FishingLine Fishing => ref _fishing;

    /// <summary>Server-authoritative gold/diamond balances (in-memory until a persistence ADR lands).</summary>
    public Wallet Wallet { get; init; }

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

    /// <summary>Gets or sets the seconds sailed since the last wear of a boat (ADR-094 D4).</summary>
    public float BoatMovingSeconds { get; set; }

    /// <summary>Gets or sets the seconds ridden since the last wear of a mount (ADR-105 D7).</summary>
    public float MountMovingSeconds { get; set; }

    /// <summary>Gets or sets the depth tier under the player, as of the last tick.</summary>
    public WaterDepthTier WaterTier { get; set; }

    /// <summary>Gets or sets the oxygen percent last sent to the owner; -1 forces a send.</summary>
    public int OxygenSyncedPercent { get; set; }

    /// <summary>Gets or sets the swim state and tier last sent to the owner, packed as <c>(state &lt;&lt; 8) | tier</c>.</summary>
    public int OxygenSyncedWater { get; set; }

    /// <summary>Gets whether <see cref="TrySpendMana"/> would take <paramref name="cost"/>.</summary>
    /// <param name="cost">Mana cost.</param>
    /// <returns><see langword="true"/> if the player can pay.</returns>
    public bool HasMana(float cost) => this.IsCreative || cost <= 0f || this.CurrentMana >= cost;

    /// <summary>
    /// Spends <paramref name="cost"/> mana when available, marking stats dirty on spend.
    /// </summary>
    /// <param name="cost">Mana cost.</param>
    /// <returns><see langword="true"/> if the player had enough mana (or cost was non-positive); otherwise <see langword="false"/>.</returns>
    public bool TrySpendMana(float cost)
    {
        if (this.IsCreative)
        {
            this.CurrentMana = this.Stats.MaxMana;
            return true;
        }

        if (cost <= 0f)
        {
            return true;
        }

        if (!this.HasMana(cost))
        {
            return false;
        }

        this.CurrentMana = MathF.Max(0f, this.CurrentMana - cost);
        this.IsStatsDirty = true;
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

    /// <summary>Regenerates mana over <paramref name="deltaSeconds"/> at the player's derived regen rate.</summary>
    public void RegenerateMana(float deltaSeconds)
    {
        if (deltaSeconds > 0f && this.CurrentMana < this.Stats.MaxMana)
        {
            this.CurrentMana = MathF.Min(this.Stats.MaxMana, this.CurrentMana + (this.Stats.ManaRegenPerSecond * deltaSeconds));
        }
    }

    /// <summary>Restores up to <paramref name="amount"/> stamina, returning whether any stamina increased.</summary>
    public bool RestoreStamina(float amount) =>
        _stamina.Restore(amount, this.Stats.MaxStamina);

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
        _stamina.Sync(Math.Clamp(_stamina.Current, 0f, this.Stats.MaxStamina), _stamina.IsExhausted);
    }

    /// <summary>Adds positive maximum mana/stamina growth to the current pools, clamped to the new maxima.</summary>
    public void ApplyVitalGrowth(float previousMaxMana, float previousMaxStamina)
    {
        this.CurrentMana = MathF.Min(this.Stats.MaxMana, this.CurrentMana + MathF.Max(0f, this.Stats.MaxMana - previousMaxMana));
        _stamina.Sync(
            MathF.Min(this.Stats.MaxStamina, _stamina.Current + MathF.Max(0f, this.Stats.MaxStamina - previousMaxStamina)),
            _stamina.IsExhausted);
    }

    /// <summary>Gets whether the player dealt or took combat damage within the last <paramref name="windowSeconds"/>.</summary>
    public bool IsInCombat(ulong currentTick, ushort tickRate, float windowSeconds = 6f) =>
        this.LastCombatDamageTick != 0UL &&
        (currentTick - this.LastCombatDamageTick) < (ulong)(tickRate * windowSeconds);
}
