// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Combat.Attacks;

/// <summary>
/// Immutable, data-driven description of one attack: its <see cref="AttackKind"/>, usable range window,
/// phase timeline (in fixed ticks), hit geometry, rank/HP gating, multi-projectile spread, and VFX (ADR-048).
/// </summary>
public readonly record struct AttackProfile
{
    /// <summary>Gets the behavioral family of this attack.</summary>
    public AttackKind Kind { get; init; }

    /// <summary>Gets the minimum target distance at which this attack may be started.</summary>
    public float MinRange { get; init; }

    /// <summary>Gets the maximum target distance at which this attack may be started (leap distance cap).</summary>
    public float MaxRange { get; init; }

    /// <summary>Gets the telegraph / aim / cast / crouch duration in ticks.</summary>
    public uint WindupTicks { get; init; }

    /// <summary>Gets the lunge / detonation delay / airborne duration in ticks (0 skips the phase).</summary>
    public uint TravelTicks { get; init; }

    /// <summary>Gets the active (damage-resolving) duration in ticks. Must be at least 1.</summary>
    public uint ActiveTicks { get; init; }

    /// <summary>Gets the recovery duration in ticks (0 skips the phase).</summary>
    public uint RecoveryTicks { get; init; }

    /// <summary>Gets the cooldown in ticks, measured from the tick the attack starts.</summary>
    public uint CooldownTicks { get; init; }

    /// <summary>Gets the multiplier applied to the attacker's base damage.</summary>
    public float DamageMultiplier { get; init; }

    /// <summary>Gets the melee reach, or the AoE radius for spells and leap impacts.</summary>
    public float AreaRadius { get; init; }

    /// <summary>Gets the half-angle in radians of melee arcs and cone spells.</summary>
    public float HalfAngleRadians { get; init; }

    /// <summary>Gets the hit area geometry used by spells (leap impacts are always circles).</summary>
    public AttackAreaShape Shape { get; init; }

    /// <summary>Gets the forward distance covered during a melee lunge.</summary>
    public float LungeDistance { get; init; }

    /// <summary>Gets the projectile speed in world units per second.</summary>
    public float ProjectileSpeed { get; init; }

    /// <summary>Gets the projectile collision radius.</summary>
    public float ProjectileRadius { get; init; }

    /// <summary>Gets the client projectile visual id passed to <see cref="IAttackEffects.LaunchProjectile"/>.</summary>
    public byte ProjectileVisual { get; init; }

    /// <summary>Minimum <see cref="MonsterRank"/> byte (<c>0..5</c>) required for a monster to use this attack (ADR-048).</summary>
    public byte RequiredRank { get; init; }

    /// <summary>Minimum HP ratio (<c>[0, 1]</c>) required to start this attack (0 = always).</summary>
    public float MinHpFraction { get; init; }

    /// <summary>Maximum HP ratio (<c>(0, 1]</c>; <c>&lt;= 0</c> = 1.0 no cap) for phase-gated boss skills (ADR-048).</summary>
    public float MaxHpFraction { get; init; }

    /// <summary>Spritesheet VFX clip ID (<see cref="VfxClipId"/>, ADR-048) rendered by clients on impact/detonation.</summary>
    public byte VisualVfxId { get; init; }

    /// <summary>Number of projectiles released per shot (<c>&lt;= 1</c> = single projectile; ADR-048).</summary>
    public byte ProjectileCount { get; init; }

    /// <summary>Total fan spread angle in degrees when <see cref="ProjectileCount"/> &gt; 1.</summary>
    public float SpreadDegrees { get; init; }

    /// <summary>Optional fraction of max HP the caster heals on active tick (<c>0..1</c>).</summary>
    public float SelfHealFraction { get; init; }

    /// <summary>Optional minion spawn count triggered on active tick (ADR-048).</summary>
    public byte SummonCount { get; init; }

    /// <summary>Gets how long the circle of a spell stays alight after it struck, in ticks; 0 leaves nothing behind.</summary>
    public uint LingerTicks { get; init; }

    /// <summary>Gets the ticks between two strikes of the burning circle.</summary>
    public uint LingerPulseTicks { get; init; }

    /// <summary>Gets the share of the attacker's damage one strike of the burning circle deals.</summary>
    public float LingerDamageMultiplier { get; init; }

    /// <summary>
    /// Gets whether this is a slam (ADR-158): a blow of the body that strikes all around the attacker, which has no side to
    /// turn to.
    /// </summary>
    public bool StrikesAllRound => this.Kind.IsSlam(this.HalfAngleRadians);

    /// <summary>Gets the total timeline length in ticks (windup + travel + active + recovery).</summary>
    public uint TotalTicks => this.WindupTicks + this.TravelTicks + this.ActiveTicks + this.RecoveryTicks;

    /// <summary>Gets whether this profile can run at the monster's current rank and normalized health.</summary>
    public bool CanUseAt(byte rank, float hpFraction) =>
        rank >= this.RequiredRank &&
        hpFraction >= this.MinHpFraction &&
        (this.MaxHpFraction <= 0f || hpFraction <= this.MaxHpFraction);

    /// <summary>Gets the duration in ticks of <paramref name="phase"/> for this profile.</summary>
    public uint GetPhaseTicks(AttackPhase phase) => phase switch
    {
        AttackPhase.Windup => this.WindupTicks,
        AttackPhase.Travel => this.TravelTicks,
        AttackPhase.Active => this.ActiveTicks,
        AttackPhase.Recovery => this.RecoveryTicks,
        AttackPhase.None => 0U,
        _ => 0U
    };

    /// <summary>Validates that the profile is internally consistent.</summary>
    public void Validate()
    {
        if (!Enum.IsDefined(this.Kind) || !Enum.IsDefined(this.Shape))
        {
            throw new ArgumentException($"Unknown attack kind '{this.Kind}' or shape '{this.Shape}'.");
        }

        if (this.MinRange < 0f || this.MaxRange <= 0f || this.MinRange > this.MaxRange)
        {
            throw new ArgumentException($"{this.Kind} attack range window [{this.MinRange}, {this.MaxRange}] is invalid.");
        }

        if (this.ActiveTicks == 0)
        {
            throw new ArgumentException($"{this.Kind} attack must have at least 1 active tick.");
        }

        if (this.DamageMultiplier < 0f || !float.IsFinite(this.DamageMultiplier))
        {
            throw new ArgumentException($"{this.Kind} attack damage multiplier must be non-negative and finite.");
        }

        if (this.AreaRadius < 0f || this.HalfAngleRadians < 0f || this.LungeDistance < 0f || this.SpreadDegrees < 0f)
        {
            throw new ArgumentException($"{this.Kind} attack geometry/spread parameters must be non-negative.");
        }

        if (!float.IsFinite(this.MinHpFraction) || !float.IsFinite(this.MaxHpFraction) ||
            this.MinHpFraction < 0f || this.MinHpFraction > 1f || this.MaxHpFraction < 0f || this.MaxHpFraction > 1f ||
            (this.MaxHpFraction > 0f && this.MinHpFraction > this.MaxHpFraction)) // a max of 0 is no upper limit, as in CanUseAt
        {
            throw new ArgumentException($"{this.Kind} attack HP threshold window [{this.MinHpFraction}, {this.MaxHpFraction}] is invalid.");
        }

        if (!float.IsFinite(this.SelfHealFraction) || this.SelfHealFraction < 0f || this.SelfHealFraction > 1f)
        {
            throw new ArgumentException($"{this.Kind} attack selfHealFraction must be in [0, 1].");
        }

        if (this.LingerTicks > 0 &&
            (this.Kind != AttackKind.Spell || this.Shape != AttackAreaShape.Circle || this.AreaRadius <= 0f ||
             this.LingerPulseTicks == 0 || this.LingerPulseTicks > this.LingerTicks ||
             !float.IsFinite(this.LingerDamageMultiplier) || this.LingerDamageMultiplier <= 0f))
        {
            throw new ArgumentException(
                $"{this.Kind} attack that lingers needs a circle spell, a pulse within lingerTicks and a positive linger damage.");
        }

        if (this.ProjectileCount > 9)
        {
            throw new ArgumentException($"{this.Kind} attack projectileCount ({this.ProjectileCount}) exceeds max 9.");
        }

        switch (this.Kind)
        {
            case AttackKind.Projectile:
                if (this.ProjectileSpeed <= 0f || this.ProjectileRadius <= 0f)
                {
                    throw new ArgumentException("Projectile attack requires positive speed and radius.");
                }

                break;

            case AttackKind.Melee:
                if (this.AreaRadius <= 0f || this.HalfAngleRadians <= 0f)
                {
                    throw new ArgumentException("Melee attack requires positive areaRadius and halfAngleRadians.");
                }

                // A slam is chosen from any distance up to its reach, so it must get that far.
                if (this.StrikesAllRound && this.AreaRadius < this.MaxRange)
                {
                    throw new ArgumentException($"A slam must reach as far as the distance it starts from ({this.MaxRange}), not {this.AreaRadius}.");
                }

                if (this.LungeDistance > 0f && this.TravelTicks == 0)
                {
                    throw new ArgumentException("Melee attack with positive lungeDistance requires positive travelTicks.");
                }

                break;

            case AttackKind.Leap:
                if (this.AreaRadius <= 0f || this.TravelTicks == 0)
                {
                    throw new ArgumentException("Leap attack requires positive areaRadius and travelTicks.");
                }

                break;

            case AttackKind.Spell:
            default:
                if (this.AreaRadius <= 0f && this.SelfHealFraction <= 0f && this.SummonCount == 0)
                {
                    throw new ArgumentException("Spell attack requires positive areaRadius or a utility effect.");
                }

                if (this.Shape == AttackAreaShape.Cone && this.AreaRadius > 0f && this.HalfAngleRadians <= 0f)
                {
                    throw new ArgumentException("Cone spell attack requires positive halfAngleRadians.");
                }

                break;
        }
    }
}
