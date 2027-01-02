// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Attacks;

namespace Carbon.Creatures.Definitions;

/// <summary>Compiles one attack of a monster into the profile the simulation runs.</summary>
internal static class MonsterAttackCompiler
{
    /// <summary>The judged profile of <paramref name="definition"/>.</summary>
    /// <exception cref="ArgumentException">The attack cannot be run; the message says why.</exception>
    public static AttackProfile Compile(AttackProfileDefinition definition)
    {
        AttackProfile profile = new()
        {
            Kind = definition.Kind,
            MinRange = definition.MinRange,
            MaxRange = definition.MaxRange,
            WindupTicks = definition.WindupTicks,
            TravelTicks = definition.TravelTicks,
            ActiveTicks = definition.ActiveTicks,
            RecoveryTicks = definition.RecoveryTicks,
            CooldownTicks = definition.CooldownTicks,
            DamageMultiplier = definition.DamageMultiplier,
            AreaRadius = definition.AreaRadius,
            HalfAngleRadians = definition.HalfAngleDegrees * (MathF.PI / 180f),
            Shape = definition.Shape,
            LungeDistance = definition.LungeDistance,
            ProjectileSpeed = definition.ProjectileSpeed,
            ProjectileRadius = definition.ProjectileRadius,
            ProjectileVisual = definition.ProjectileVisual,
            RequiredRank = definition.RequiredRank,
            MinHpFraction = definition.MinHpFraction,
            MaxHpFraction = definition.MaxHpFraction,
            VisualVfxId = definition.VisualVfxId,
            ProjectileCount = definition.ProjectileCount,
            SpreadDegrees = definition.SpreadDegrees,
            SelfHealFraction = definition.SelfHealFraction,
            SummonCount = definition.SummonCount,
            LingerTicks = definition.LingerTicks,
            LingerPulseTicks = definition.LingerPulseTicks,
            LingerDamageMultiplier = definition.LingerDamageMultiplier
        };
        profile.Validate();
        return profile;
    }

    /// <summary>Whether the client has a clip for the id; 0 means none is asked for.</summary>
    public static bool HasClip(byte visualVfxId) => visualVfxId == 0 || Enum.IsDefined((VfxClipId)visualVfxId);
}
