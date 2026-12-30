// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Rigs;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class CvgShapeShadeParsingTests
{
    [Fact]
    public void CompileShapes_ShadeZero_ParsesToZero()
    {
        // Arrange
        const string json = """{"shapes":[{"kind":"ellipse","x":0,"y":0,"rx":4,"ry":5,"color":"#FFFFFF","shade":0}]}""";
        CvgEntityRigDto rig = JsonSerializer.Deserialize(json, CvgJsonContext.Default.CvgEntityRigDto)!;

        // Act
        CompiledVectorShape[] shapes = CvgGeometryParser.CompileShapes(rig.Shapes, null, "shade-test.cvg.json");

        // Assert
        shapes.Should().HaveCount(1);
        shapes[0].Shade.Should().Be(0f);
    }

    [Fact]
    public void CompileShapes_ShadeOmitted_DefaultsToOne()
    {
        // Arrange
        const string json = """{"shapes":[{"kind":"ellipse","x":0,"y":0,"rx":4,"ry":5,"color":"#FFFFFF"}]}""";
        CvgEntityRigDto rig = JsonSerializer.Deserialize(json, CvgJsonContext.Default.CvgEntityRigDto)!;

        // Act
        CompiledVectorShape[] shapes = CvgGeometryParser.CompileShapes(rig.Shapes, null, "shade-test.cvg.json");

        // Assert
        shapes[0].Shade.Should().Be(1f);
    }
}
