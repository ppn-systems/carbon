// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Rigs;

namespace Carbon.Desktop.VectorArt.Compilation.Rigs;

/// <summary>Where a rig's clips come from (ADR-042 D11).</summary>
internal static class RigClipCompiler
{
    /// <summary>
    /// Returns the rig's clips: those of the rig its <c>animationsFrom</c> names, with its own on top. The source must
    /// define its own clips and borrow none (no chains).
    /// </summary>
    public static Dictionary<string, CvgAnimationDto> Resolve(CvgEntityRigDto dto, string filePath)
    {
        foreach (CvgAnimationDto own in dto.Animations.Values)
        {
            own.MadeForHeight = dto.WorldHeight;
        }

        if (string.IsNullOrWhiteSpace(dto.AnimationsFrom))
        {
            return dto.Animations;
        }

        string sourcePath = SourcePath(dto, filePath)!;
        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException($"Rig '{dto.Id}' animationsFrom '{dto.AnimationsFrom}' not found", sourcePath);
        }

        CvgEntityRigDto source = ArtDocument.Read(sourcePath, ArtKind.Rig, CvgJsonContext.Default.CvgEntityRigDto);
        if (!string.IsNullOrWhiteSpace(source.AnimationsFrom) || source.Animations.Count == 0)
        {
            throw new InvalidDataException($"Rig '{dto.Id}' animationsFrom '{dto.AnimationsFrom}' must name a rig with its own clips");
        }

        foreach (CvgAnimationDto lent in source.Animations.Values)
        {
            lent.MadeForHeight = source.WorldHeight;
        }

        Dictionary<string, CvgAnimationDto> clips = new(source.Animations, StringComparer.OrdinalIgnoreCase);
        foreach ((string name, CvgAnimationDto own) in dto.Animations)
        {
            clips[name] = own;
        }

        return clips;
    }

    /// <summary>The full path of the rig <paramref name="dto"/> borrows from, or <see langword="null"/> when it borrows from none.</summary>
    public static string? SourcePath(CvgEntityRigDto dto, string filePath) =>
        string.IsNullOrWhiteSpace(dto.AnimationsFrom)
            ? null
            : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(filePath) ?? string.Empty, dto.AnimationsFrom));
}
