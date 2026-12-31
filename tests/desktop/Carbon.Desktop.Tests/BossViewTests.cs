// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Motion;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.VectorArt.Rendering.Rigs;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Vertices;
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
    private const ushort TundraYeti = 136;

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
    [InlineData(GnollRaider, 0f, -13f)]
    [InlineData(GnollTrapper, 0f, -13f)]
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

    [Theory]
    [InlineData(CrimsonDemon)]
    [InlineData(GlacialTitan)]
    public void Profile_WithARaisedArm_DrawsTheHeadOverIt(ushort archetype)
    {
        CompiledVectorRig rig = Rig(archetype);
        VectorBoneId[] drawn = [.. rig.Shapes.Where(static s => s.IsSeenFrom(RigView.Side)).Select(static s => s.Bone)];

        Array.LastIndexOf(drawn, VectorBoneId.ArmFront).Should().BeLessThan(
            Array.IndexOf(drawn, VectorBoneId.Head), "no fist of {0} comes over its face, however high it is raised", rig.Id);
    }

    [Fact]
    public void Profile_OfTheDemon_ShowsItsNearArmAgainstADarkerTrunk()
    {
        CompiledVectorRig rig = Rig(CrimsonDemon);
        CompiledVectorShape trunk = rig.Shapes.First(static s => s.Bone == VectorBoneId.Body && s.IsSeenFrom(RigView.Side));
        CompiledVectorShape arm = rig.Shapes.First(static s => s.Bone == VectorBoneId.ArmFront && s.IsSeenFrom(RigView.Side));

        Light(arm).Should().BeGreaterThan(Light(trunk) * 1.4f, "an arm that swings across the trunk stays apart from it");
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

    [Fact]
    public void Shapes_AuthoredNotSide_AreDrawnFrontAndBackAlone()
    {
        CompiledVectorRig rig = Rig(CrimsonDemon);

        CompiledVectorShape[] authored = [.. rig.Shapes.Where(static s => s.Facing == VectorFacingFilter.NotSide)];

        authored.Should().NotBeEmpty();
        authored.Should().OnlyContain(s => s.IsSeenFrom(RigView.Front) && s.IsSeenFrom(RigView.Back) && !s.IsSeenFrom(RigView.Side));
    }

    [Theory]
    [InlineData(50f)]
    [InlineData(-50f)]
    public void Compose_AGestureSlidingALimbOfAProfileWithSideJoints_TakesItNoFurtherThanTheMiddle(float slide)
    {
        CompiledVectorRig rig = Rig(CrimsonOverlord);
        float at = MiddleInProfile(rig, VectorBoneId.ArmFront);

        float slid = Added(rig, VectorBoneId.ArmFront, BonePose.Identity with { Dx = slide }).Dx;

        slid.Should().BeApproximately(Math.Clamp(slide, MathF.Min(-at, 0f), MathF.Max(-at, 0f)), 0.001f);
    }

    [Theory]
    [InlineData(50f)]
    [InlineData(-50f)]
    public void Compose_AGestureSlidingALimbOfARigWithoutSideJoints_SlidesItAsAuthored(float slide)
    {
        CompiledVectorRig rig = Rig(TundraYeti);
        MiddleInProfile(rig, VectorBoneId.ArmFront).Should().NotBe(0f, "a bound would hold this arm");

        Added(rig, VectorBoneId.ArmFront, BonePose.Identity with { Dx = slide }).Dx.Should().BeApproximately(slide, 0.001f);
    }

    [Theory]
    [InlineData(OrcShaman)]
    [InlineData(CrimsonDemon)]
    [InlineData(CrimsonOverlord)]
    [InlineData(GlacialTitan)]
    [InlineData(GnollRaider)]
    [InlineData(SunScarabPharaoh)]
    public void Compose_AGestureTurningALegOfAProfile_KeepsItsSlideWithinTheMiddle(ushort archetype)
    {
        CompiledVectorRig rig = Rig(archetype);

        foreach (VectorBoneId leg in new[] { VectorBoneId.LegLeft, VectorBoneId.LegRight })
        {
            float at = MiddleInProfile(rig, leg);
            foreach (float turn in new[] { 1.5f, -1.5f })
            {
                Added(rig, leg, BonePose.Identity with { RotRad = turn }).Dx.Should().BeInRange(
                    MathF.Min(-at, 0f) - 0.001f, MathF.Max(-at, 0f) + 0.001f, "the bound has the last word on {0} of {1}", leg, rig.Id);
            }
        }
    }

    [Fact]
    public void Crown_InProfile_TurnsTheHeadgearAboutTheHeadsSideJoint()
    {
        CompiledVectorRig rig = Rig(SunScarabPharaoh);
        Span<BonePose> added = stackalloc BonePose[(int)VectorBoneId.Count];
        added.Fill(BonePose.Identity);
        added[(int)VectorBoneId.Headgear].RotRad = MathF.PI / 2f;
        Vector2 neck = rig.GetBonePivot(VectorBoneId.Head, RigView.Side);

        SideJoints.Crown(rig, added);

        ShapePlacement hat = new(rig.GetBonePivot(VectorBoneId.Headgear, RigView.Side), in added[(int)VectorBoneId.Headgear], Vector2.Zero, 1f, 1f);
        Vector2.Distance(hat.Place(neck), neck).Should().BeLessThan(0.001f, "the headgear turns about the neck the head turns about");
    }

    [Theory]
    [InlineData(RigOverlay.NightGlow)]
    [InlineData(RigOverlay.EliteCrown)]
    [InlineData(RigOverlay.Champion)]
    [InlineData(RigOverlay.Mythic)]
    public void MarksOverAProfile_WhenItsHeadTurns_TurnAboutTheSideJoint(RigOverlay mark)
    {
        CompiledVectorRig rig = Rig(SunScarabPharaoh);
        Vector2 neck = rig.GetBonePivot(VectorBoneId.Head, RigView.Side);

        Vector2 upright = MiddleOfTheMarks(rig, mark, 0f);
        Vector2 turned = MiddleOfTheMarks(rig, mark, MathF.PI);

        // Half a turn about the neck puts the mark as far on its other side.
        Vector2.Distance(turned, (2f * neck) - upright).Should().BeLessThan(0.05f);
    }

    [Fact]
    public void TheNightAuraOfAProfile_LiesAboutTheBodysSideJoint()
    {
        CompiledVectorRig rig = Rig(SunScarabPharaoh);
        using HeadlessGeometry geometry = new(1f);
        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        bones.Fill(BonePose.Identity);

        RigOverlayPainter.DrawBehind(geometry.Batch, rig, bones, Vector2.Zero, 1f, 1f, RigView.Side, 0f, 255, RigOverlay.NightGlow);

        Vector2.Distance(Middle(geometry.Vertices), rig.GetBonePivot(VectorBoneId.Body, RigView.Side)).Should().BeLessThan(0.05f);
    }

    private static Vector2 MiddleOfTheMarks(CompiledVectorRig rig, RigOverlay mark, float turn)
    {
        using HeadlessGeometry geometry = new(1f);
        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        bones.Fill(BonePose.Identity);
        bones[(int)VectorBoneId.Head].RotRad = turn;
        RigOverlayPainter.DrawInFront(geometry.Batch, rig, bones, Vector2.Zero, 1f, 1f, RigView.Side, 0f, 255, mark);
        return Middle(geometry.Vertices);
    }

    private static Vector2 Middle(ReadOnlySpan<VertexColor> vertices)
    {
        vertices.IsEmpty.Should().BeFalse("something is drawn");
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        foreach (VertexColor vertex in vertices)
        {
            min = Vector2.Min(min, vertex.Position);
            max = Vector2.Max(max, vertex.Position);
        }

        return (min + max) / 2f;
    }

    // What a gesture adds to a bone of the profile, once the composer has seated it on the side view.
    private static BonePose Added(CompiledVectorRig rig, VectorBoneId bone, BonePose gesture)
    {
        BonePose[] key = new BonePose[(int)VectorBoneId.Count];
        Array.Fill(key, BonePose.Identity);
        key[(int)bone] = gesture;
        CompiledVectorAnimation clip = new(1f, loop: false, [new CompiledKeyframe(0f, key)]);
        Span<BonePose> still = stackalloc BonePose[(int)VectorBoneId.Count];
        Span<BonePose> moved = stackalloc BonePose[(int)VectorBoneId.Count];
        PoseMoment moment = new("idle", 0f, false, RigView.Side, false);

        PoseComposer.Compose(rig, in moment, still);
        PoseMoment gesturing = moment with { Layers = new RigPoseLayers { Mood = new PoseGesture(clip, 0f) } };
        PoseComposer.Compose(rig, in gesturing, moved);

        return BonePose.Identity with { Dx = moved[(int)bone].Dx - still[(int)bone].Dx };
    }

    private static float MiddleInProfile(CompiledVectorRig rig, VectorBoneId bone)
    {
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        foreach (CompiledVectorShape shape in rig.Shapes)
        {
            if (shape.Bone == bone && shape.IsSeenFrom(RigView.Side))
            {
                shape.Grow(ref min, ref max);
            }
        }

        min.X.Should().BeLessThanOrEqualTo(max.X, "{0} draws its {1} in profile", rig.Id, bone);
        return (min.X + max.X) / 2f;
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
