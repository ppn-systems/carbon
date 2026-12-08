// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Compilation;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Pins the held-item pose (hand, item centre, rotation, scale) for every branch of the pose step. The values were
/// recorded from <c>VectorRigRenderer.ComputeHeldItemPose</c> before the step moved out of the renderer, so a change
/// here is a visible change to every drawn weapon.
/// </summary>
public sealed class EquippedItemPoseTests
{
    private const float Tolerance = 1e-4f;

    private static readonly Lazy<VectorArtLibrary> s_art = new(() =>
        VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory() ?? throw new InvalidOperationException("art root not found")));

    public static TheoryData<string, float, float, float, float, float, float> Golden => new()
    {
        { "rest_east", 103.83634f, 194.71976f, 104.695114f, 191.83803f, -0.49577183f, 0.47249997f },
        { "rest_west_mirrored", 96.16366f, 194.71976f, 96.19485f, 197.72656f, 2.345821f, 0.47249997f },
        { "legacy_swing_timer", 104.261925f, 195.44975f, 101.50918f, 196.65982f, 3.5128303f, 0.47249997f },
        { "slash_wrist_curve", 105.1325f, 194.52205f, 106.19093f, 197.33658f, 1.9964948f, 0.47249997f },
        { "slash_backhand_north", 104.7245f, 193.25f, 106.60588f, 195.59569f, 1.6802009f, 0.47249997f },
        { "bow_before_release", 106.118484f, 194.12305f, 109.124054f, 194.21477f, 0.8159045f, 0.47249997f },
        { "bow_after_release", 103.61581f, 194.72144f, 106.62138f, 194.8131f, 0.8158863f, 0.47249997f },
        { "spin_even", 103.83634f, 194.71976f, 104.695114f, 191.83803f, -0.49577183f, 0.47249997f },
        { "spin_odd", 96.16366f, 194.71976f, 96.19485f, 197.72656f, 2.345821f, 0.47249997f },
        { "punch_holding_item", 104.92242f, 194.57698f, 106.18919f, 192.2017f, -0.29545236f, 0.42299998f },
        { "staff_cast", 105.40297f, 194.7094f, 106.24696f, 196.15105f, 1.8265536f, 0.47249997f },
    };

    [Theory]
    [MemberData(nameof(Golden))]
    public void Compute_EachBranch_MatchesTheRecordedPose(string name, float handX, float handY, float centerX, float centerY, float rotation, float scale)
    {
        (_, ActionAnimationKind kind, uint item, byte combo, float progress, float swing, Direction8 dir, bool mirror) =
            Array.Find(EquippedItemPoseCases.All, c => c.Name == name);
        CompiledVectorRig rig = s_art.Value.DefaultCharacterRig ?? throw new InvalidOperationException("hero");
        s_art.Value.TryGetItem(item, out CompiledItemVectorArt? itemArt).Should().BeTrue();
        ActionState action = EquippedItemPoseCases.Action(kind, item, combo, progress);
        BonePose arm = EquippedItemPoseCases.Arm(in action);

        HeldItemPose pose = EquippedItemPose.Compute(rig, itemArt!, new Vector2(100f, 200f), dir, 0.5f, mirror, in arm, in action, swing, 1.1f, 0.9f);

        pose.Hand.X.Should().BeApproximately(handX, Tolerance, name);
        pose.Hand.Y.Should().BeApproximately(handY, Tolerance, name);
        pose.Center.X.Should().BeApproximately(centerX, Tolerance, name);
        pose.Center.Y.Should().BeApproximately(centerY, Tolerance, name);
        pose.Rotation.Should().BeApproximately(rotation, Tolerance, name);
        pose.Scale.Should().BeApproximately(scale, Tolerance, name);
    }

    [Fact]
    public void TryBowString_DrawsUntilReleaseThenStops()
    {
        HeldItemPose held = new(Vector2.Zero, new Vector2(10f, 20f), 0f, 2f);
        HeroAttackTiming bow = HeroAttackTiming.For(HeroAttackStyle.BowShot);

        EquippedItemPose.TryBowString(EquippedItemPoseCases.Action(ActionAnimationKind.BowShot, 0U, 0, 0f), in held, out BowStringPose rest).Should().BeTrue();
        rest.Nock.Should().Be(new Vector2(10f + (-3.2f * 2f), 20f), "nothing is pulled at the start of the draw");
        rest.TopLimb.Should().Be(new Vector2(10f + (-3.2f * 2f), 20f + (-8.2f * 2f)));
        rest.ArrowTip.Should().Be(new Vector2(10f + (9.2f * 2f), 20f));

        float apex = HeroAttackPose.ApexShareOfAnticipation * bow.ContactFraction;
        EquippedItemPose.TryBowString(EquippedItemPoseCases.Action(ActionAnimationKind.BowShot, 0U, 0, apex), in held, out BowStringPose drawn).Should().BeTrue();
        drawn.Nock.X.Should().BeApproximately(10f + ((-3.2f - 4.6f) * 2f), Tolerance, "fully drawn at the apex");

        EquippedItemPose.TryBowString(EquippedItemPoseCases.Action(ActionAnimationKind.BowShot, 0U, 0, bow.ContactFraction + 0.01f), in held, out _).Should().BeFalse("released");
        EquippedItemPose.TryBowString(ActionState.None, in held, out _).Should().BeFalse();
    }

    [Fact]
    public void TryStaffFocus_PulsesWithTheCast()
    {
        HeldItemPose held = new(Vector2.Zero, Vector2.Zero, 0f, 1f);

        EquippedItemPose.TryStaffFocus(EquippedItemPoseCases.Action(ActionAnimationKind.StaffCast, 0U, 0, 0.5f), in held, out StaffFocusPose peak).Should().BeTrue();
        peak.Focus.Should().Be(new Vector2(6.2f, -6.2f));
        peak.RingRadius.Should().BeApproximately(10f, Tolerance);
        peak.CoreRadius.Should().BeApproximately(4.2f, Tolerance);
        peak.Alpha.Should().Be(220);

        EquippedItemPose.TryStaffFocus(EquippedItemPoseCases.Action(ActionAnimationKind.StaffCast, 0U, 0, 0f), in held, out StaffFocusPose start).Should().BeTrue();
        start.Alpha.Should().Be(40, "the ring never fades out completely");
        EquippedItemPose.TryStaffFocus(EquippedItemPoseCases.Action(ActionAnimationKind.SwordSlash, 0U, 0, 0.5f), in held, out _).Should().BeFalse();
    }
}
