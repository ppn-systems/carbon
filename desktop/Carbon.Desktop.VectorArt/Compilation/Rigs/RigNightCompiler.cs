// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Rigs;

namespace Carbon.Desktop.VectorArt.Compilation.Rigs;

/// <summary>Compiles what a rig wears after dark from its <c>afterDark</c>.</summary>
internal static class RigNightCompiler
{
    /// <summary>The night dress, or <see langword="null"/> when the file declares none.</summary>
    public static CompiledRigDress? Night(CvgEntityRigDto dto, string filePath)
    {
        if (dto.AfterDark is not { } night)
        {
            return dto.Shapes.Exists(static s => s.Tag == RigShapeCompiler.DayTag)
                ? throw new InvalidDataException($"Rig '{dto.Id}' tags a shape '{RigShapeCompiler.DayTag}' but declares no afterDark in {filePath}")
                : null;
        }

        List<CvgShapeDto> shown = dto.Shapes.FindAll(static s => s.Tag != RigShapeCompiler.DayTag);
        shown.AddRange(night.Shapes);
        CompiledVectorShape[] shapes = RigShapeCompiler.Compile(shown, dto, filePath);
        return new CompiledRigDress(
            shapes,
            RigShapeCompiler.Low(shown, shapes, dto, filePath),
            RigLightCompiler.Compile(dto, night.Lights ?? dto.Lights, filePath));
    }
}
