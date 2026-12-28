// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Economy.Currency;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;

namespace Carbon.Application.World.Progression;

/// <summary>
/// Timed skill mastery &amp; Diamond skip lifecycle on the server (ADR-080, extracted per SRP from
/// <see cref="CharacterProgressionService"/>). Called only under the world lock.
/// </summary>
internal sealed class SkillTrainingService
{
    private readonly Func<ProgressionConfig> _getConfig;
    private readonly WorldTables _tables;
    private readonly IWorldClock _clock;
    private readonly Action<PlayerState> _markCharacterDirty;
    private readonly Action<PlayerState> _queueWalletSync;
    private readonly Action<PlayerState> _applyAllocationChange;

    public SkillTrainingService(
        Func<ProgressionConfig> getConfig,
        WorldTables tables,
        IWorldClock clock,
        Action<PlayerState> markCharacterDirty,
        Action<PlayerState> queueWalletSync,
        Action<PlayerState> applyAllocationChange)
    {
        _getConfig = getConfig ?? throw new ArgumentNullException(nameof(getConfig));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _markCharacterDirty = markCharacterDirty ?? throw new ArgumentNullException(nameof(markCharacterDirty));
        _queueWalletSync = queueWalletSync ?? throw new ArgumentNullException(nameof(queueWalletSync));
        _applyAllocationChange = applyAllocationChange ?? throw new ArgumentNullException(nameof(applyAllocationChange));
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

        if (!_tables.Skills.TryGet(skillId, out SkillDefinition? skillDef))
        {
            return OpStatus.Invalid;
        }

        if (!SkillCatalog.CanRaceAccessSkill(
            skillDef,
            state.SourceCharacter.Look.RaceId,
            prog.UnlockedSkillMask))
        {
            return OpStatus.Forbidden;
        }

        SkillRankCheck next = SkillRankRequirement.Check(
            _getConfig().SkillTraining, skillDef, prog.GetSkillRank(skillId), state.Power, state.IsCreative);
        if (next.Verdict == SkillRankVerdict.HighestRank)
        {
            return OpStatus.Conflict;
        }

        if (next.Verdict == SkillRankVerdict.NotListed)
        {
            return OpStatus.Invalid;
        }

        if (next.Verdict == SkillRankVerdict.NeedsPower)
        {
            return OpStatus.Forbidden;
        }

        if (!state.IsCreative && state.Potential < next.PotentialCost)
        {
            return OpStatus.Conflict;
        }

        if (!state.IsCreative)
        {
            state.Potential -= next.PotentialCost;
        }

        prog.SetTraining(skillId, next.NextRank, utcNowMs + (next.DurationSeconds * 1000L));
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
            byte tier = _tables.Skills.TryGet(prog.TrainingSkillId, out SkillDefinition? skillDef) ? skillDef.TrainingTier : (byte)1;
            int diamonds = _getConfig().SkillTraining.ComputeRemainingSkipDiamonds(
                prog.TrainingTargetRank,
                tier,
                prog.TrainingFinishUtcMs - utcNowMs);
            if (diamonds > 0)
            {
                if (!state.Wallet.TrySpend(CurrencyKind.Diamond, diamonds, CurrencyReason.SkillTrainingSkip, _clock.CurrentTick).IsOk)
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

    /// <summary>
    /// Shortens an active skill training by <paramref name="trimSeconds"/> on a singleplayer monster kill, never moving
    /// the finish time before <paramref name="utcNowMs"/> and completing it when reached.
    /// </summary>
    public bool TryShortenTraining(PlayerState state, long trimSeconds, long utcNowMs)
    {
        ArgumentNullException.ThrowIfNull(state);
        CharacterProgressionState prog = state.Progression;
        if (trimSeconds <= 0L || !prog.IsTrainingSkill)
        {
            return false;
        }

        long trimMs = trimSeconds > long.MaxValue / 1000L ? long.MaxValue : trimSeconds * 1000L;
        long nextFinish = prog.TrainingFinishUtcMs - trimMs;
        if (nextFinish <= utcNowMs)
        {
            prog.SetTraining(prog.TrainingSkillId, prog.TrainingTargetRank, utcNowMs);
            return this.CompleteTraining(state);
        }

        prog.SetTraining(prog.TrainingSkillId, prog.TrainingTargetRank, nextFinish);
        state.IsStatsDirty = true;
        _markCharacterDirty(state);
        return true;
    }

    private bool CompleteTraining(PlayerState state)
    {
        CharacterProgressionState prog = state.Progression;
        ushort skillId = prog.TrainingSkillId;
        byte targetRank = prog.TrainingTargetRank;
        prog.ClearTraining();

        if (skillId == 0 || targetRank == 0 || !_tables.Skills.TryGet(skillId, out SkillDefinition? skillDef))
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

            _applyAllocationChange(state);
            return true;
        }

        state.IsStatsDirty = true;
        _markCharacterDirty(state);
        return true;
    }
}
