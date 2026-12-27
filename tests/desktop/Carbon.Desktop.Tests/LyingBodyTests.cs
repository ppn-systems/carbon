// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using FluentAssertions;
using FluentAssertions.Execution;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A killed body is on the ground: nothing of it stands up in the air (prompt 340, D9).</summary>
public sealed class LyingBodyTests
{
    private static readonly VectorBoneId[] s_core = [VectorBoneId.Head, VectorBoneId.Headgear, VectorBoneId.Body];

    private static readonly VectorBoneId[] s_limbs =
        [VectorBoneId.ArmFront, VectorBoneId.ArmBack, VectorBoneId.LegLeft, VectorBoneId.LegRight];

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

            Vector2 low = new(float.MaxValue);
            Vector2 high = new(float.MinValue);
            shape.Grow(ref low, ref high);
            BonePose bone = bones[(int)shape.Bone];
            ShapePlacement placement = new(rig.GetBonePivot(shape.Bone), in bone, Vector2.Zero, 1f, 1f);
            foreach (Vector2 corner in new[] { low, high, new Vector2(low.X, high.Y), new Vector2(high.X, low.Y) })
            {
                Vector2 placed = placement.Place(corner);
                top = MathF.Min(top, placed.Y);
                bottom = MathF.Max(bottom, placed.Y);
            }
        }

        return (top, bottom);
    }
}
