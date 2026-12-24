// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Items.Definitions;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Networking.Player;

/// <summary>Chooses the local action animation and its length for an item swing or a skill cast.</summary>
internal static class ActionAnimationRules
{
    /// <summary>
    /// Gets the swing animation for the held item: a tool chops or mines, a bow or staff shoots, a melee weapon slashes,
    /// and anything else (nothing held, a material, a piece of armour) is a punch.
    /// </summary>
    internal static ActionAnimationKind ResolveActionKind(ItemArchetype? archetype)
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

    /// <summary>Gets the action animation a skill plays.</summary>
    internal static ActionAnimationKind MapSkillAnimKind(SkillAnimationArchetype anim) => anim switch
    {
        SkillAnimationArchetype.SpinSlash => ActionAnimationKind.SpinSlash,
        SkillAnimationArchetype.ArcaneWave => ActionAnimationKind.ArcaneWave,
        SkillAnimationArchetype.EarthSlam => ActionAnimationKind.EarthSlam,
        SkillAnimationArchetype.ShadowDash => ActionAnimationKind.ShadowDash,
        SkillAnimationArchetype.VolleyShot => ActionAnimationKind.VolleyShot,
        SkillAnimationArchetype.FlameBurst => ActionAnimationKind.FlameBurst,
        SkillAnimationArchetype.LightningStrike => ActionAnimationKind.LightningStrike,
        SkillAnimationArchetype.GuardAegis => ActionAnimationKind.GuardAegis,
        SkillAnimationArchetype.UnarmedFist or SkillAnimationArchetype.BladeEdge or SkillAnimationArchetype.StaffFocus or
        SkillAnimationArchetype.BowString or SkillAnimationArchetype.AxeCleaver or SkillAnimationArchetype.PickaxeStrike or
        SkillAnimationArchetype.SelfAura or _ => ActionAnimationKind.SelfAura,
    };

    /// <summary>
    /// Gets the local action length: a hero attack lasts its <see cref="HeroAttackTiming"/> (the clip and the server's
    /// damage tick line up, <c>docs/art/combat-animation.md</c> §3.1); skills and other actions keep fixed lengths.
    /// </summary>
    internal static float ResolveActionDuration(ActionAnimationKind kind, byte comboStep)
    {
        HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackTiming.StyleOf(kind, comboStep));
        return timing.Total > 0f ? timing.Total : ActionDurations.Seconds(kind);
    }
}
