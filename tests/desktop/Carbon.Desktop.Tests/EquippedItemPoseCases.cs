// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.VectorArt.Animation;
using Carbon.Graphics.Animation.Directions;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Tests;

/// <summary>The held-item pose cases <c>EquippedItemPoseTests</c> pins: one per branch of the pose step.</summary>
internal static class EquippedItemPoseCases
{
    /// <summary>Gets every case: name, action, item, combo step, progress, legacy swing timer, facing, mirrored.</summary>
    public static (string Name, ActionAnimationKind Kind, uint Item, byte Combo, float Progress, float SwingTimer, Direction8 Dir, bool Mirror)[] All { get; } =
    [
        ("rest_east", ActionAnimationKind.None, StarterGameCatalog.IronSword, 0, 0f, 0f, Direction8.East, false),
        ("rest_west_mirrored", ActionAnimationKind.None, StarterGameCatalog.IronSword, 0, 0f, 0f, Direction8.West, true),
        ("legacy_swing_timer", ActionAnimationKind.None, StarterGameCatalog.IronSword, 0, 0f, 0.1f, Direction8.South, false),
        ("slash_wrist_curve", ActionAnimationKind.SwordSlash, StarterGameCatalog.IronSword, 0, 0.45f, 0f, Direction8.East, false),
        ("slash_backhand_north", ActionAnimationKind.SwordSlash, StarterGameCatalog.IronSword, 1, 0.6f, 0f, Direction8.North, false),
        ("bow_before_release", ActionAnimationKind.BowShot, StarterGameCatalog.IronSword, 0, 0.2f, 0f, Direction8.East, false),
        ("bow_after_release", ActionAnimationKind.BowShot, StarterGameCatalog.IronSword, 0, 0.8f, 0f, Direction8.East, false),
        ("spin_even", ActionAnimationKind.SpinSlash, StarterGameCatalog.IronSword, 0, 0.4f, 0f, Direction8.East, false),
        ("spin_odd", ActionAnimationKind.SpinSlash, StarterGameCatalog.IronSword, 1, 0.7f, 0f, Direction8.West, true),
        ("punch_holding_item", ActionAnimationKind.Punch, StarterGameCatalog.WoodAxe, 0, 0.5f, 0f, Direction8.East, false),
        ("staff_cast", ActionAnimationKind.StaffCast, StarterGameCatalog.ArcaneStaff, 0, 0.5f, 0f, Direction8.South, false),
    ];

    /// <summary>Builds the action at <paramref name="progress"/>, aimed east-south-east.</summary>
    public static ActionState Action(ActionAnimationKind kind, uint item, byte combo, float progress)
    {
        if (kind == ActionAnimationKind.None)
        {
            return ActionState.None;
        }

        float total = HeroAttackTiming.For(HeroAttackTiming.StyleOf(kind, combo)).Total;
        return new ActionState(kind, total, total * (1f - progress), Vector2.Normalize(new Vector2(1f, 0.4f)), item, combo);
    }

    /// <summary>A fixed, non-trivial front-arm bone, so the pose depends on every input.</summary>
    public static BonePose Arm(in ActionState action)
    {
        BonePose arm = BonePose.Identity;
        arm.RotRad = action.IsActive ? -0.6f + action.Progress : 0.15f;
        arm.Dx = 0.5f;
        arm.Dy = -0.25f;
        arm.ScaleX = 1.05f;
        arm.ScaleY = 0.95f;
        return arm;
    }
}
