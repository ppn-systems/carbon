// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Application.World.Players;
using Carbon.Combat.Damage;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Growth;
using Carbon.Creatures.Definitions;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Progression.Characters;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Progression.Skills;
using Carbon.Progression.Config;

namespace Carbon.Application.World.Progression;

/// <summary>
/// Character progression on the server (ADR-021, extracted per audit SOLID-1): derived stats from
/// <c>progression.json</c>, attribute allocation and paid reset, over-budget refunds, and how a monster hit on a player
/// resolves (damage kind, deterministic dodge, mitigation). Called only under the world lock.
/// </summary>
internal sealed class CharacterProgressionService
{
    private readonly WorldSimulation _simulation;
    private readonly WorldTables _tables;
    private readonly IWorldClock _clock;
    private readonly IGameplayEntropy _entropy;
    private readonly Action<PlayerState> _markCharacterDirty;
    private readonly Action<PlayerState> _queueWalletSync;
    private readonly HashSet<ushort> _casterArchetypes;
    private readonly SkillTrainingService _skillTraining;
    private ProgressionConfig _config;

    /// <summary>Initializes a new instance of the <see cref="CharacterProgressionService"/> class.</summary>
    /// <param name="simulation">World simulation (player health components).</param>
    /// <param name="config">Initial progression tuning.</param>
    /// <param name="monsters">Monster catalog (casters are monsters with a spell attack).</param>
    /// <param name="tables">The tables as they are when read.</param>
    /// <param name="clock">The world clock.</param>
    /// <param name="markCharacterDirty">Queues a character for persistence.</param>
    /// <param name="queueWalletSync">Queues a wallet sync after a paid reset.</param>
    /// <param name="entropy">Secret roll key source for evasion rolls (ADR-026).</param>
    public CharacterProgressionService(
        WorldSimulation simulation,
        ProgressionConfig config,
        MonsterCatalog monsters,
        WorldTables tables,
        IWorldClock clock,
        Action<PlayerState> markCharacterDirty,
        Action<PlayerState> queueWalletSync,
        IGameplayEntropy entropy)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        ArgumentNullException.ThrowIfNull(monsters);
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _markCharacterDirty = markCharacterDirty ?? throw new ArgumentNullException(nameof(markCharacterDirty));
        _queueWalletSync = queueWalletSync ?? throw new ArgumentNullException(nameof(queueWalletSync));
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _casterArchetypes = BuildCasterArchetypes(monsters);
        _skillTraining = new SkillTrainingService(
            () => this.Config,
            _tables,
            _clock,
            _markCharacterDirty,
            _queueWalletSync,
            this.ApplyAllocationChange);
    }

    /// <summary>Gets the progression tuning currently in use.</summary>
    public ProgressionConfig Config
    {
        get => Volatile.Read(ref _config);
        private set => Volatile.Write(ref _config, value);
    }

    /// <summary>
    /// Switches to a new tuning (hot reload) and re-evaluates <paramref name="players"/>: levels are clamped to the new
    /// cap, allocations the new budget no longer covers are refunded, and derived stats are recomputed.
    /// </summary>
    /// <param name="config">New tuning, or <see langword="null"/> to keep the current one (no-op).</param>
    /// <param name="players">Connected players.</param>
    public void Reconfigure(ProgressionConfig? config, IEnumerable<PlayerState> players)
    {
        ArgumentNullException.ThrowIfNull(players);
        if (config is null)
        {
            return;
        }

        this.Config = config;
        foreach (PlayerState state in players)
        {
            this.RecomputeDerivedStats(state);
            state.IsStatsDirty = true;
        }
    }

    /// <summary>Recomputes <see cref="PlayerState.Stats"/> and clamps current health, mana and stamina to the new maxima.</summary>
    /// <param name="state">Player.</param>
    public void RecomputeDerivedStats(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        this.RecomputeDerivedStats(state, state.Session.SelectedHotbarSlot);
    }

    /// <summary>
    /// Takes <paramref name="hotbarSlot"/> into the hand (<see cref="TakeIntoHand"/>) and recomputes.
    /// </summary>
    /// <param name="state">Player.</param>
    /// <param name="hotbarSlot">The selected slot.</param>
    public void RecomputeDerivedStats(PlayerState state, byte hotbarSlot)
    {
        ArgumentNullException.ThrowIfNull(state);
        this.TakeIntoHand(state, hotbarSlot);
        ItemRules itemRules = _tables.ItemRules;
        DerivedCharacterStats stats = CharacterStatCalculator.Compute(
            itemRules,
            this.Config,
            state.Inventory,
            state.Session.SelectedHotbarSlot,
            state.Progression,
            state.RaceModifiers);
        state.Stats = stats;
        state.StatsGear = GearSignature.Of(state);
        state.SetEnchants(EnchantProfile.Sum(itemRules, state.Inventory, state.Session.SelectedHotbarSlot));
        state.Gains.Follow(itemRules.Gems.Sum(itemRules, state.Inventory, state.Session.SelectedHotbarSlot));
        state.BlindnessWard = StatusEffects.StatusDurationWard.ResolveBlindnessReduction(
            state.Inventory,
            state.Session.SelectedHotbarSlot,
            itemRules.Items);
        if (_simulation.Entities.HasHealth(state.Entity))
        {
            HealthComponent hp = _simulation.Entities.GetHealth(state.Entity);
            // A dead player stays at 0 until they respawn (ADR-031); otherwise never drop below 1 on a recompute.
            HealthComponent target = state.IsDead ? hp : new HealthComponent(MathF.Max(1f, hp.Current), hp.Max);
            _simulation.Entities.SetHealth(state.Entity, HealthMath.WithMax(in target, stats.MaxHealth, preserveDead: state.IsDead));
            _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        }

        state.ClampVitalsToStats();
    }

    /// <summary>
    /// Takes <paramref name="hotbarSlot"/> into the hand with the tier of the tool it holds (0 for an empty slot or no
    /// tool), and computes no stats: for a change that the next tick's gear check recomputes for.
    /// </summary>
    /// <param name="state">Player.</param>
    /// <param name="hotbarSlot">The selected slot.</param>
    public void TakeIntoHand(PlayerState state, byte hotbarSlot)
    {
        ArgumentNullException.ThrowIfNull(state);
        byte heldTier = hotbarSlot < state.Inventory.Capacity &&
            state.Inventory.GetSlot(hotbarSlot) is { IsEmpty: false } held &&
            _tables.ItemRules.Items.TryGet(held.ItemId, out ItemArchetype? heldDef)
            ? heldDef.HarvestTier
            : (byte)0;
        if (state.Session.SelectedHotbarSlot != hotbarSlot || state.Session.SelectedHarvestTier != heldTier)
        {
            state.Session = state.Session with { SelectedHotbarSlot = hotbarSlot, SelectedHarvestTier = heldTier };
        }
    }

    /// <summary>
    /// Purchases <paramref name="requested"/> upgrade steps on <paramref name="attribute"/> by spending Potential (TN, ADR-080).
    /// </summary>
    public OpStatus TryAllocateAttribute(PlayerState state, PrimaryAttributeId attribute, ushort requested)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (this.Config.Attributes.Get(attribute) is null)
        {
            return OpStatus.Invalid;
        }

        if (requested is 0 or > 1000)
        {
            return OpStatus.Invalid;
        }

        AttributeCostConfig costCurve = this.Config.AttributeSteps.GetAttributeCost(attribute);
        uint currentSteps = state.Progression.GetAttribute(attribute);
        uint remaining = this.Config.AttributeSteps.GetRemainingSteps(attribute, currentSteps, state.Power);
        if (remaining == 0U || requested > remaining)
        {
            return OpStatus.Conflict;
        }

        ulong cost = costCurve.ComputeBatchCost(currentSteps, requested);
        if (state.Potential < cost)
        {
            return OpStatus.Conflict;
        }

        state.Potential -= cost;
        state.Progression.AddAttribute(attribute, requested);
        this.ApplyAllocationChange(state);
        return OpStatus.Ok;
    }

    /// <summary>
    /// Direct skill allocation in [E] is retired (ADR-080): skills are trained at a Skill Master NPC or via Skill Scrolls.
    /// </summary>
    public OpStatus TryAllocateSkill(PlayerState state, ushort skillId, int requested)
    {
        ArgumentNullException.ThrowIfNull(state);
        _ = skillId;
        _ = requested;
        return OpStatus.Forbidden;
    }

    /// <summary>Begins timed training of the next rank of <paramref name="skillId"/> by spending Potential (ADR-080).</summary>
    public OpStatus TryStartSkillTraining(PlayerState state, ushort skillId, long utcNowMs) =>
        _skillTraining.TryStartSkillTraining(state, skillId, utcNowMs);

    /// <summary>Completes the currently active timed skill training immediately by spending Diamonds (ADR-080).</summary>
    public OpStatus TrySkipSkillTraining(PlayerState state, long utcNowMs) =>
        _skillTraining.TrySkipSkillTraining(state, utcNowMs);

    /// <summary>Cancels the currently active timed skill training (ADR-080).</summary>
    public OpStatus TryCancelSkillTraining(PlayerState state) =>
        _skillTraining.TryCancelSkillTraining(state);

    /// <summary>Zero-allocation check completing expired timed skill training on login or server tick (ADR-080).</summary>
    public bool TickSkillTraining(PlayerState state, long utcNowMs) =>
        _skillTraining.TickSkillTraining(state, utcNowMs);

    /// <summary>Shortens an active timed skill training by <paramref name="trimSeconds"/> on a singleplayer kill.</summary>
    public bool TryShortenSkillTraining(PlayerState state, long trimSeconds, long utcNowMs) =>
        _skillTraining.TryShortenTraining(state, trimSeconds, utcNowMs);

    /// <summary>Assigns a learned active skill to a skill bar slot, or clears the slot with skill id 0 (ADR-048).</summary>
    /// <param name="state">Player.</param>
    /// <param name="slotIndex">Bar slot, already checked to be below <see cref="CharacterProgressionState.MaxEquippedSkillSlots"/>.</param>
    /// <param name="skillId">Active skill to equip, or 0 to clear.</param>
    /// <returns>The outcome.</returns>
    public OpStatus TryEquipSkill(PlayerState state, byte slotIndex, ushort skillId)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (skillId != 0)
        {
            if (!_tables.Skills.TryGet(skillId, out SkillDefinition? equipDef) || equipDef.IsPassive)
            {
                return OpStatus.Invalid;
            }

            if (state.Progression.GetSkillRank(skillId) == 0)
            {
                return OpStatus.Forbidden;
            }
        }

        state.Progression.SetEquippedSkill(slotIndex, skillId);
        state.IsStatsDirty = true;
        _markCharacterDirty(state);
        return OpStatus.Ok;
    }

    /// <summary>
    /// Resets all 9 direct primary attributes to <c>0</c> and refunds 100% of spent Potential (<c>TN</c>) using
    /// 128-bit saturating arithmetic, preserving <c>Power</c> (<c>SM</c>), learned skills, equipped skill slots, and
    /// active timed training (ADR-081). Refuses with <see cref="OpStatus.Conflict"/> when no attribute steps are allocated.
    /// </summary>
    public OpStatus TryResetAttributes(PlayerState state, out ulong refundedPotential)
    {
        ArgumentNullException.ThrowIfNull(state);
        refundedPotential = 0UL;
        if (state.Progression.GetTotalSpentAttributePoints() == 0)
        {
            return OpStatus.Conflict;
        }

        ulong refund = this.Config.AttributeSteps.ComputeTotalSpentPotential(state.Progression.AttributePoints);
        ClearAttributes(state.Progression);
        UInt128 nextPotential = (UInt128)state.Potential + refund;
        state.Potential = nextPotential >= ulong.MaxValue ? ulong.MaxValue : (ulong)nextPotential;
        refundedPotential = refund;
        this.ApplyAllocationChange(state);
        return OpStatus.Ok;
    }

    /// <summary>
    /// Resolves a monster hit of <paramref name="rawDamage"/> on <paramref name="victim"/>: a deterministic dodge roll
    /// against the attacker's level, then <see cref="CombatDamage.TryResolve{TMitigation}"/> with the player's defense or
    /// magic resist (ADR-021 §4, audit DOM-1). An invulnerable victim avoids the hit like a dodge.
    /// </summary>
    /// <param name="victim">Player hit.</param>
    /// <param name="rawDamage">Damage before mitigation.</param>
    /// <param name="kind">Damage kind.</param>
    /// <param name="attackerLevel">Attacker level.</param>
    /// <param name="avoided">Whether the hit was dodged or refused (then the result is 0).</param>
    /// <returns>Damage to apply.</returns>
    public float ResolveIncomingDamage(PlayerState victim, float rawDamage, DamageKind kind, int attackerLevel, out bool avoided)
    {
        ArgumentNullException.ThrowIfNull(victim);
        ProgressionConfig config = this.Config;
        DerivedCharacterStats stats = victim.Stats;
        ulong tick = _clock.CurrentTick;
        if (CombatRoll.Roll(
            config.Mitigation.GetEvasionChance(in stats, attackerLevel),
            _entropy.KeyAt(tick),
            CombatRoll.EvasionDomain,
            tick,
            victim.Session.PlayerNetworkId,
            ++victim.CombatRollNonce))
        {
            avoided = true;
            return 0f;
        }

        ProgressionDamageMitigation mitigation = new(config, stats, kind, attackerLevel);
        avoided = !CombatDamage.TryResolve(_simulation, victim.Entity, rawDamage, in mitigation, out float dealt);
        return avoided ? 0f : dealt;
    }

    /// <summary>The damage kind of a monster's blow (<see cref="MonsterDamageKind"/>).</summary>
    /// <param name="attackerArchetypeId">Attacking monster archetype.</param>
    /// <param name="kind">Attack kind.</param>
    /// <returns>The damage kind.</returns>
    public DamageKind ResolveMonsterDamageKind(ushort attackerArchetypeId, AttackKind kind) =>
        MonsterDamageKind.Of(_casterArchetypes.Contains(attackerArchetypeId), kind);

    /// <summary>Sets every attribute allocation to 0.</summary>
    /// <param name="progression">Allocations.</param>
    public static void ClearAttributes(CharacterProgressionState progression)
    {
        ArgumentNullException.ThrowIfNull(progression);
        for (int i = 0; i < CharacterProgressionState.MaxAttributeSlots; i++)
        {
            progression.SetAttribute((PrimaryAttributeId)i, 0);
        }
    }

    /// <summary>
    /// Recomputes stats after an allocation change. Raised maxima grant the difference (a Vitality point heals the HP it
    /// adds); lowered maxima clamp the current values.
    /// </summary>
    private void ApplyAllocationChange(PlayerState state)
    {
        (float Health, float Mana, float Stamina) previousMax = VitalPools.Capture(state);
        this.RecomputeDerivedStats(state);
        VitalPools.AddGrowth(_simulation, state, previousMax);
        state.IsStatsDirty = true;
        _markCharacterDirty(state);
    }

    private static HashSet<ushort> BuildCasterArchetypes(MonsterCatalog catalog)
    {
        HashSet<ushort> casters = [];
        foreach (MonsterDefinition def in catalog.Definitions)
        {
            if (def.Casts)
            {
                _ = casters.Add(def.ArchetypeId);
            }
        }

        return casters;
    }
}
