// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Creatures.Definitions;

/// <summary>Judges how a monster behaves: its role, its distances, its pack, its flight, its threat and its nights.</summary>
internal static class MonsterBehaviorRules
{
    /// <summary>The sentence that refuses the behaviour of <paramref name="def"/>, or <see langword="null"/>.</summary>
    public static string? Fault(MonsterDefinition def)
    {
        string id = def.Id;
        MonsterBehaviorDefinition b = def.Behavior;

        if (!Enum.IsDefined(b.Role))
        {
            return $"Monster '{id}' has unknown behavior role '{b.Role}'.";
        }

        if (b.PreferredRange < 0f || (b.PreferredRange > 0f && (b.PreferredRange <= def.RetreatRange || b.PreferredRange > def.EngageRange)))
        {
            return $"Monster '{id}' must satisfy retreatRange < preferredRange <= engageRange.";
        }

        if (b.RangeTolerance < 0f || b.StrafeSpeedFactor < 0f || b.StrafeSpeedFactor > 1f || b.StrafeSwitchTicks == 0)
        {
            return $"Monster '{id}' needs rangeTolerance >= 0, strafeSpeedFactor in [0, 1], strafeSwitchTicks > 0.";
        }

        if (b.SurroundRadius < 0f || b.SurroundRadius >= def.EngageRange)
        {
            return $"Monster '{id}' must satisfy 0 <= surroundRadius < engageRange.";
        }

        if (b.AssistRadius < 0f || (b.AssistRadius > 0f && string.IsNullOrEmpty(b.Pack)))
        {
            return $"Monster '{id}' assistRadius needs a pack and must be >= 0.";
        }

        if (b.FleeHealthFraction < 0f || b.FleeHealthFraction >= 1f || (b.FleeHealthFraction > 0f && b.FleeTicks == 0))
        {
            return $"Monster '{id}' needs fleeHealthFraction in [0, 1) and fleeTicks > 0 when fleeing.";
        }

        if (b.FleeStatusEffectKey is not null &&
            (string.IsNullOrWhiteSpace(b.FleeStatusEffectKey) || b.FleeHealthFraction <= 0f || b.FleeStatusEffectLevel == 0))
        {
            return $"Monster '{id}' fleeStatusEffectKey must be non-empty with fleeHealthFraction > 0 and fleeStatusEffectLevel >= 1.";
        }

        if (b.ThreatSwitchMargin < 1f || b.NightAggroMultiplier <= 0f || b.NightLeashMultiplier <= 0f)
        {
            return $"Monster '{id}' needs threatSwitchMargin >= 1 and positive night multipliers.";
        }

        if (def.LeashRange * b.NightLeashMultiplier < def.AggroRange * b.NightAggroMultiplier)
        {
            return $"Monster '{id}' night leash must stay at or beyond night aggro range.";
        }

        return null;
    }
}
