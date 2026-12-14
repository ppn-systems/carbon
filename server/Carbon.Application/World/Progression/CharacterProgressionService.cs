// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Application.World.Players;
using Carbon.Combat.Damage;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Data.Registry;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Progression.Characters;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Items.Catalog.Tools;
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
    private readonly Func<ItemRules> _itemRules;
    private readonly Func<ulong> _currentTick;
    private readonly IGameplayEntropy _entropy;
    private readonly Action<PlayerState> _markCharacterDirty;
    private readonly Action<PlayerState> _queueWalletSync;
    private readonly HashSet<ushort> _casterArchetypes;
    private readonly Func<DefinitionRegistry<ushort, SkillDefinition>> _skills;
    private ProgressionConfig _config;

    /// <summary>Initializes a new instance of the <see cref="CharacterProgressionService"/> class.</summary>
    /// <param name="simulation">World simulation (player health components).</param>
    /// <param name="config">Initial progression tuning.</param>
    /// <param name="monsters">Monster catalog (casters are monsters with a spell attack).</param>
    /// <param name="itemRules">Returns the current item rules (gear stats).</param>
    /// <param name="currentTick">Returns the current tick (wallet ledger).</param>
    /// <param name="markCharacterDirty">Queues a character for persistence.</param>
    /// <param name="queueWalletSync">Queues a wallet sync after a paid reset.</param>
    /// <param name="entropy">Secret roll key source for evasion rolls (ADR-026).</param>
    /// <param name="skills">Optional skill registry accessor (defaults to embedded skills).</param>
    public CharacterProgressionService(
        WorldSimulation simulation,
        ProgressionConfig config,
        MonsterCatalog monsters,
        Func<ItemRules> itemRules,
        Func<ulong> currentTick,
        Action<PlayerState> markCharacterDirty,
        Action<PlayerState> queueWalletSync,
        IGameplayEntropy entropy,
        Func<DefinitionRegistry<ushort, SkillDefinition>>? skills = null)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        ArgumentNullException.ThrowIfNull(monsters);
        _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
        _currentTick = currentTick ?? throw new ArgumentNullException(nameof(currentTick));
        _markCharacterDirty = markCharacterDirty ?? throw new ArgumentNullException(nameof(markCharacterDirty));
        _queueWalletSync = queueWalletSync ?? throw new ArgumentNullException(nameof(queueWalletSync));
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _casterArchetypes = BuildCasterArchetypes(monsters);
        _skills = skills ?? (static () => SkillBookCatalog.Embedded);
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
        const ushort effectiveLevel = ushort.MaxValue;
        DerivedCharacterStats stats = CharacterStatCalculator.Compute(
            _itemRules(),
            this.Config,
            effectiveLevel,
            state.Inventory,
            state.Session.SelectedHotbarSlot,
            state.Progression,
            state.RaceModifiers);
        state.Stats = stats;
        ItemRules itemRules = _itemRules();
        state.SetEnchants(EnchantProfile.Sum(itemRules, state.Inventory, state.Session.SelectedHotbarSlot, effectiveLevel));
        state.BlindnessWard = StatusEffects.StatusDurationWard.ResolveBlindnessReduction(
            state.Inventory,
            state.Session.SelectedHotbarSlot,
            itemRules.Items);
        byte heldTier = ToolUsagePolicy.GetWieldable(
                _itemRules(),
                state.Session.SelectedHotbarSlot < state.Inventory.Capacity
                    ? state.Inventory.GetSlot(state.Session.SelectedHotbarSlot)
                    : ItemSlot.Empty,
                effectiveLevel) is { IsEmpty: false } held && _itemRules().Items.TryGet(held.ItemId, out ItemArchetype? heldDef)
            ? heldDef.HarvestTier
            : (byte)0;
        if (state.Session.SelectedHarvestTier != heldTier)
        {
            state.Session = state.Session with { SelectedHarvestTier = heldTier };
        }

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

        uint currentSteps = state.Progression.GetAttribute(attribute);
        ulong cost = this.Config.AttributeCost.ComputeBatchCost(currentSteps, requested);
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
    public OpStatus TryStartSkillTraining(PlayerState state, ushort skillId, long utcNowMs)
    {
        ArgumentNullException.ThrowIfNull(state);
        CharacterProgressionState prog = state.Progression;
        if (prog.IsTrainingSkill)
        {
            return OpStatus.Conflict;
        }

        if (!_skills().TryGet(skillId, out SkillDefinition? skillDef))
        {
            return OpStatus.Invalid;
        }

        if (!SkillCatalog.CanRaceAccessSkill(
            skillDef,
            state.SourceCharacter.Look.RaceId,
            1,
            state.SourceCharacter.Class,
            state.SourceCharacter.Flags,
            prog.UnlockedSkillMask))
        {
            return OpStatus.Forbidden;
        }

        byte curRank = prog.GetSkillRank(skillId);
        if (curRank >= skillDef.MaxRank)
        {
            return OpStatus.Conflict;
        }

        byte targetRank = (byte)(curRank + 1);
        if (!this.Config.SkillTraining.TryGetScaled(targetRank, skillDef.TrainingTier, out ulong reqPower, out ulong tnCost, out int durationSec, out _, out _))
        {
            return OpStatus.Invalid;
        }

        if (!state.IsCreative && state.Power < reqPower)
        {
            return OpStatus.Forbidden;
        }

        if (!state.IsCreative && state.Potential < tnCost)
        {
            return OpStatus.Conflict;
        }

        if (!state.IsCreative)
        {
            state.Potential -= tnCost;
        }

        prog.SetTraining(skillId, targetRank, utcNowMs + (durationSec * 1000L));
        state.IsStatsDirty = true;
        _markCharacterDirty(state);
        return OpStatus.Ok;
    }

    /// <summary>Completes the currently active timed skill training immediately by spending Diamonds (ADR-080).</summary>
    public OpStatus TrySkipSkillTraining(PlayerState state, long utcNowMs)
    {
        ArgumentNullException.ThrowIfNull(state);
        CharacterProgressionState prog = state.Progression;
        if (!prog.IsTrainingSkill)
        {
            return OpStatus.Conflict;
        }

        if (utcNowMs < prog.TrainingFinishUtcMs && !state.IsCreative)
        {
            byte tier = _skills().TryGet(prog.TrainingSkillId, out SkillDefinition? skillDef) ? skillDef.TrainingTier : (byte)1;
            int diamonds = this.Config.SkillTraining.ComputeRemainingSkipDiamonds(
                prog.TrainingTargetRank,
                tier,
                prog.TrainingFinishUtcMs - utcNowMs);
            if (diamonds > 0)
            {
                if (!state.Wallet.TrySpend(CurrencyKind.Diamond, diamonds, CurrencyReason.SkillTrainingSkip, _currentTick()).IsOk)
                {
                    return OpStatus.Conflict;
                }

                _queueWalletSync(state);
            }
        }

        _ = this.CompleteTraining(state);
        return OpStatus.Ok;
    }

    /// <summary>Cancels the currently active timed skill training (ADR-080).</summary>
    public OpStatus TryCancelSkillTraining(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!state.Progression.IsTrainingSkill)
        {
            return OpStatus.Conflict;
        }

        state.Progression.ClearTraining();
        state.IsStatsDirty = true;
        _markCharacterDirty(state);
        return OpStatus.Ok;
    }

    /// <summary>Zero-allocation check completing expired timed skill training on login or server tick (ADR-080).</summary>
    public bool TickSkillTraining(PlayerState state, long utcNowMs)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Progression.IsTrainingSkill &&
               utcNowMs >= state.Progression.TrainingFinishUtcMs &&
               this.CompleteTraining(state);
    }

    private bool CompleteTraining(PlayerState state)
    {
        CharacterProgressionState prog = state.Progression;
        ushort skillId = prog.TrainingSkillId;
        byte targetRank = prog.TrainingTargetRank;
        prog.ClearTraining();

        if (skillId == 0 || targetRank == 0 || !_skills().TryGet(skillId, out SkillDefinition? skillDef))
        {
            state.IsStatsDirty = true;
            _markCharacterDirty(state);
            return false;
        }

        byte nextRank = Math.Clamp(targetRank, (byte)1, skillDef.MaxRank);
        if (prog.GetSkillRank(skillId) < nextRank)
        {
            prog.SetSkillRank(skillId, nextRank);
            if (nextRank == 1 && !skillDef.IsPassive)
            {
                _ = prog.TryAutoAssignSkill(skillId);
            }

            this.ApplyAllocationChange(state);
            return true;
        }

        state.IsStatsDirty = true;
        _markCharacterDirty(state);
        return true;
    }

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
            if (!_skills().TryGet(skillId, out SkillDefinition? equipDef) || equipDef.IsPassive)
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

    /// <summary>Attribute allocation is permanent under ADR-080 (respec retired).</summary>
    public OpStatus TryResetAttributes(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return OpStatus.Invalid;
    }

    /// <summary>Over-budget refunds are retired under Potential-based allocation (ADR-080).</summary>
    public bool RefundIfOverBudget(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return false;
    }

    /// <summary>Over-budget refunds are retired under Potential-based allocation (ADR-080).</summary>
    public bool RefundIfOverBudget(int level, CharacterProgressionState progression)
    {
        ArgumentNullException.ThrowIfNull(progression);
        _ = level;
        return false;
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
        ulong tick = _currentTick();
        if (CombatRoll.Roll(
            config.GetEvasionChance(in stats, attackerLevel),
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

    /// <summary>A caster's spells and bolts are magical; everything else a monster does is physical (ADR-021 D4).</summary>
    /// <param name="attackerArchetypeId">Attacking monster archetype.</param>
    /// <param name="kind">Attack kind.</param>
    /// <returns>The damage kind.</returns>
    public DamageKind ResolveMonsterDamageKind(ushort attackerArchetypeId, AttackKind kind) =>
        kind is AttackKind.Spell or AttackKind.Projectile && _casterArchetypes.Contains(attackerArchetypeId)
            ? DamageKind.Magical
            : DamageKind.Physical;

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
            foreach (AttackProfileDefinition attack in def.Attacks)
            {
                if (attack.Kind == AttackKind.Spell)
                {
                    _ = casters.Add(def.ArchetypeId);
                    break;
                }
            }
        }

        return casters;
    }
}
