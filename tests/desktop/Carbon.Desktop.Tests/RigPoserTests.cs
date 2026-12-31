// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Characters.Equipment;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class RigPoserTests
{
    [Theory]
    [InlineData("base_hero.cvg.json", "downed")]
    [InlineData("base_hero.cvg.json", "sleep")]
    [InlineData("human_female.cvg.json", "downed")]
    [InlineData("human_female.cvg.json", "sleep")]
    public void Pose_LyingInProfile_KeepsTheShoulderOnTheTorso(string file, string clip)
    {
        CompiledVectorRig rig = HeroArt.Rig(file);
        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        rig.EvaluatePose(clip, "idle", 1f, isNormalized: true, bones);

        _ = RigPoser.Pose(rig, bones, RigView.Side, clip, null, ActionState.None, 0f);

        Vector2 onArm = new ShapePlacement(rig.GetBonePivot(VectorBoneId.ArmFront), in bones[(int)VectorBoneId.ArmFront], Vector2.Zero, 1f, 1f).Place(RigPoser.ProfileNearShoulder);
        Vector2 onBody = new ShapePlacement(rig.GetBonePivot(VectorBoneId.Body), in bones[(int)VectorBoneId.Body], Vector2.Zero, 1f, 1f).Place(RigPoser.ProfileNearShoulder);
        Vector2.Distance(onArm, onBody).Should().BeLessThan(3.5f, "the clip itself parts them by up to 3.3; turned about the shoulder they part by more than 5");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IsRaised_TheEatingHand_PassesInFrontOfTheHead(bool profile)
    {
        RigView view = profile ? RigView.Side : RigView.Front;
        CompiledVectorRig rig = HeroArt.Rig("base_hero.cvg.json");
        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];

        rig.EvaluatePose("eat", "idle", 0.35f, isNormalized: true, bones);
        _ = RigPoser.Pose(rig, bones, view, "eat", null, ActionState.None, 0f);
        RigPoser.IsRaised(rig, bones, view, VectorBoneId.ArmFront, "eat").Should().BeTrue();

        rig.EvaluatePose("idle", "idle", 0f, isNormalized: true, bones);
        _ = RigPoser.Pose(rig, bones, view, "idle", null, ActionState.None, 0f);
        RigPoser.IsRaised(rig, bones, view, VectorBoneId.ArmFront, "idle").Should().BeFalse();
    }

    [Theory]
    [InlineData("downed")]
    [InlineData("swim")]
    public void Pose_WhileTheHandsAreBusy_GivesTheSwordNoRestPose(string clip)
    {
        CompiledVectorRig rig = HeroArt.Rig("base_hero.cvg.json");
        HeroArt.Library.TryGetItem(3, out CompiledItemVectorArt? sword).Should().BeTrue();
        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        rig.EvaluatePose(clip, "idle", 0.5f, isNormalized: true, bones);

        float weight = RigPoser.Pose(rig, bones, RigView.Back, clip, sword, ActionState.None, 0f);
        HeldItemPose held = EquippedItemPose.Compute(rig, sword!, Vector2.Zero, Direction8.North, 1f, false, in bones[(int)VectorBoneId.ArmFront], ActionState.None, 0f, weight);

        weight.Should().Be(0f);
        held.Hand.Should().Be(
            EquippedItemPose.Hand(rig, Vector2.Zero, Direction8.North, 1f, false, in bones[(int)VectorBoneId.ArmFront]),
            "the sword is in the hand, not at its standing place on the back");
    }

    [Theory]
    [InlineData("eat", false)]
    [InlineData("downed", false)]
    [InlineData("sleep", false)]
    [InlineData("idle", true)]
    public void DrawEntityRig_EatingOrLying_LeavesTheHeldItemOut(string clip, bool drawn)
    {
        CompiledVectorRig rig = HeroArt.Rig("base_hero.cvg.json");
        HeroArt.Library.TryGetItem(3, out CompiledItemVectorArt? sword).Should().BeTrue();
        using HeadlessGeometry geometry = new(1.5f);

        VectorRigRenderer.DrawEntityRig(geometry.Batch, rig, new Vector2(100f, 100f), Direction8.East, clip, 0.4f, isNormalized: false);
        int emptyHanded = geometry.VertexCount;
        geometry.Clear();
        VectorRigRenderer.DrawEntityRig(geometry.Batch, rig, new Vector2(100f, 100f), Direction8.East, clip, 0.4f, isNormalized: false, equippedItem: sword);

        // The bare fist is part of the empty-handed figure too, so only the item tells them apart.
        (geometry.VertexCount > emptyHanded).Should().Be(drawn);
    }

    [Theory]
    [InlineData("base_hero.cvg.json", Direction8.South, false)]
    [InlineData("base_hero.cvg.json", Direction8.East, false)]
    [InlineData("base_hero.cvg.json", Direction8.South, true)]
    [InlineData("base_hero.cvg.json", Direction8.East, true)]
    [InlineData("human_female.cvg.json", Direction8.South, false)]
    [InlineData("human_female.cvg.json", Direction8.East, false)]
    public void Pose_ASwordAtRest_ShowsMostOfItsBladeBesideTheBody(string file, Direction8 direction, bool armoured)
    {
        CompiledVectorRig rig = HeroArt.Rig(file);
        HeroArt.Library.TryGetItem(3, out CompiledItemVectorArt? sword).Should().BeTrue();
        using HeadlessGeometry geometry = new(1.5f);
        Vector2 foot = new(100f, 100f);
        float scale = rig.WorldHeight / rig.DesignHeight;
        VectorRigRenderer.DrawEntityRig(
            geometry.Batch, rig, foot, direction, "idle", 0f, isNormalized: false,
            equipment: armoured ? new VisualEquipmentLoadout(17, 18, 19, 20) : default, art: HeroArt.Library);

        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        rig.EvaluatePose("idle", "idle", 0f, isNormalized: false, bones);
        RigView view = direction == Direction8.South ? RigView.Front : RigView.Side;
        float weight = RigPoser.Pose(rig, bones, view, "idle", sword, ActionState.None, 0f);
        HeldItemPose held = EquippedItemPose.Compute(rig, sword!, foot, direction, scale, false, in bones[(int)VectorBoneId.ArmFront], ActionState.None, 0f, weight);

        // The blade starts past the guard, a quarter of the way from grip to tip.
        int outside = 0;
        const int Points = 20;
        for (int i = 0; i < Points; i++)
        {
            Vector2 point = held.ToWorld(Vector2.Lerp(sword!.GripPoint, sword.TipPoint, 0.25f + (0.75f * i / (Points - 1))));
            outside += Covered(geometry, point) ? 0 : 1;
        }

        outside.Should().BeGreaterThanOrEqualTo(Points * 6 / 10);
    }

    // Whether an opaque triangle of the figure lies over the point.
    private static bool Covered(HeadlessGeometry geometry, Vector2 point)
    {
        ReadOnlySpan<VertexColor> vertices = geometry.Vertices;
        ReadOnlySpan<ushort> indices = geometry.Indices;
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            VertexColor a = vertices[indices[i]];
            if ((a.Color >> 24) < 255)
            {
                continue;
            }

            float ab = Side(Flat(a), Flat(vertices[indices[i + 1]]), point);
            float bc = Side(Flat(vertices[indices[i + 1]]), Flat(vertices[indices[i + 2]]), point);
            float ca = Side(Flat(vertices[indices[i + 2]]), Flat(a), point);
            if ((ab > 0f && bc > 0f && ca > 0f) || (ab < 0f && bc < 0f && ca < 0f))
            {
                return true;
            }
        }

        return false;
    }

    private static Vector2 Flat(VertexColor vertex) => new(vertex.Position.X, vertex.Position.Y);

    private static float Side(Vector2 from, Vector2 to, Vector2 point) =>
        ((to.X - from.X) * (point.Y - from.Y)) - ((to.Y - from.Y) * (point.X - from.X));
}
