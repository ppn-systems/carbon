// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Items.Enhancement;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;

namespace Carbon.BalanceSim;

/// <summary>
/// The 12 Dark Fantasy Power Realms (ADR-080): the run's hero at each realm it reached, and above the run a hero in the
/// maxed top kit with the hours <see cref="EndgamePace"/> estimates.
/// </summary>
internal static class PowerRealmModel
{
    /// <summary>One row per realm.</summary>
    public static IReadOnlyList<PowerRealmRow> Measure(
        BalanceContent content,
        CombatModel combat,
        GearLadder ladder,
        BuildSearch search,
        EndgamePace pace,
        SimulationResult run)
    {
        ProgressionConfig progression = content.Progression;
        IReadOnlyList<PowerRealmTierConfig> tiers = progression.PowerRealms.Tiers;
        List<PowerRealmRow> rows = new(tiers.Count);
        double projectedHours = run.TotalHours;
        ulong projectedPower = run.FinalPower;

        for (int i = 0; i < tiers.Count; i++)
        {
            PowerRealmTierConfig realm = tiers[i];
            ulong targetPower = Math.Max(100UL, realm.MinPower);
            int stage = progression.StagePower.GetEquivalentStage(targetPower);
            bool isSimulated = realm.Tier <= run.FinalRealmTier && realm.Tier < run.RealmSnapshots.Count && run.RealmSnapshots[realm.Tier] is not null;

            CharacterLoadout hero;
            double hours;
            int skillRank;
            if (isSimulated)
            {
                hero = run.RealmSnapshots[realm.Tier]!;
                hours = run.RealmReachHours[realm.Tier];
                skillRank = run.RealmSkillRanks[realm.Tier];
            }
            else
            {
                if (targetPower > projectedPower)
                {
                    projectedHours += pace.Hours(projectedPower, targetPower) * run.HoursPerHuntingHour;
                    projectedPower = targetPower;
                }

                hero = search.Dress(ladder.TierCount, stage, ItemEnhancementPolicy.MaxUpgradeLevel, enchant: true, explicitPower: targetPower);
                hours = projectedHours;
                skillRank = ResolveSkillRankAtPower(progression, targetPower);
            }

            DerivedCharacterStats stats = combat.Stats(hero);
            Power strength = search.Assess(hero);
            rows.Add(new PowerRealmRow(
                realm.Tier,
                realm.Code,
                realm.MinPower,
                stage,
                realm.MaxCoreSteps,
                realm.MaxSpecialSteps,
                hours,
                isSimulated,
                hero.TotalCoreSteps,
                hero.TotalSpecialSteps,
                skillRank,
                stats.MaxHealth,
                combat.DamagePerSecond(hero, in stats, 0f),
                strength.NormalTimeToKill,
                strength.NormalTimeToDie));
        }

        return rows;
    }

    /// <summary>Flags realms out of order and realms whose hero dies before it kills.</summary>
    public static void Check(IReadOnlyList<PowerRealmRow> realms, List<Violation> violations)
    {
        double previousHours = -1d;
        foreach (PowerRealmRow realm in realms)
        {
            if (realm.HoursAtReach < previousHours)
            {
                violations.Add(new Violation(Severity.Critical, "realm-order", realm.Code, Invariant($"reached at {realm.HoursAtReach:0.0} h before tier {realm.Tier - 1} ({previousHours:0.0} h)")));
            }

            if (realm.NormalTimeToDie <= realm.NormalTimeToKill)
            {
                violations.Add(new Violation(Severity.Warning, "realm-survival", realm.Code, Invariant($"normal TTK {realm.NormalTimeToKill:0.0} s >= TTD {realm.NormalTimeToDie:0.0} s at stage {realm.EquivalentStage}")));
            }

            previousHours = realm.HoursAtReach;
        }
    }

    private static int ResolveSkillRankAtPower(ProgressionConfig progression, ulong power)
    {
        int best = 0;
        foreach (SkillTrainingRankConfig rank in progression.SkillTraining.Ranks)
        {
            if (power >= rank.RequiredPower && rank.TargetRank > best)
            {
                best = rank.TargetRank;
            }
        }

        return best;
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
