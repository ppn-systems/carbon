// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Characters.Equipment;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Animation.Directions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Pins the held-item pose (hand, item centre, rotation, scale) for every branch of the pose step. The values were
/// recorded from the step itself (rest poses of prompt 144), so a change here is a visible change to every drawn
/// weapon.
/// </summary>
public sealed class EquippedItemPoseTests
{
    private const float Tolerance = 1e-4f;

    private static readonly Lazy<VectorArtLibrary> s_art = new(() =>
        VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory() ?? throw new InvalidOperationException("art root not found")));

    public static TheoryData<string, float, float, float, float, float, float> Golden => new()
    {
        { "rest_east", 101.536667f, 194.521866f, 102.948357f, 191.866867f, -0.296706021f, 0.472499967f },
        { "rest_west_mirrored", 98.4633331f, 194.521866f, 97.0516434f, 191.866867f, 5.00909472f, 0.472499967f },
        { "swing_timer_only", 104.261925f, 195.449753f, 101.509178f, 196.659821f, 3.51283026f, 0.472499967f },
        { "slash_wrist_curve", 102.864052f, 194.889038f, 103.922485f, 197.703568f, 1.99649477f, 0.472499967f },
        { "slash_backhand_north", 104.724503f, 193.25f, 106.605881f, 195.595703f, 1.68020105f, 0.472499967f },
        { "bow_before_release", 104.031532f, 194.937805f, 107.037102f, 195.029526f, 0.815904498f, 0.472499967f },
        { "bow_after_release", 101.331093f, 194.429749f, 104.33667f, 194.521408f, 0.815886319f, 0.472499967f },
        { "spin_even", 101.536667f, 194.521866f, 102.948357f, 191.866867f, -0.296706021f, 0.472499967f },
        { "spin_odd", 98.4633331f, 194.521866f, 97.0516434f, 191.866867f, 5.00909472f, 0.472499967f },
        { "punch_holding_item", 102.634384f, 194.850739f, 103.901161f, 192.475464f, -0.295452356f, 0.422999978f },
        { "staff_cast", 105.402969f, 194.709396f, 106.246964f, 196.151047f, 1.82655358f, 0.472499967f },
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

        HeldItemPose pose = EquippedItemPose.Compute(rig, itemArt!, new Vector2(100f, 200f), dir, 0.5f, mirror, in arm, in action, swing, HeldRest.Weight(in action), 1.1f, 0.9f);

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
