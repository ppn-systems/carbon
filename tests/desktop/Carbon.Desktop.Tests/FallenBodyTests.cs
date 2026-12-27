// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using FluentAssertions.Execution;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class FallenBodyTests
{
    private const float Height = 34f;
    private static readonly Vector2 s_foot = new(100f, 100f);

    [Fact]
    public void A_fallen_body_keeps_its_size_and_spreads_its_limbs()
    {
        using HeadlessGeometry geometry = new(1f);
        using AssertionScope scope = new();
        foreach (CompiledVectorRig rig in Falling())
        {
            (Vector2 min, Vector2 max) = Drawn(geometry, rig, Direction8.West, default);
            float limit = MathF.Max(max.X - min.X, s_foot.Y - min.Y) * 1.3f;
            foreach (Vector2 blow in new[] { Vector2.UnitX, -Vector2.UnitX })
            {
                PoseGesture fall = DyingMonsterPresenter.FallOf(rig, -Vector2.UnitX, blow, 1f);
                (Vector2 low, Vector2 high) = Drawn(geometry, rig, Direction8.West, fall);
                string what = $"{rig.Id} struck {(blow.X > 0f ? "from the front" : "from behind")}";

                (high.X - low.X).Should().BeLessThanOrEqualTo(limit, what);
                (high.Y - low.Y).Should().BeLessThanOrEqualTo(limit, what);
                high.Y.Should().BeLessThanOrEqualTo(s_foot.Y + 3f, "nothing of {0} lies under the ground", what);
                (high - low).LengthSquared().Should().BeGreaterThan((max - min).LengthSquared() * 0.4f, "{0} is not pressed flat", what);
                fall.Clip.Should().NotBeNull(what);
            }
        }
    }

    [Fact]
    public void The_two_sides_fall_apart()
    {
        using HeadlessGeometry geometry = new(1f);
        foreach (CompiledVectorRig rig in Falling())
        {
            VertexColor[] front = Vertices(geometry, rig, DyingMonsterPresenter.FallOf(rig, -Vector2.UnitX, Vector2.UnitX, 1f));
            VertexColor[] back = Vertices(geometry, rig, DyingMonsterPresenter.FallOf(rig, -Vector2.UnitX, -Vector2.UnitX, 1f));

            back.Should().NotEqual(front, rig.Id);
        }
    }

    // Every monster that goes down, and the hero's rig.
    private static List<CompiledVectorRig> Falling()
    {
        List<CompiledVectorRig> rigs = [MoodStage.Art.DefaultCharacterRig!];
        for (ushort id = 101; id <= 145; id++)
        {
            if (MoodStage.Art.TryGetMonster(id, out CompiledVectorRig? rig)
                && rig!.DeathStyle is MonsterDeathStyle.Collapse or MonsterDeathStyle.Topple)
            {
                rigs.Add(rig);
            }
        }

        rigs.Count.Should().BeGreaterThan(25);
        return rigs;
    }

    private static VertexColor[] Vertices(HeadlessGeometry geometry, CompiledVectorRig rig, PoseGesture fall)
    {
        geometry.Clear();
        VectorRigRenderer.DrawEntityRig(
            geometry.Batch, rig, s_foot, Direction8.West, "idle", 0.3f, isNormalized: false,
            targetHeightOverride: Height, layers: new RigPoseLayers { Fall = fall });
        return geometry.Vertices.ToArray();
    }

    // The body without its ground shadow, which stays where it was.
    private static (Vector2 Min, Vector2 Max) Drawn(HeadlessGeometry geometry, CompiledVectorRig rig, Direction8 way, PoseGesture fall)
    {
        geometry.Clear();
        VectorRigRenderer.DrawEntityRig(
            geometry.Batch, rig.Without(VectorBoneId.Root), s_foot, way, "idle", 0.3f, isNormalized: false,
            targetHeightOverride: Height, layers: new RigPoseLayers { Fall = fall });
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        foreach (VertexColor vertex in geometry.Vertices)
        {
            min = Vector2.Min(min, new Vector2(vertex.Position.X, vertex.Position.Y));
            max = Vector2.Max(max, new Vector2(vertex.Position.X, vertex.Position.Y));
        }

        return (min, max);
    }
}
