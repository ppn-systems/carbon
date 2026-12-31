// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Rigs;

namespace Carbon.Desktop.VectorArt.Compilation.Rigs;

/// <summary>Compiles the <c>lights</c> of a rig and refuses one out of its range.</summary>
internal static class RigLightCompiler
{
    public static CompiledRigLight[] Compile(CvgEntityRigDto dto, List<CvgPointLightDto>? carried, string filePath)
    {
        if (carried is null)
        {
            return [];
        }

        CompiledRigLight[] lights = new CompiledRigLight[carried.Count];
        for (int i = 0; i < lights.Length; i++)
        {
            CvgPointLightDto light = carried[i];
            if (light.Radius <= 0f || light.Intensity is <= 0f or > 1f || light.BreathSeconds < 0f || light.WindupScale < 1f)
            {
                throw new InvalidDataException(
                    $"Rig '{dto.Id}' light {i} needs radius > 0, intensity in (0, 1], breathSeconds >= 0 and windupScale >= 1 in {filePath}");
            }

            lights[i] = new CompiledRigLight(
                new Vector2(light.OffsetX, light.OffsetY),
                light.Radius,
                CvgGeometryParser.ParseColor(light.Color, dto.Palette),
                light.Intensity,
                light.BreathSeconds,
                light.WindupScale);
        }

        return lights;
    }
}
