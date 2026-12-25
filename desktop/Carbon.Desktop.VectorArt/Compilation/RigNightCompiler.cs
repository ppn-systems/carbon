// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.VectorArt.Compilation;

/// <summary>Compiles what a rig wears after dark from its <c>afterDark</c>, and what the Low preset leaves out.</summary>
internal static class RigNightCompiler
{
    /// <summary>A shape that flies off and is gone, which the Low preset does not draw.</summary>
    public const string SparkTag = "spark";

    /// <summary>A shape that is put away after dark.</summary>
    public const string DayTag = "day";

    /// <summary>The shapes of <paramref name="shapes"/> the Low preset draws, or the list itself when that is all of them.</summary>
    public static CompiledVectorShape[] Low(CvgEntityRigDto dto, string filePath, CompiledVectorShape[] shapes) =>
        dto.Shapes.Exists(static s => s.Tag == SparkTag)
            ? Compile(dto.Shapes.FindAll(static s => s.Tag != SparkTag), dto, filePath)
            : shapes;

    /// <summary>The night dress, or <see langword="null"/> when the file declares none.</summary>
    public static CompiledRigDress? Night(CvgEntityRigDto dto, string filePath)
    {
        if (dto.AfterDark is not { } night)
        {
            return dto.Shapes.Exists(static s => s.Tag == DayTag)
                ? throw new InvalidDataException($"Rig '{dto.Id}' tags a shape '{DayTag}' but declares no afterDark in {filePath}")
                : null;
        }

        List<CvgShapeDto> shown = dto.Shapes.FindAll(static s => s.Tag != DayTag);
        shown.AddRange(night.Shapes);
        CompiledVectorShape[] shapes = Compile(shown, dto, filePath);
        CompiledVectorShape[] low = shown.Exists(static s => s.Tag == SparkTag)
            ? Compile(shown.FindAll(static s => s.Tag != SparkTag), dto, filePath)
            : shapes;
        return new CompiledRigDress(shapes, low, RigLightCompiler.Compile(dto, night.Lights ?? dto.Lights, filePath));
    }

    private static CompiledVectorShape[] Compile(List<CvgShapeDto> shown, CvgEntityRigDto dto, string filePath)
    {
        CompiledVectorShape[] shapes = CvgGeometryParser.CompileShapes(shown, dto.Palette, filePath);
        CelBandSelection.FlattenSmallShapes(shapes);
        return shapes;
    }
}
