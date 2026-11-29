// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities;

namespace Carbon.Creatures.Definitions;

/// <summary>
/// JSON model of one monster attack; compiled into an unmanaged <see cref="AttackProfile"/> by <see cref="MonsterCatalog"/>.
/// Attacks are listed in priority order: the first ready attack whose range window contains the target is used.
/// </summary>
public sealed class AttackProfileDefinition
{
    /// <summary>Gets the attack kind.</summary>
    public AttackKind Kind { get; set; }

    /// <summary>Gets the minimum usable target distance.</summary>
    public float MinRange { get; set; }

    /// <summary>Gets the maximum usable target distance.</summary>
    public float MaxRange { get; set; }

    /// <summary>Gets the windup (telegraph / aim / cast / crouch) ticks.</summary>
    public uint WindupTicks { get; set; }

    /// <summary>Gets the travel (lunge / detonation delay / airborne) ticks.</summary>
    public uint TravelTicks { get; set; }

    /// <summary>Gets the active (hit frames / release / detonation / landing) ticks.</summary>
    public uint ActiveTicks { get; set; } = 1;

    /// <summary>Gets the recovery ticks.</summary>
    public uint RecoveryTicks { get; set; }

    /// <summary>Gets the cooldown ticks measured from attack start.</summary>
    public uint CooldownTicks { get; set; }

    /// <summary>Gets the multiplier applied to the monster's scaled damage.</summary>
    public float DamageMultiplier { get; set; } = 1f;

    /// <summary>Gets the melee reach or AoE radius.</summary>
    public float AreaRadius { get; set; }

    /// <summary>Gets the melee arc / cone half-angle in degrees.</summary>
    public float HalfAngleDegrees { get; set; }

    /// <summary>Gets the spell AoE shape.</summary>
    public AttackAreaShape Shape { get; set; }

    /// <summary>Gets the melee lunge distance.</summary>
    public float LungeDistance { get; set; }

    /// <summary>Gets the projectile speed.</summary>
    public float ProjectileSpeed { get; set; }

    /// <summary>Gets the projectile collision radius.</summary>
    public float ProjectileRadius { get; set; }

    /// <summary>Gets the visual projectile arc height.</summary>
    public float ArcHeight { get; set; }

    /// <summary>Gets the client projectile visual id.</summary>
    public byte ProjectileVisual { get; set; }

    /// <summary>Gets minimum <see cref="MonsterRank"/> byte (<c>0..5</c>) required to use this attack (ADR-048).</summary>
    public byte RequiredRank { get; set; }

    /// <summary>Gets minimum HP ratio (<c>[0, 1]</c>) required to start this attack (ADR-048).</summary>
    public float MinHpFraction { get; set; }

    /// <summary>Gets maximum HP ratio (<c>0..1</c>; 0 means 1.0) for boss phase gating (ADR-048).</summary>
    public float MaxHpFraction { get; set; }

    /// <summary>Gets the client <see cref="VfxClipId"/> played on attack detonation/hit (ADR-048).</summary>
    public byte VisualVfxId { get; set; }

    /// <summary>Gets the number of projectiles released per shot (0/1 = single shot; ADR-048).</summary>
    public byte ProjectileCount { get; set; } = 1;

    /// <summary>Gets the total spread angle in degrees for multi-projectile volleys.</summary>
    public float SpreadDegrees { get; set; }

    /// <summary>Gets optional fraction of max HP healed on active tick.</summary>
    public float SelfHealFraction { get; set; }

    /// <summary>Gets optional monster ID to summon on active tick.</summary>
    public string? SummonMonsterId { get; set; }

    /// <summary>Gets optional minion summon count.</summary>
    public byte SummonCount { get; set; }

    /// <summary>Gets optional per-attack status effect key override.</summary>
    public string? ProcEffectKey { get; set; }

    /// <summary>Gets optional per-attack status effect proc chance (<c>0..1</c>).</summary>
    public float ProcChance { get; set; } = 0.5f;

    /// <summary>Gets optional per-attack status effect base level.</summary>
    public byte ProcLevel { get; set; } = 1;

    /// <summary>
    /// Compiles this definition into a validated simulation <see cref="AttackProfile"/>.
    /// </summary>
    /// <returns>The compiled profile.</returns>
    public AttackProfile ToProfile()
    {
        AttackProfile profile = new()
        {
            Kind = this.Kind,
            MinRange = this.MinRange,
            MaxRange = this.MaxRange,
            WindupTicks = this.WindupTicks,
            TravelTicks = this.TravelTicks,
            ActiveTicks = this.ActiveTicks,
            RecoveryTicks = this.RecoveryTicks,
            CooldownTicks = this.CooldownTicks,
            DamageMultiplier = this.DamageMultiplier,
            AreaRadius = this.AreaRadius,
            HalfAngleRadians = this.HalfAngleDegrees * (MathF.PI / 180f),
            Shape = this.Shape,
            LungeDistance = this.LungeDistance,
            ProjectileSpeed = this.ProjectileSpeed,
            ProjectileRadius = this.ProjectileRadius,
            ArcHeight = this.ArcHeight,
            ProjectileVisual = this.ProjectileVisual,
            RequiredRank = this.RequiredRank,
            MinHpFraction = this.MinHpFraction,
            MaxHpFraction = this.MaxHpFraction,
            VisualVfxId = this.VisualVfxId,
            ProjectileCount = this.ProjectileCount,
            SpreadDegrees = this.SpreadDegrees,
            SelfHealFraction = this.SelfHealFraction,
            SummonCount = this.SummonCount
        };
        profile.Validate();
        return profile;
    }
}
