// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Motion;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using FluentAssertions;
using FluentAssertions.Execution;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A killed body is on the ground: nothing of it stands up in the air (prompt 340, D9).</summary>
public sealed class LyingBodyTests
{
    private static readonly VectorBoneId[] s_core = [VectorBoneId.Head, VectorBoneId.Headgear, VectorBoneId.Body];

    private static readonly VectorBoneId[] s_limbs =
        [VectorBoneId.ArmFront, VectorBoneId.ArmBack, VectorBoneId.LegLeft, VectorBoneId.LegRight, VectorBoneId.Tail];

    [Fact]
    public void A_fallen_body_of_every_build_rests_in_the_middle_of_its_shadow()
    {
        using AssertionScope scope = new();
        foreach (CompiledVectorRig rig in FallenBodyTests.Falling())
        {
            float ground = 0f;
            foreach (CompiledVectorShape shape in rig.Shapes)
            {
                if (shape.Bone == VectorBoneId.Root && shape.Kind == VectorShapeKind.Ellipse)
                {
                    ground = shape.P0.Y;
                }
            }

            foreach (Vector2 blow in new[] { Vector2.UnitX, -Vector2.UnitX })
            {
                PoseGesture fall = FallPose.Of(rig, -Vector2.UnitX, blow, 1f);
                (float _, float lowest) = Extent(rig, fall, s_core, s_limbs);

                string what = $"{rig.Id} struck {(blow.X > 0f ? "from the front" : "from behind")}";

                // Down is positive: something solid reaches the shadow's middle, and nothing solid hangs far below it.
                lowest.Should().BeGreaterThanOrEqualTo(ground - 0.2f, what).And.BeLessThanOrEqualTo(ground + 3.2f, what);
            }
        }
    }

    [Fact]
    public void A_fallen_person_lies_flat_and_no_limb_stands_above_the_trunk()
    {
        using AssertionScope scope = new();
        int checkedRigs = 0;
        foreach (CompiledVectorRig rig in FallenBodyTests.Falling())
        {
            BuildKind kind = rig.Build!.Kind;
            if (kind is not (BuildKind.Person or BuildKind.Giant))
            {
                continue;
            }

            checkedRigs++;
            (float highest, float lowest) = Extent(rig, default, s_core, s_limbs);
            float height = lowest - highest;
            foreach (Vector2 blow in new[] { Vector2.UnitX, -Vector2.UnitX })
            {
                PoseGesture fall = FallPose.Of(rig, -Vector2.UnitX, blow, 1f);
                string what = $"{rig.Id} struck {(blow.X > 0f ? "from the front" : "from behind")}";
                (float coreTop, float coreBottom) = Extent(rig, fall, s_core, []);
                (float limbTop, float limbBottom) = Extent(rig, fall, [], s_limbs);

                // Up is negative: a limb may show over the trunk and the head, not stand out of them.
                (coreTop - limbTop).Should().BeLessThanOrEqualTo(height * 0.12f, what);
                if (kind == BuildKind.Person)
                {
                    (MathF.Max(coreBottom, limbBottom) - MathF.Min(coreTop, limbTop)).Should().BeLessThanOrEqualTo(height * 0.6f, what);
                }
            }
        }

        checkedRigs.Should().BeGreaterThan(8);
    }

    // Points around a shape, each with the radius that rounds it.
    private static IEnumerable<(Vector2 Point, float Radius)> Outline(CompiledVectorShape shape)
    {
        switch (shape.Kind)
        {
            case VectorShapeKind.Ellipse:
            case VectorShapeKind.Ring:
                for (int i = 0; i < 64; i++)
                {
                    (float sin, float cos) = MathF.SinCos(i * MathF.Tau / 64f);
                    yield return (shape.P0 + (shape.P1 * new Vector2(cos, sin)), 0f);
                }

                break;
            case VectorShapeKind.Capsule:
            case VectorShapeKind.Line:
                yield return (shape.P0, shape.Thickness * 0.5f);
                yield return (shape.P1, shape.Thickness * 0.5f);
                break;
            case VectorShapeKind.Rect:
                yield return (shape.P0, 0f);
                yield return (shape.P0 + shape.P1, 0f);
                yield return (new Vector2(shape.P0.X + shape.P1.X, shape.P0.Y), 0f);
                yield return (new Vector2(shape.P0.X, shape.P0.Y + shape.P1.Y), 0f);
                break;
            case VectorShapeKind.Polygon:
            default:
                foreach (Vector2 point in shape.PolygonPoints ?? [])
                {
                    yield return (point, 0f);
                }

                break;
        }
    }

    // The top and bottom of the shapes of some bones, in design units, as the side view draws them.
    private static (float Top, float Bottom) Extent(
        CompiledVectorRig rig, PoseGesture fall, ReadOnlySpan<VectorBoneId> first, ReadOnlySpan<VectorBoneId> second)
    {
        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        PoseMoment moment = new("idle", 0.3f, false, RigView.Side, true) { Layers = new RigPoseLayers { Fall = fall } };
        PoseComposer.Compose(rig, in moment, bones);
        float top = float.MaxValue;
        float bottom = float.MinValue;
        foreach (CompiledVectorShape shape in rig.Shapes)
        {
            if (!(first.Contains(shape.Bone) || second.Contains(shape.Bone)) || !shape.IsSeenFrom(RigView.Side))
            {
                continue;
            }

            BonePose bone = bones[(int)shape.Bone];
            ShapePlacement placement = new(rig.GetBonePivot(shape.Bone, RigView.Side), in bone, Vector2.Zero, -1f, 1f);
            foreach ((Vector2 point, float radius) in Outline(shape))
            {
                Vector2 placed = placement.Place(point);
                top = MathF.Min(top, placed.Y - radius);
                bottom = MathF.Max(bottom, placed.Y + radius);
            }
        }

        return (top, bottom);
    }
}
