// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Items.Definitions;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Networking.Player;

/// <summary>Chooses the action animation for an item swing, an act or a skill cast.</summary>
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

    /// <summary>Gets the animation of an act (ADR-135): a swing is that of <paramref name="held"/>.</summary>
    internal static ActionAnimationKind KindOf(PlayerAct act, ItemArchetype? held) => act switch
    {
        PlayerAct.Swing => ResolveActionKind(held),
        PlayerAct.Eat => ActionAnimationKind.ConsumeItem,
        PlayerAct.Drink => ActionAnimationKind.Drink,
        PlayerAct.Reach => ActionAnimationKind.Reach,
        PlayerAct.Hammer => ActionAnimationKind.Hammer,
        PlayerAct.Fell => ActionAnimationKind.Fell,
        PlayerAct.Till => ActionAnimationKind.Till,
        PlayerAct.Sow => ActionAnimationKind.Sow,
        PlayerAct.Pour => ActionAnimationKind.Pour,
        PlayerAct.Pluck => ActionAnimationKind.Pluck,
        PlayerAct.Dig => ActionAnimationKind.Dig,
        PlayerAct.Kneel => ActionAnimationKind.Kneel,
        PlayerAct.None or _ => ActionAnimationKind.None,
    };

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
}
