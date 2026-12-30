// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compilation.Rigs;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Rigs;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Cel-shading bands go only on large shapes (at least 10% of the rig's largest bandable shape), which keeps the vertex
/// increase within budget. Small shapes such as eyes and studs keep <c>Shade == 0</c> and take the flat, single-colour path.
/// </summary>
public sealed class CelBandSelectionTests
{
    // Each banded convex fill is clipped by two horizontal lines; each line adds at most two points to each side it
    // touches, so a banded fill costs at most eight vertices more than the flat fan.
    private const int MaxExtraVerticesPerBandedShape = 8;

    private static readonly Lazy<string> s_artRoot = new(() =>
        VectorArtValidator.TryFindArtRootDirectory() ?? throw new InvalidOperationException("art root not found"));

    [Fact]
    public void FlattenSmallShapes_EyeBesideTorso_EyeStaysSingleColour()
    {
        // Arrange: torso 20x24 bounding box (480), eye 2x2 (4, under 1% of the torso).
        const string json = """
            {"shapes":[
              {"kind":"ellipse","x":0,"y":0,"rx":10,"ry":12,"color":"#806040"},
              {"kind":"ellipse","x":3,"y":-4,"rx":1,"ry":1,"color":"#000000"},
              {"kind":"rect","x":-6,"y":-6,"w":8,"h":8,"color":"#806040"}
            ]}
            """;
        CvgEntityRigDto rig = JsonSerializer.Deserialize(json, CvgJsonContext.Default.CvgEntityRigDto)!;
        CompiledVectorShape[] shapes = CvgGeometryParser.CompileShapes(rig.Shapes, null, "band-test.cvg.json");

        // Act
        CelBandSelection.FlattenSmallShapes(shapes);

        // Assert
        shapes[0].Shade.Should().Be(1f, "the largest shape is always banded");
        shapes[1].Shade.Should().Be(0f, "a shape under 10% of the largest one is drawn in one flat colour");
        shapes[2].Shade.Should().Be(1f, "64 is 13% of 480, above the threshold");
    }

    [Fact]
    public void FlattenSmallShapes_TranslucentAura_IsFlatAndDoesNotSetTheScale()
    {
        // Arrange: a wide translucent aura (2400) must not set the size reference or be banded.
        const string json = """
            {"shapes":[
              {"kind":"ellipse","x":0,"y":0,"rx":30,"ry":20,"color":"#38BDF824"},
              {"kind":"ellipse","x":0,"y":0,"rx":10,"ry":12,"color":"#806040"},
              {"kind":"ellipse","x":0,"y":-14,"rx":4,"ry":4,"color":"#806040"}
            ]}
            """;
        CvgEntityRigDto rig = JsonSerializer.Deserialize(json, CvgJsonContext.Default.CvgEntityRigDto)!;
        CompiledVectorShape[] shapes = CvgGeometryParser.CompileShapes(rig.Shapes, null, "band-test.cvg.json");

        // Act
        CelBandSelection.FlattenSmallShapes(shapes);

        // Assert
        shapes[0].Shade.Should().Be(0f, "translucent glows and shadows are never banded");
        shapes[1].Shade.Should().Be(1f);
        shapes[2].Shade.Should().Be(1f, "64 is 13% of the torso, the largest opaque shape");
    }

    [Theory]
    [InlineData("monsters/rock_golem.cvg.json")]
    [InlineData("monsters/wild_slime.cvg.json")]
    [InlineData("characters/base_hero.cvg.json")]
    public void CompileRig_ShippedRig_ShapesUnderTenPercentAreFlat(string relativePath)
    {
        // Act
        CompiledVectorRig rig = CompileRig(relativePath);

        // Assert
        float largest = 0f;
        foreach (CompiledVectorShape s in rig.Shapes)
        {
            if (CelBandSelection.IsOpaque(in s))
            {
                largest = MathF.Max(largest, CelBandSelection.BoundingArea(in s));
            }
        }

        foreach (CompiledVectorShape s in rig.Shapes)
        {
            if (!CelBandSelection.IsOpaque(in s) || CelBandSelection.BoundingArea(in s) < largest * CelBandSelection.MinAreaFraction)
            {
                s.Shade.Should().Be(0f);
            }
        }
    }

    [Fact]
    public void CompileRig_EveryMonsterAndBaseHero_BandedVertexIncreaseWithinFortyPercent()
    {
        // Arrange
        List<string> files = [.. Directory.GetFiles(Path.Combine(s_artRoot.Value, "monsters"), "*.cvg.json")];
        files.Add(Path.Combine(s_artRoot.Value, "characters", "base_hero.cvg.json"));

        foreach (string file in files)
        {
            // Act
            CompiledVectorRig rig = RigCompiler.Compile(file, "t", 1, "#FFFFFF");
            (int flat, int banded) = EstimateSouthFacingVertices(rig.Shapes);

            // Assert
            ((float)banded / flat).Should().BeLessThanOrEqualTo(1.40f, $"{Path.GetFileName(file)}: {flat} -> {banded} vertices");
        }
    }

    /// <summary>
    /// Counts the vertices <c>VectorRigRenderer</c> emits for the south-facing shapes, flat and with bands (upper bound).
    /// </summary>
    internal static (int Flat, int Banded) EstimateSouthFacingVertices(CompiledVectorShape[] shapes)
    {
        int flat = 0;
        int extra = 0;
        foreach (CompiledVectorShape s in shapes)
        {
            if (s.Facing is VectorFacingFilter.Side or VectorFacingFilter.North)
            {
                continue;
            }

            int fill;
            int outline;
            switch (s.Kind)
            {
                case VectorShapeKind.Ellipse:
                    fill = 12;
                    outline = s.HasOutline ? 12 : 0;
                    break;
                case VectorShapeKind.Rect:
                    fill = 4;
                    outline = s.HasOutline ? 4 : 0;
                    break;
                case VectorShapeKind.Polygon:
                    fill = s.PolygonPoints!.Length;
                    outline = s.HasOutline ? 4 * s.PolygonPoints.Length : 0;
                    break;
                case VectorShapeKind.Capsule:
                    fill = 4 + (2 * 11);
                    outline = s.HasOutline ? fill : 0;
                    break;
                case VectorShapeKind.Line:
                    fill = 4;
                    outline = 0;
                    break;
                case VectorShapeKind.Ring:
                    fill = 16 * 4;
                    outline = 0;
                    break;
                default:
                    fill = 0;
                    outline = 0;
                    break;
            }

            flat += fill + outline;
            bool banded = s.Shade > 0f && s.Kind is VectorShapeKind.Ellipse or VectorShapeKind.Rect or VectorShapeKind.Polygon;
            if (banded)
            {
                extra += MaxExtraVerticesPerBandedShape;
            }
        }

        return (flat, flat + extra);
    }

    private static CompiledVectorRig CompileRig(string relativePath) =>
        RigCompiler.Compile(Path.Combine(s_artRoot.Value, relativePath), "t", 1, "#FFFFFF");
}
