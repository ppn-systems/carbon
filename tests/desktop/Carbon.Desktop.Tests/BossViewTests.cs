// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Bosses and raiders read from every side: each view is a drawing of its own, with a clear face.</summary>
public sealed class BossViewTests
{
    private const ushort OrcShaman = 106;
    private const ushort CrimsonDemon = 107;
    private const ushort OrcWarlord = 108;
    private const ushort CrimsonOverlord = 115;
    private const ushort GlacialTitan = 116;
    private const ushort GnollRaider = 132;
    private const ushort GnollTrapper = 133;
    private const ushort SunScarabPharaoh = 138;
    private const ushort TidecallerHydra = 139;
    private const ushort GnollWarchief = 140;

    /// <summary>No eye is wider or taller than this, in design units; a brow, a horn or a skull is.</summary>
    private const float LargestEye = 5.5f;

    private static readonly VectorArtLibrary s_art =
        VectorArtLibrary.LoadOrDefault() ?? throw new InvalidOperationException("resources/art must be available");

    [Theory]
    [InlineData(OrcShaman)]
    [InlineData(CrimsonDemon)]
    [InlineData(OrcWarlord)]
    [InlineData(CrimsonOverlord)]
    [InlineData(GlacialTitan)]
    [InlineData(GnollRaider)]
    [InlineData(GnollTrapper)]
    [InlineData(SunScarabPharaoh)]
    [InlineData(GnollWarchief)]
    public void Profile_OfABossOrRaider_IsNotItsFrontWithAFeatureTakenAway(ushort archetype)
    {
        CompiledVectorRig rig = Rig(archetype);

        foreach (VectorBoneId bone in new[] { VectorBoneId.Body, VectorBoneId.Head })
        {
            rig.Shapes.Should().Contain(s => s.Bone == bone && s.IsSeenFrom(RigView.Side), "{0} has a {1} seen sideways", rig.Id, bone);
            rig.Shapes.Should().NotContain(
                s => s.Bone == bone && s.IsSeenFrom(RigView.Side) && s.IsSeenFrom(RigView.Front),
                "the {1} of {0} in profile is drawn as a profile", rig.Id, bone);
        }
    }

    [Theory]
    [InlineData(OrcShaman)]
    [InlineData(CrimsonDemon)]
    [InlineData(OrcWarlord)]
    [InlineData(CrimsonOverlord)]
    [InlineData(GlacialTitan)]
    [InlineData(GnollRaider)]
    [InlineData(GnollTrapper)]
    [InlineData(SunScarabPharaoh)]
    [InlineData(GnollWarchief)]
    public void Profile_AtItsEyeMarker_ShowsOneEyeUnderNothing(ushort archetype)
    {
        CompiledVectorRig rig = Rig(archetype);
        Vector2 eye = rig.Markers.EyesSide[0];

        CompiledVectorShape seen = Topmost(rig, RigView.Side, eye);

        Extent(seen).Should().BeLessThanOrEqualTo(LargestEye, "nothing lies over the eye of {0}", rig.Id);
        Over(rig, RigView.Side, eye with { X = -eye.X }).Select(s => s.Color).LastOrDefault()
            .Should().NotBe(seen.Color, "{0} seen sideways has one eye", rig.Id);
    }

    [Theory]
    [InlineData(OrcShaman)]
    [InlineData(CrimsonDemon)]
    [InlineData(OrcWarlord)]
    [InlineData(CrimsonOverlord)]
    [InlineData(GlacialTitan)]
    [InlineData(GnollRaider)]
    [InlineData(GnollTrapper)]
    [InlineData(SunScarabPharaoh)]
    [InlineData(TidecallerHydra)]
    [InlineData(GnollWarchief)]
    public void FrontView_AtItsEyeMarkers_ShowsTheEyesUnderNothing(ushort archetype)
    {
        CompiledVectorRig rig = Rig(archetype);

        foreach (Vector2 eye in rig.Markers.Eyes)
        {
            Extent(Topmost(rig, RigView.Front, eye)).Should().BeLessThanOrEqualTo(LargestEye, "nothing lies over the eye of {0}", rig.Id);
        }
    }

    [Theory]
    [InlineData(OrcShaman)]
    [InlineData(CrimsonDemon)]
    [InlineData(OrcWarlord)]
    [InlineData(CrimsonOverlord)]
    [InlineData(GlacialTitan)]
    [InlineData(GnollRaider)]
    [InlineData(GnollTrapper)]
    [InlineData(SunScarabPharaoh)]
    [InlineData(TidecallerHydra)]
    [InlineData(GnollWarchief)]
    public void BackView_AtTheEyes_ShowsNoEye(ushort archetype)
    {
        CompiledVectorRig rig = Rig(archetype);

        foreach (Vector2 eye in rig.Markers.Eyes)
        {
            Topmost(rig, RigView.Back, eye).Color.Should().NotBe(Topmost(rig, RigView.Front, eye).Color, "{0} has no eyes behind", rig.Id);
        }
    }

    [Theory]
    [InlineData(CrimsonOverlord, 2.4f, -24.5f)]
    [InlineData(GlacialTitan, 0f, -24f)]
    [InlineData(TidecallerHydra, 0f, -4f)]
    [InlineData(GnollWarchief, 0f, -15f)]
    [InlineData(GnollRaider, 2.4f, -16.5f)]
    [InlineData(GnollTrapper, 2.4f, -16.5f)]
    public void BackView_WhereTheFrontHasItsGemOrBelly_ShowsSomethingElse(ushort archetype, float x, float y)
    {
        CompiledVectorRig rig = Rig(archetype);
        Vector2 chest = new(x, y);

        Topmost(rig, RigView.Back, chest).Color.Should().NotBe(Topmost(rig, RigView.Front, chest).Color, "{0} has a back", rig.Id);
    }

    [Theory]
    [InlineData(GnollRaider)]
    [InlineData(GnollTrapper)]
    [InlineData(GnollWarchief)]
    public void FrontView_OfAGnoll_KeepsItsMuzzleOffTheChest(ushort archetype)
    {
        CompiledVectorRig rig = Rig(archetype);
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);

        foreach (CompiledVectorShape shape in rig.Shapes)
        {
            if (shape.Bone == VectorBoneId.Head && shape.IsSeenFrom(RigView.Front))
            {
                shape.Grow(ref min, ref max);
            }
        }

        max.Y.Should().BeLessThan(-17f, "the head of {0} ends above its chest", rig.Id);
    }

    [Fact]
    public void Legs_OfTheScarab_AreLighterThanItsWingCase()
    {
        CompiledVectorRig rig = Rig(SunScarabPharaoh);
        float wingCase = Light(Topmost(rig, RigView.Front, new Vector2(8f, -17f)));

        CompiledVectorShape[] limbs =
        [
            .. rig.Shapes.Where(s => s.Kind == VectorShapeKind.Capsule && s.Bone is VectorBoneId.LegLeft or VectorBoneId.LegRight
                && s.IsSeenFrom(RigView.Front)),
        ];

        limbs.Should().NotBeEmpty();
        limbs.Should().OnlyContain(s => Light(s) > wingCase, "a leg stands out against the shell it starts under");
    }

    [Fact]
    public void Joints_OfARigWithSidePivots_MoveInProfileAlone()
    {
        CompiledVectorRig rig = Rig(CrimsonOverlord);

        Vector2 front = rig.GetBonePivot(VectorBoneId.ArmFront, RigView.Front);

        front.Should().Be(rig.GetBonePivot(VectorBoneId.ArmFront));
        rig.GetBonePivot(VectorBoneId.ArmFront, RigView.Back).Should().Be(front);
        rig.GetBonePivot(VectorBoneId.ArmFront, RigView.Side).Should().NotBe(front);
    }

    private static CompiledVectorRig Rig(ushort archetype)
    {
        s_art.TryGetMonster(archetype, out CompiledVectorRig? rig).Should().BeTrue();
        return rig!;
    }

    /// <summary>The shape that shows at <paramref name="point"/>: the last one drawn over it.</summary>
    private static CompiledVectorShape Topmost(CompiledVectorRig rig, RigView view, Vector2 point) => Over(rig, view, point).Last();

    // Everything drawn over a point, in the order it is drawn: from behind, the cape comes after everything else.
    private static IEnumerable<CompiledVectorShape> Over(CompiledVectorRig rig, RigView view, Vector2 point) => rig.Shapes
        .Where(s => s.IsSeenFrom(view) && Covers(s, point))
        .OrderBy(s => view == RigView.Back && s.Bone == VectorBoneId.Cape);

    private static bool Covers(in CompiledVectorShape shape, Vector2 point) => shape.Kind switch
    {
        VectorShapeKind.Rect => point.X >= shape.P0.X && point.X <= shape.P0.X + shape.P1.X
            && point.Y >= shape.P0.Y && point.Y <= shape.P0.Y + shape.P1.Y,
        VectorShapeKind.Ellipse => ((point - shape.P0) / shape.P1).LengthSquared() <= 1f,
        VectorShapeKind.Capsule or VectorShapeKind.Line => DistanceToSegment(point, shape.P0, shape.P1) <= shape.Thickness / 2f,
        VectorShapeKind.Polygon => InsideConvex(point, shape.PolygonPoints!),
        VectorShapeKind.Ring or _ => false,
    };

    private static float DistanceToSegment(Vector2 point, Vector2 from, Vector2 to)
    {
        Vector2 along = to - from;
        float t = Math.Clamp(Vector2.Dot(point - from, along) / MathF.Max(along.LengthSquared(), 1e-6f), 0f, 1f);
        return Vector2.Distance(point, from + (along * t));
    }

    private static bool InsideConvex(Vector2 point, Vector2[] corners)
    {
        bool left = false;
        bool right = false;
        for (int i = 0; i < corners.Length; i++)
        {
            Vector2 edge = corners[(i + 1) % corners.Length] - corners[i];
            Vector2 to = point - corners[i];
            float turn = (edge.X * to.Y) - (edge.Y * to.X);
            left |= turn < 0f;
            right |= turn > 0f;
        }

        return !(left && right);
    }

    private static float Extent(in CompiledVectorShape shape)
    {
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        shape.Grow(ref min, ref max);
        return MathF.Max(max.X - min.X, max.Y - min.Y);
    }

    private static float Light(in CompiledVectorShape shape) =>
        (0.2126f * shape.Color.R) + (0.7152f * shape.Color.G) + (0.0722f * shape.Color.B);
}
