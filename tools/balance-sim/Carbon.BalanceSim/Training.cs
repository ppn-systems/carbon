// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;

namespace Carbon.BalanceSim;

/// <summary>How the character turns Potential into attributes and timed skill ranks.</summary>
internal sealed class Training(BalanceProfile profile, ProgressionConfig progression, CharacterState state)
{
    private const double SkillPotentialReserveShare = 0.25d;
    private const int MaxRank = 7;
    private static readonly ushort[] s_trackedMasterySkills =
    [
        SkillCatalog.BladeMasteryId,
        SkillCatalog.BowMasteryId,
        SkillCatalog.ArcaneFocusId,
    ];

    private readonly byte[] _skillRanks = new byte[s_trackedMasterySkills.Length];
    private int _trainingSlot = -1;
    private byte _trainingTargetRank;
    private double _trainingFinishCalendarSeconds;

    /// <summary>Gets the Potential set aside for the next skill rank.</summary>
    public ulong ReservedPotential { get; private set; }

    /// <summary>Gets the Potential spent on skill ranks.</summary>
    public ulong SpentOnSkills { get; private set; }

    /// <summary>Gets the ranks trained.</summary>
    public int SkillsTrained { get; private set; }

    /// <summary>Gets the highest rank trained.</summary>
    public int HighestRank { get; private set; }

    /// <summary>Takes in the Potential of a kill, setting a share aside while a skill rank waits for it.</summary>
    /// <param name="reward">Potential earned.</param>
    public void Receive(ulong reward)
    {
        ulong reserved = this.HasPendingGoal() ? (ulong)Math.Floor(reward * SkillPotentialReserveShare) : 0UL;
        this.ReservedPotential += reserved;
        state.Hero.Potential += reward - reserved;
    }

    /// <summary>Finishes the rank in training when its time is up and starts the next one the character can pay.</summary>
    public void Advance()
    {
        if (_trainingTargetRank > 0 && this.CalendarSeconds >= _trainingFinishCalendarSeconds)
        {
            _skillRanks[_trainingSlot] = _trainingTargetRank;
            state.Hero.Progression.SetSkillRank(s_trackedMasterySkills[_trainingSlot], _trainingTargetRank);
            this.HighestRank = Math.Max(this.HighestRank, _trainingTargetRank);
            this.SkillsTrained++;
            _trainingTargetRank = 0;
            _trainingSlot = -1;
            state.RefreshStats();
        }

        if (_trainingTargetRank > 0)
        {
            return;
        }

        for (int s = 0; s < s_trackedMasterySkills.Length; s++)
        {
            byte nextRank = (byte)(_skillRanks[s] + 1);
            if (nextRank > MaxRank)
            {
                continue;
            }

            if (!progression.SkillTraining.TryGetScaled(nextRank, TrainingTier(s), out ulong reqPower, out ulong tnCost, out int durationSec, out _, out _) ||
                state.Hero.Power < reqPower)
            {
                continue;
            }

            ulong availableTn = this.ReservedPotential + state.Hero.Potential;
            if (availableTn < tnCost)
            {
                continue;
            }

            ulong fromReserve = Math.Min(this.ReservedPotential, tnCost);
            this.ReservedPotential -= fromReserve;
            state.Hero.Potential -= tnCost - fromReserve;
            this.SpentOnSkills += tnCost;
            _trainingSlot = s;
            _trainingTargetRank = nextRank;
            _trainingFinishCalendarSeconds = this.CalendarSeconds + durationSec;
            break;
        }
    }

    /// <summary>Spends the free Potential on attributes by the profile's split.</summary>
    public void SpendPotential()
    {
        if (!this.HasPendingGoal() && this.ReservedPotential > 0UL)
        {
            state.Hero.Potential += this.ReservedPotential;
            this.ReservedPotential = 0UL;
        }

        state.Hero.SpendPotential(progression, profile.AttributeSplit);
        state.RefreshStats();
    }

    private double CalendarSeconds => state.Seconds * profile.CalendarSecondsPerPlaySecond;

    private static byte TrainingTier(int skill) => (byte)(skill == 0 ? 1 : 2);

    private bool HasPendingGoal()
    {
        for (int s = 0; s < s_trackedMasterySkills.Length; s++)
        {
            byte nextRank = (byte)(_skillRanks[s] + 1);
            if (nextRank <= MaxRank &&
                progression.SkillTraining.TryGetScaled(nextRank, TrainingTier(s), out ulong reqPower, out _, out _, out _, out _) &&
                state.Hero.Power >= reqPower)
            {
                return true;
            }
        }

        return false;
    }
}
