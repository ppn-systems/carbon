// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Rigs;
using Carbon.Desktop.VectorArt.Rendering.Shapes;

namespace Carbon.Desktop.VectorArt.Compilation.Rigs;

/// <summary>Compiles the lists of shapes a rig is drawn from besides its own: what a tag leaves out.</summary>
internal static class RigShapeCompiler
{
    /// <summary>A shape that flies off and is gone, which neither the Low preset nor a bust draws.</summary>
    public const string SparkTag = "spark";

    /// <summary>A thing that stands on the ground beside its owner, which a bust does not show.</summary>
    public const string BesideTag = "beside";

    /// <summary>A shape that is put away after dark.</summary>
    public const string DayTag = "day";

    /// <summary>The shapes of <paramref name="shown"/> the Low preset draws; <paramref name="full"/> when that is all of them.</summary>
    public static CompiledVectorShape[] Low(List<CvgShapeDto> shown, CompiledVectorShape[] full, CvgEntityRigDto dto, string filePath) =>
        shown.Exists(static s => s.Tag == SparkTag)
            ? Compile(shown.FindAll(static s => s.Tag != SparkTag), dto, filePath)
            : full;

    /// <summary>The shapes a bust is drawn from, or <see langword="null"/> when that is all of them.</summary>
    public static CompiledVectorShape[]? Bust(CvgEntityRigDto dto, string filePath) =>
        dto.Shapes.Exists(static s => s.Tag is SparkTag or BesideTag)
            ? Compile(dto.Shapes.FindAll(static s => s.Tag is not (SparkTag or BesideTag)), dto, filePath)
            : null;

    /// <summary>Compiles <paramref name="shown"/> with the rig's palette, small shapes flat.</summary>
    public static CompiledVectorShape[] Compile(List<CvgShapeDto> shown, CvgEntityRigDto dto, string filePath)
    {
        CompiledVectorShape[] shapes = CvgGeometryParser.CompileShapes(shown, dto.Palette, filePath);
        CelBandSelection.FlattenSmallShapes(shapes);
        return shapes;
    }
}
