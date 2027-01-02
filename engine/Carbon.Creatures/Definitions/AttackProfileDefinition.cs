// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Creatures.Definitions;

/// <summary>
/// JSON model of one monster attack; compiled into an unmanaged <see cref="AttackProfile"/> by <see cref="MonsterCompiler"/>.
/// Attacks are listed in priority order: the first ready attack whose range window contains the target is used.
/// </summary>
public sealed class AttackProfileDefinition
{
    /// <summary>Gets the attack kind.</summary>
    public AttackKind Kind { get; init; }

    /// <summary>Gets the minimum usable target distance.</summary>
    public float MinRange { get; init; }

    /// <summary>Gets the maximum usable target distance.</summary>
    public float MaxRange { get; init; }

    /// <summary>Gets the windup (telegraph / aim / cast / crouch) ticks.</summary>
    public uint WindupTicks { get; init; }

    /// <summary>Gets the travel (lunge / detonation delay / airborne) ticks.</summary>
    public uint TravelTicks { get; init; }

    /// <summary>Gets the active (hit frames / release / detonation / landing) ticks.</summary>
    [JsonInclude]
    public uint ActiveTicks { get; internal set; } = 1;

    /// <summary>Gets the recovery ticks.</summary>
    public uint RecoveryTicks { get; init; }

    /// <summary>Gets the cooldown ticks measured from attack start.</summary>
    public uint CooldownTicks { get; init; }

    /// <summary>Gets the multiplier applied to the monster's scaled damage.</summary>
    [JsonInclude]
    public float DamageMultiplier { get; internal set; } = 1f;

    /// <summary>Gets the melee reach or AoE radius.</summary>
    public float AreaRadius { get; init; }

    /// <summary>Gets the melee arc / cone half-angle in degrees.</summary>
    public float HalfAngleDegrees { get; init; }

    /// <summary>Gets the spell AoE shape.</summary>
    public AttackAreaShape Shape { get; init; }

    /// <summary>Gets the melee lunge distance.</summary>
    public float LungeDistance { get; init; }

    /// <summary>Gets the projectile speed.</summary>
    public float ProjectileSpeed { get; init; }

    /// <summary>Gets the projectile collision radius.</summary>
    public float ProjectileRadius { get; init; }

    /// <summary>Gets the client projectile visual id.</summary>
    public byte ProjectileVisual { get; init; }

    /// <summary>Gets minimum <see cref="MonsterRank"/> byte (<c>0..5</c>) required to use this attack (ADR-048).</summary>
    public byte RequiredRank { get; init; }

    /// <summary>Gets minimum HP ratio (<c>[0, 1]</c>) required to start this attack (ADR-048).</summary>
    public float MinHpFraction { get; init; }

    /// <summary>Gets maximum HP ratio (<c>0..1</c>; 0 means 1.0) for boss phase gating (ADR-048).</summary>
    public float MaxHpFraction { get; init; }

    /// <summary>Gets the client <see cref="VfxClipId"/> played on attack detonation/hit (ADR-048).</summary>
    public byte VisualVfxId { get; init; }

    /// <summary>Gets the number of projectiles released per shot (0/1 = single shot; ADR-048).</summary>
    [JsonInclude]
    public byte ProjectileCount { get; internal set; } = 1;

    /// <summary>Gets the total spread angle in degrees for multi-projectile volleys.</summary>
    public float SpreadDegrees { get; init; }

    /// <summary>Gets optional fraction of max HP healed on active tick.</summary>
    public float SelfHealFraction { get; init; }

    /// <summary>Gets optional monster ID to summon on active tick.</summary>
    public string? SummonMonsterId { get; init; }

    /// <summary>Gets optional minion summon count.</summary>
    public byte SummonCount { get; init; }

    /// <summary>Gets how long the circle of a spell stays alight after it struck, in ticks.</summary>
    public uint LingerTicks { get; init; }

    /// <summary>Gets the ticks between two strikes of the burning circle.</summary>
    public uint LingerPulseTicks { get; init; }

    /// <summary>Gets the share of the monster's damage one strike of the burning circle deals.</summary>
    public float LingerDamageMultiplier { get; init; }

    /// <summary>Gets optional per-attack status effect key override.</summary>
    public string? ProcEffectKey { get; init; }

    /// <summary>Gets optional per-attack status effect proc chance (<c>0..1</c>).</summary>
    [JsonInclude]
    public float ProcChance { get; internal set; } = 0.5f;

    /// <summary>Gets optional per-attack status effect base level.</summary>
    [JsonInclude]
    public byte ProcLevel { get; internal set; } = 1;
}
