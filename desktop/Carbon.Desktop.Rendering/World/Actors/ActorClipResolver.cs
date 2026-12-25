// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Maps.Hydrology;
using Carbon.Desktop.VectorArt.Animation.Poses;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Resolves actor animation clip names, combat attack lean, and VFX release timing from action/swim/rest state.
/// </summary>
internal static class ActorClipResolver
{
    public const string EatClip = "eat";

    public static string? SwimClip(SwimState state) => state switch
    {
        SwimState.Swimming => "swim",
        SwimState.Diving => "dive",
        SwimState.Walking or SwimState.Wading => null,
        _ => null,
    };

    public static string? RestClip(RestMode mode) => mode switch
    {
        RestMode.Sitting => "sit",
        RestMode.Sleeping or RestMode.SleepingComfortable => "sleep",
        RestMode.None or _ => null,
    };

    public static string ResolveCharacterClip(CompiledVectorRig? rig, ActionState action, float attackSwingTimer, bool moving)
    {
        if (action.IsActive && SkillClip(rig, action.Kind) is string skillClip)
        {
            return skillClip;
        }

        if (action.IsActive && HeroAttackPose.ClipName(HeroAttackTiming.StyleOf(action.Kind, action.ComboStep), action.Kind) is string attackClip)
        {
            return attackClip;
        }

        if (action.IsActive)
        {
            return action.Kind switch
            {
                ActionAnimationKind.AxeChop => "chop",
                ActionAnimationKind.PickaxeMine => "mine",
                ActionAnimationKind.SwordSlash
                or ActionAnimationKind.MonsterStrike
                or ActionAnimationKind.MonsterBowShot
                or ActionAnimationKind.MonsterSpellCast
                or ActionAnimationKind.MonsterHeavySlam
                or ActionAnimationKind.SpinSlash
                or ActionAnimationKind.EarthSlam
                or ActionAnimationKind.ShadowDash => "slash",
                ActionAnimationKind.ArcaneWave
                or ActionAnimationKind.SelfAura
                or ActionAnimationKind.StaffCast
                or ActionAnimationKind.BowShot
                or ActionAnimationKind.VolleyShot
                or ActionAnimationKind.FlameBurst
                or ActionAnimationKind.LightningStrike
                or ActionAnimationKind.GuardAegis => "cast",
                ActionAnimationKind.Hammer or ActionAnimationKind.Fell => "chop",
                ActionAnimationKind.Till or ActionAnimationKind.Dig => "mine",
                ActionAnimationKind.Reach or ActionAnimationKind.Sow or ActionAnimationKind.Pour or ActionAnimationKind.Pluck => "cast",
                ActionAnimationKind.Kneel => "sit",
                ActionAnimationKind.ConsumeItem or ActionAnimationKind.Drink => rig is null || rig.TryGetAnimation(EatClip, out _) ? EatClip : "idle",
                ActionAnimationKind.Punch or ActionAnimationKind.None or _ => moving ? "walk" : "idle",
            };
        }

        return attackSwingTimer > 0f ? "slash" : (moving ? "walk" : "idle");
    }

    public static string ResolveRemotePlayerAttackClip(CompiledVectorRig? rig, ActionAnimationKind kind, byte comboStep) =>
        SkillClip(rig, kind) ?? HeroAttackPose.ClipName(HeroAttackTiming.StyleOf(kind, comboStep), kind) ?? kind switch
        {
            ActionAnimationKind.AxeChop => "chop",
            ActionAnimationKind.PickaxeMine => "mine",
            ActionAnimationKind.Hammer or ActionAnimationKind.Fell => "chop",
            ActionAnimationKind.Till or ActionAnimationKind.Dig => "mine",
            ActionAnimationKind.Kneel => "sit",
            ActionAnimationKind.ConsumeItem or ActionAnimationKind.Drink => rig is null || rig.TryGetAnimation(EatClip, out _) ? EatClip : "idle",
            ActionAnimationKind.Reach
            or ActionAnimationKind.Sow
            or ActionAnimationKind.Pour
            or ActionAnimationKind.Pluck
            or ActionAnimationKind.ArcaneWave
            or ActionAnimationKind.SelfAura
            or ActionAnimationKind.StaffCast
            or ActionAnimationKind.BowShot
            or ActionAnimationKind.VolleyShot
            or ActionAnimationKind.FlameBurst
            or ActionAnimationKind.LightningStrike
            or ActionAnimationKind.GuardAegis => "cast",
            ActionAnimationKind.None
            or ActionAnimationKind.SwordSlash
            or ActionAnimationKind.Punch
            or ActionAnimationKind.MonsterStrike
            or ActionAnimationKind.MonsterBowShot
            or ActionAnimationKind.MonsterSpellCast
            or ActionAnimationKind.MonsterHeavySlam
            or ActionAnimationKind.SpinSlash
            or ActionAnimationKind.EarthSlam
            or ActionAnimationKind.ShadowDash
            or _ => "slash",
        };

    // A rig's skillClips table names the clip of each skill; skills it does not list fall back to the generic clips.
    private static string? SkillClip(CompiledVectorRig? rig, ActionAnimationKind kind) =>
        rig is not null && rig.SkillClips.TryGetValue(kind, out string? clip) ? clip : null;

    public static string ResolveMonsterFallbackClip(ActionAnimationKind kind) => kind switch
    {
        ActionAnimationKind.MonsterBowShot => "attack_bow",
        ActionAnimationKind.MonsterSpellCast => "attack_cast",
        ActionAnimationKind.MonsterHeavySlam => "attack_slam",
        ActionAnimationKind.None
        or ActionAnimationKind.Punch
        or ActionAnimationKind.SwordSlash
        or ActionAnimationKind.AxeChop
        or ActionAnimationKind.PickaxeMine
        or ActionAnimationKind.MonsterStrike
        or ActionAnimationKind.ConsumeItem
        or ActionAnimationKind.Hammer
        or ActionAnimationKind.Drink
        or ActionAnimationKind.Reach
        or ActionAnimationKind.Fell
        or ActionAnimationKind.Till
        or ActionAnimationKind.Sow
        or ActionAnimationKind.Pour
        or ActionAnimationKind.Pluck
        or ActionAnimationKind.Dig
        or ActionAnimationKind.Kneel
        or ActionAnimationKind.SpinSlash
        or ActionAnimationKind.ArcaneWave
        or ActionAnimationKind.SelfAura
        or ActionAnimationKind.BowShot
        or ActionAnimationKind.StaffCast
        or ActionAnimationKind.EarthSlam
        or ActionAnimationKind.ShadowDash
        or ActionAnimationKind.VolleyShot
        or ActionAnimationKind.FlameBurst
        or ActionAnimationKind.LightningStrike
        or ActionAnimationKind.GuardAegis
        or _ => "attack",
    };

    public static float ResolveMonsterRankHeight(CompiledVectorRig rig, MonsterRank rank)
    {
        float rankScale = rank switch
        {
            MonsterRank.Veteran => 1.05f,
            MonsterRank.Elite => 1.11f,
            MonsterRank.Champion => 1.17f,
            MonsterRank.Mythic => 1.24f,
            MonsterRank.Normal or MonsterRank.Boss or _ => 1.0f,
        };
        return rankScale > 1.0f ? rig.WorldHeight * rankScale : 0f;
    }

    // ADR-104 D4: a pet is smaller than its wild kin and grows visibly at level 10 and again at level 20.
    private static float PetScale(int level) => level >= 20 ? 0.95f : level >= 10 ? 0.8f : 0.65f;

    /// <summary>
    /// Gets the direction an actor is drawn facing: where it attacks, else where it faces, else where it moves, else
    /// south. Everything placed on a side of its body asks here.
    /// </summary>
    public static Vector2 Facing(in RemoteEntityView remote)
    {
        Vector2 facing = remote.FacingDirection.LengthSquared() > 1e-4f
            ? remote.FacingDirection
            : (remote.Velocity.LengthSquared() > 4f ? Vector2.Normalize(remote.Velocity) : new Vector2(0f, 1f));
        return MonsterAttackAnimator.ResolveFacing(remote.Attack, facing);
    }

    /// <summary>
    /// Gets the height an actor's rig is drawn at: monsters grow with their rank and pets with their level. Everything
    /// placed relative to an actor's head (name plate, health bar, costume) measures from this.
    /// </summary>
    public static float DrawnHeight(CompiledVectorRig rig, in RemoteEntityView remote)
    {
        float height = remote.Kind switch
        {
            EntityKind.Monster => ResolveMonsterRankHeight(rig, remote.Rank),
            EntityKind.Pet => rig.WorldHeight * PetScale(remote.Level),
            EntityKind.Player or EntityKind.Npc or EntityKind.Projectile or EntityKind.LootDrop or _ => 0f,
        };
        return height > 0f ? height : rig.WorldHeight;
    }

    public static float? ReleaseVfxProgress(ActionAnimationKind kind, byte comboStep, float progress)
    {
        HeroAttackStyle style = HeroAttackTiming.StyleOf(kind, comboStep);
        if (style == HeroAttackStyle.None)
        {
            return progress;
        }

        if (style is not (HeroAttackStyle.BowShot or HeroAttackStyle.StaffCast))
        {
            return null;
        }

        float contact = HeroAttackTiming.For(style).ContactFraction;
        return progress < contact ? null : (progress - contact) / MathF.Max(1e-4f, 1f - contact);
    }

    public static ActionState ShownAction(ActionState action, ImpactPresenter impact)
    {
        ArgumentNullException.ThrowIfNull(impact);
        if (!action.IsActive)
        {
            return action;
        }

        float shown = MathF.Min(impact.DisplayedProgress(in action), 0.9999f);
        return action with { RemainingSeconds = action.DurationSeconds * (1f - shown) };
    }

    public static Vector2 AttackLean(in ActionState action)
    {
        HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackTiming.StyleOf(action.Kind, action.ComboStep));
        Vector2 aim = action.AimDirection;
        return timing.Total > 0f && aim.LengthSquared() > 1e-4f
            ? Vector2.Normalize(aim) * timing.LeanAt(action.Progress)
            : Vector2.Zero;
    }
}
