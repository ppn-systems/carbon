// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Contracts.Items;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 294: the rod itself, where it ends and how a hero carries it.</summary>
public sealed class RodInHandTests
{
    private const float ArtPixel = 1.5f;
    private const float Tile = 32f;

    private static readonly uint[] s_rods = [371U, 372U, 373U];
    private static readonly Vector2 s_fisher = new(200f, 200f);

    [Fact]
    public void Line_starts_at_the_far_end_of_every_rod()
    {
        foreach (uint id in s_rods)
        {
            CompiledItemVectorArt rod = Item(id).InHand;
            float far = 0f;
            foreach (CompiledVectorShape shape in rod.Shapes)
            {
                foreach (Vector2 point in shape.PolygonPoints ?? [])
                {
                    far = MathF.Max(far, Vector2.Distance(point, rod.GripPoint));
                }

                far = MathF.Max(far, Vector2.Distance(shape.P0, rod.GripPoint));
                if (shape.Kind is VectorShapeKind.Capsule or VectorShapeKind.Line)
                {
                    far = MathF.Max(far, Vector2.Distance(shape.P1, rod.GripPoint));
                }
            }

            Vector2.Distance(rod.TipPoint, rod.GripPoint).Should().BeApproximately(far, 0.01f, $"rod {id} ends where it is drawn");
        }
    }

    [Theory]
    [InlineData("base_hero.cvg.json")]
    [InlineData("human_female.cvg.json")]
    public void Rod_never_covers_the_face_in_four_directions(string body)
    {
        CompiledVectorRig hero = HeroArt.Rig(body);
        float scale = hero.WorldHeight / hero.DesignHeight;
        Direction8[] directions = [Direction8.East, Direction8.West, Direction8.North, Direction8.South];
        List<string> covered = [];

        foreach (uint id in s_rods)
        {
            foreach (Direction8 direction in directions)
            {
                foreach (string moment in new[] { "rest", "wait", "bite" })
                {
                    (string clip, float? angle) = Stance(moment, direction);
                    // The face as the figure shows it: side on it looks ahead of the neck.
                    float ahead = direction == Direction8.East ? 1f : direction == Direction8.West ? -1f : 0f;
                    Vector2 middle = s_fisher + new Vector2(ahead * 2f * scale, -24.5f * scale);
                    using HeadlessGeometry bare = new(ArtPixel);
                    VectorRigRenderer.DrawEntityRig(bare.Batch, hero, s_fisher, direction, clip, 0.2f, isNormalized: false, art: HeroArt.Library);
                    using HeadlessGeometry held = new(ArtPixel);
                    VectorRigRenderer.DrawEntityRig(held.Batch, hero, s_fisher, direction, clip, 0.2f, isNormalized: false,
                        equippedItem: Item(id), art: HeroArt.Library, heldTipAngle: angle);

                    for (float y = -3f; y <= 2f; y += 0.5f)
                    {
                        for (float x = -3f; x <= 3f; x += 0.5f)
                        {
                            Vector2 at = middle + new Vector2(x * scale, y * scale);
                            if (Top(held, at) != Top(bare, at))
                            {
                                covered.Add($"rod {id}, {direction}, {moment} at {x},{y}");
                                y = x = 99f;
                            }
                        }
                    }
                }
            }
        }

        covered.Should().BeEmpty();
    }

    private static (string Clip, float? Angle) Stance(string moment, Direction8 direction)
    {
        if (moment == "rest")
        {
            return ("idle", null);
        }

        Vector2 water = s_fisher + (direction.ToVector() * Tile * 3f);
        FishingView waiting = new(FishingPhase.Waiting, (int)MathF.Floor(water.X / Tile), (int)MathF.Floor(water.Y / Tile));
        FishingChoreography choreography = new();
        _ = choreography.Prepare(default, s_fisher, Tile, true, ImpactFeelOptions.Default, 1f);
        _ = choreography.Prepare(in waiting, s_fisher, Tile, true, ImpactFeelOptions.Default, 2f);
        FishingScene scene = choreography.Prepare(in waiting, s_fisher, Tile, true, ImpactFeelOptions.Default, 4f);
        if (moment == "bite")
        {
            FishingView bite = waiting with { Phase = FishingPhase.Bite };
            _ = choreography.Prepare(in bite, s_fisher, Tile, true, ImpactFeelOptions.Default, 5f);
            scene = choreography.Prepare(in bite, s_fisher, Tile, true, ImpactFeelOptions.Default, 5.5f);
        }

        return (scene.Clip!, scene.RodAngle);
    }

    // The colour on top at a point, as the triangles were queued.
    private static uint Top(HeadlessGeometry geometry, Vector2 point)
    {
        ReadOnlySpan<VertexColor> vertices = geometry.Vertices;
        ReadOnlySpan<ushort> indices = geometry.Indices;
        uint top = 0U;
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            VertexColor a = vertices[indices[i]];
            VertexColor b = vertices[indices[i + 1]];
            VertexColor c = vertices[indices[i + 2]];
            if (Inside(point, new Vector2(a.Position.X, a.Position.Y), new Vector2(b.Position.X, b.Position.Y), new Vector2(c.Position.X, c.Position.Y)))
            {
                top = a.Color;
            }
        }

        return top;
    }

    private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float ab = Cross(b - a, p - a);
        float bc = Cross(c - b, p - b);
        float ca = Cross(a - c, p - c);
        return (ab > 0f && bc > 0f && ca > 0f) || (ab < 0f && bc < 0f && ca < 0f);
    }

    private static float Cross(Vector2 a, Vector2 b) => (a.X * b.Y) - (a.Y * b.X);

    private static CompiledItemVectorArt Item(uint id)
    {
        HeroArt.Library.TryGetItem(id, out CompiledItemVectorArt? art).Should().BeTrue();
        return art!;
    }
}
