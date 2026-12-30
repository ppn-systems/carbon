// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.VectorArt.Rendering.Props;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Props;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A prop stands, leans and falls about the foot its art has (prompt 347, D1).</summary>
public sealed class PropFootTests
{
    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory()!);

    [Fact]
    public void The_foot_of_every_prop_is_its_lowest_solid_point()
    {
        List<string> wrong = [];
        foreach ((MapPropKind kind, CompiledPropArt art) in Props())
        {
            for (int body = 0; body < art.GroundBodies.Length; body++)
            {
                foreach (CompiledVectorShape[] shapes in art.GroundBodies[body])
                {
                    PropBody measured = PropBody.Measure(shapes);
                    float lowest = MathF.Max(0f, LowestOf(shapes.AsSpan(measured.FirstSolid)));
                    if (MathF.Abs(measured.Foot - lowest) > 0.01f)
                    {
                        wrong.Add($"{kind} body {body}: foot {measured.Foot}, lowest {lowest}");
                    }
                }
            }
        }

        wrong.Should().BeEmpty();

        // The eight the study found, by their art in design units.
        FootOf(MapPropKind.AncientShrine).Should().BeApproximately(15f, 0.01f);
        FootOf(MapPropKind.BasaltPillar).Should().BeApproximately(10f, 0.01f);
        FootOf(MapPropKind.BonePile).Should().BeApproximately(6.7f, 0.05f);
        FootOf(MapPropKind.StalagmiteSpire).Should().BeApproximately(6f, 0.01f);
        FootOf(MapPropKind.SoulBrazier).Should().BeApproximately(12f, 0.01f);
        FootOf(MapPropKind.FloorSpikeTrap).Should().BeApproximately(9f, 0.01f);
        FootOf(MapPropKind.MushroomCluster).Should().BeApproximately(7f, 0.01f);
        FootOf(MapPropKind.PalmTree).Should().BeApproximately(19.45f, 0.05f);
    }

    [Fact]
    public void A_contact_shadow_stays_flat_when_its_prop_falls()
    {
        int shadowed = 0;
        foreach ((MapPropKind kind, CompiledPropArt art) in Props())
        {
            CompiledVectorShape first = art.GroundBodies[0][0][0];
            if (first.Kind != VectorShapeKind.Ellipse || first.Color.A == byte.MaxValue)
            {
                continue;
            }

            shadowed++;
            MapProp prop = MapProp.Create(kind, 0, 0, 64f, 64f, art.DesignRadius, true, 0u, 0u);
            PropStance.Of(in prop, art).Body.HasContactShadow.Should().BeTrue($"{kind} starts with its shadow");
            VertexColor[] upright = Falling(in prop, 0f);
            VertexColor[] turned = Falling(in prop, 1f);
            using HeadlessGeometry geometry = new(1.5f);
            PropStance stance = PropStance.Of(in prop, art);
            ShapeListPainter.Draw(geometry.Batch, stance.Body.Shapes.AsSpan(0, 1), prop.WorldPosition, stance.ScaleX, stance.Scale);
            int shadow = geometry.VertexCount;

            turned[..shadow].Select(v => v.Position).Should().Equal(upright[..shadow].Select(v => v.Position), $"the shadow of {kind} lies flat");
        }

        shadowed.Should().BeGreaterThan(20);

        static VertexColor[] Falling(in MapProp prop, float radians)
        {
            using HeadlessGeometry geometry = new(1.5f);
            VectorPropRenderer.DrawFalling(geometry.Batch, in prop, s_art, radians, 1f, 255);
            return geometry.Vertices.ToArray();
        }
    }

    private static IEnumerable<(MapPropKind Kind, CompiledPropArt Art)> Props()
    {
        foreach (MapPropKind kind in Enum.GetValues<MapPropKind>())
        {
            if (kind != MapPropKind.None && s_art.TryGetProp((byte)kind, out CompiledPropArt? art))
            {
                yield return (kind, art);
            }
        }
    }

    private static float FootOf(MapPropKind kind)
    {
        s_art.TryGetProp((byte)kind, out CompiledPropArt? art).Should().BeTrue();
        return PropBody.Measure(art!.GroundBodies[0][0]).Foot;
    }

    private static float LowestOf(ReadOnlySpan<CompiledVectorShape> shapes)
    {
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        foreach (CompiledVectorShape shape in shapes)
        {
            shape.Grow(ref min, ref max);
        }

        return max.Y;
    }
}
