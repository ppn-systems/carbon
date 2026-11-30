// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Items.Definitions;
using Carbon.Items.Progression;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Resolves client-side action animation kinds and clip durations for held items and skills.
/// </summary>
internal static class ActionAnimationResolver
{
    public static ActionAnimationKind ResolveActionKind(ItemArchetype? archetype)
    {
        if (archetype is null)
        {
            return ActionAnimationKind.Punch;
        }

        if (archetype.Category == ItemCategory.Placeable)
        {
            return ActionAnimationKind.PlaceStructure;
        }

        if (archetype.Category == ItemCategory.Consumable)
        {
            return ActionAnimationKind.ConsumeItem;
        }

        if (archetype.Category == ItemCategory.Tool)
        {
            return (archetype.Capabilities & ToolCapabilities.MineMineral) != 0
                ? ActionAnimationKind.PickaxeMine
                : ActionAnimationKind.AxeChop;
        }

        if (archetype.Category == ItemCategory.Weapon && archetype.ProjectileSpeed > 0f)
        {
            return (archetype.Capabilities & ToolCapabilities.MagicFocus) != 0
                ? ActionAnimationKind.StaffCast
                : ActionAnimationKind.BowShot;
        }

        return archetype.Category == ItemCategory.Weapon ? ActionAnimationKind.SwordSlash : ActionAnimationKind.Punch;
    }

    public static ActionAnimationKind MapSkillAnimKind(SkillAnimArchetype anim) => anim switch
    {
        SkillAnimArchetype.SpinSlash => ActionAnimationKind.SpinSlash,
        SkillAnimArchetype.ArcaneWave => ActionAnimationKind.ArcaneWave,
        SkillAnimArchetype.EarthSlam => ActionAnimationKind.EarthSlam,
        SkillAnimArchetype.ShadowDash => ActionAnimationKind.ShadowDash,
        SkillAnimArchetype.VolleyShot => ActionAnimationKind.VolleyShot,
        SkillAnimArchetype.FlameBurst => ActionAnimationKind.FlameBurst,
        SkillAnimArchetype.LightningStrike => ActionAnimationKind.LightningStrike,
        SkillAnimArchetype.GuardAegis => ActionAnimationKind.GuardAegis,
        SkillAnimArchetype.UnarmedFist or SkillAnimArchetype.BladeEdge or SkillAnimArchetype.StaffFocus or
        SkillAnimArchetype.BowString or SkillAnimArchetype.AxeCleaver or SkillAnimArchetype.PickaxeStrike or
        SkillAnimArchetype.SelfAura or _ => ActionAnimationKind.SelfAura,
    };

    public static float ResolveActionDuration(ActionAnimationKind kind, byte comboStep)
    {
        HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackTiming.StyleOf(kind, comboStep));
        return timing.Total > 0f ? timing.Total : ResolveFixedActionDuration(kind);
    }

    private static float ResolveFixedActionDuration(ActionAnimationKind kind) => kind switch
    {
        ActionAnimationKind.AxeChop => 0.30f,
        ActionAnimationKind.PickaxeMine => 0.30f,
        ActionAnimationKind.BowShot => 0.26f,
        ActionAnimationKind.StaffCast => 0.28f,
        ActionAnimationKind.ConsumeItem => 0.24f,
        ActionAnimationKind.PlaceStructure => 0.20f,
        ActionAnimationKind.SpinSlash => 0.42f,
        ActionAnimationKind.ArcaneWave => 0.45f,
        ActionAnimationKind.SelfAura => 0.48f,
        ActionAnimationKind.EarthSlam => 0.46f,
        ActionAnimationKind.ShadowDash => 0.32f,
        ActionAnimationKind.VolleyShot => 0.30f,
        ActionAnimationKind.FlameBurst => 0.38f,
        ActionAnimationKind.LightningStrike => 0.38f,
        ActionAnimationKind.GuardAegis => 0.48f,
        ActionAnimationKind.SwordSlash
            or ActionAnimationKind.MonsterStrike
            or ActionAnimationKind.MonsterBowShot
            or ActionAnimationKind.MonsterSpellCast
            or ActionAnimationKind.MonsterHeavySlam
            or ActionAnimationKind.Punch
            or ActionAnimationKind.None
            or _ => 0.24f,
    };
}
