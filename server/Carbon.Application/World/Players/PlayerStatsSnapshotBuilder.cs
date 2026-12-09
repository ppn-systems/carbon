// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Progression;
using Carbon.Combat.Cooldowns;
using Carbon.Contracts.Entities;
using Carbon.Data.Registry;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Progression.Skills;
using Carbon.Progression.Serialization;

namespace Carbon.Application.World.Players;

/// <summary>
/// Builds what a player's stats sync carries: vitals, level, unspent points, progression, needs, and the cooldowns still
/// running. Called only under the world lock.
/// </summary>
internal sealed class PlayerStatsSnapshotBuilder
{
    private readonly WorldSimulation _simulation;
    private readonly CharacterProgressionService _progression;
    private readonly NeedsService _needs;
    private readonly Func<ulong> _currentTick;
    private readonly ushort _tickRate;
    private readonly Func<DefinitionRegistry<ushort, SkillDefinition>> _skills;

    /// <summary>Initializes a new instance of the <see cref="PlayerStatsSnapshotBuilder"/> class.</summary>
    /// <param name="simulation">World simulation (health components and cooldown trackers).</param>
    /// <param name="progression">Progression tuning (XP curve and stat point budget).</param>
    /// <param name="needs">Survival needs (their snapshot rides along).</param>
    /// <param name="currentTick">Returns the current tick (cooldowns remaining).</param>
    /// <param name="tickRate">Fixed simulation tick rate (ticks to seconds).</param>
    /// <param name="skills">Optional skill registry accessor (defaults to embedded skills).</param>
    public PlayerStatsSnapshotBuilder(
        WorldSimulation simulation,
        CharacterProgressionService progression,
        NeedsService needs,
        Func<ulong> currentTick,
        ushort tickRate,
        Func<DefinitionRegistry<ushort, SkillDefinition>>? skills = null)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _progression = progression ?? throw new ArgumentNullException(nameof(progression));
        _needs = needs ?? throw new ArgumentNullException(nameof(needs));
        _currentTick = currentTick ?? throw new ArgumentNullException(nameof(currentTick));
        _tickRate = tickRate;
        _skills = skills ?? (static () => SkillBookCatalog.Embedded);
    }

    /// <summary>Builds the stats snapshot of <paramref name="state"/>.</summary>
    /// <param name="state">Player.</param>
    /// <param name="clearLevelUpPending">Whether reading the pending level-up flag also clears it.</param>
    /// <returns>The snapshot.</returns>
    public PlayerStatsSnapshot Build(PlayerState state, bool clearLevelUpPending)
    {
        HealthComponent hp = _simulation.Entities.HasHealth(state.Entity)
            ? _simulation.Entities.GetHealth(state.Entity)
            : new HealthComponent(100f, state.Stats.MaxHealth);
        uint xpNext = _progression.Config.GetXpToNextLevel(state.Level);
        bool leveledUp = state.HasLeveledUpPending;
        if (clearLevelUpPending)
        {
            state.HasLeveledUpPending = false;
        }

        ushort unspentStats = _progression.Config.GetUnspentStatPoints(state.Level, state.Progression);
        ushort unspentSkills = CharacterProgressionPolicy.GetUnspentSkillPoints(state.Level, state.Progression);
        byte[] progBlob = CharacterProgressionBinaryCodec.GetOrSerializeShared(state.Progression);

        return new PlayerStatsSnapshot(
            state.Level,
            state.Experience,
            xpNext,
            hp.Current,
            hp.Max,
            state.CurrentMana,
            state.Stats.MaxMana,
            state.CurrentStamina,
            state.Stats.MaxStamina,
            state.Stats.Defense,
            leveledUp,
            state.SourceCharacter.Flags,
            state.Progression.UnlockedSkillMask,
            unspentStats,
            unspentSkills,
            progBlob,
            _needs.BuildSnapshot(state.Entity, state.RestMode),
            state.Progression.GetOrSerializeEquippedSkillsShared());
    }

    /// <summary>Appends the action lock and every skill cooldown still running on <paramref name="state"/> to <paramref name="sink"/>.</summary>
    /// <param name="state">Player.</param>
    /// <param name="sink">Receives the running cooldowns.</param>
    public void CollectCooldowns(PlayerState state, List<CooldownEntry> sink)
    {
        if (!_simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(state.Entity, out CooldownTracker? tracker) ||
            tracker.EntryCount == 0)
        {
            return;
        }

        ulong now = _currentTick();
        int cap = tracker.EntryCount;
        Span<(uint AbilityId, uint RemainingTicks)> active = cap <= 32
            ? stackalloc (uint, uint)[32]
            : new (uint, uint)[cap];
        _ = tracker.TryCopyActive(now, active, out int count);
        DefinitionRegistry<ushort, SkillDefinition> skillBook = _skills();

        for (int i = 0; i < count; i++)
        {
            (uint abilityId, uint remTicks) = active[i];
            float rem = (float)remTicks / _tickRate;
            if (abilityId == PlayerActionService.ActionLockAbilityId)
            {
                sink.Add(new CooldownEntry(AbilityInputEncoding.ActionLockCooldownId, rem));
            }
            else if (abilityId >= PlayerActionService.SkillAbilityIdBase)
            {
                uint rawSkillId = abilityId - PlayerActionService.SkillAbilityIdBase;
                if (rawSkillId <= ushort.MaxValue && skillBook.TryGet((ushort)rawSkillId, out _))
                {
                    sink.Add(new CooldownEntry((ushort)rawSkillId, rem));
                }
            }
        }
    }
}
