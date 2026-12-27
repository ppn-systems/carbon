// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Creatures.Definitions;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Fighting;

/// <summary>Picks the attack with the best score among those a fighter has ready and in reach.</summary>
internal sealed class AttackPicking
{
    private readonly MonsterCatalog _catalog;
    private readonly AttackSystem _attacks;

    public AttackPicking(MonsterCatalog catalog, AttackSystem attacks)
    {
        _catalog = catalog;
        _attacks = attacks;
    }

    public AttackChoice Pick(WorldSimulation world, in Fighter fighter, ulong tickIndex)
    {
        _catalog.GetAttackProfileRange(fighter.Monster.MonsterIndex, out ushort firstProfile, out int profileCount);
        bool anyOutOfReach = false;
        bool anyTooClose = false;
        ushort? best = null;
        float bestScore = float.NegativeInfinity;
        for (int p = 0; p < profileCount; p++)
        {
            ushort profileId = (ushort)(firstProfile + p);
            ref readonly AttackProfile profile = ref _attacks.GetProfile(profileId);
            if (!profile.CanUseAt((byte)fighter.Monster.Rank, fighter.HealthFraction) ||
                !AttackSystem.IsReady(world, fighter.Entity, profileId, tickIndex))
            {
                continue;
            }

            if (fighter.Distance > profile.MaxRange)
            {
                anyOutOfReach = true;
            }
            else if (fighter.Distance < profile.MinRange)
            {
                anyTooClose = true;
            }
            else
            {
                float score = Score(in profile, fighter.Distance, fighter.HealthFraction);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = profileId;
                }
            }
        }

        return new AttackChoice(best, anyOutOfReach ? Footing.Closer : anyTooClose ? Footing.Farther : Footing.Stay);
    }

    private static float Score(in AttackProfile profile, float distance, float healthFraction)
    {
        float score = 10f + (profile.DamageMultiplier * 10f);
        if (profile.Kind == AttackKind.Spell && healthFraction < 0.80f)
        {
            score += 24f;
        }

        if (profile.Kind == AttackKind.Leap && distance > profile.MinRange + 32f)
        {
            score += 18f;
        }

        if (profile.HalfAngleRadians >= 1.0f || profile.AreaRadius >= 48f)
        {
            score += 8f;
        }

        return score;
    }
}
