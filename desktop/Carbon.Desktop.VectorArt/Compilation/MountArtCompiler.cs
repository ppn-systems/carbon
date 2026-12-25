// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Catalogs;

namespace Carbon.Desktop.VectorArt.Compilation;

/// <summary>Compiles one entry of <c>mounts/catalog.cvg.json</c> and refuses one that cannot be drawn.</summary>
internal static class MountArtCompiler
{
    public static CompiledMountArt Compile(string artDirectory, CvgMountEntryDto entry)
    {
        if (entry.ItemId == 0U || string.IsNullOrWhiteSpace(entry.Id))
        {
            throw new InvalidDataException($"Mount '{entry.Id}' needs an itemId and an id");
        }

        if (entry.ShadowRadius <= 0f)
        {
            throw new InvalidDataException($"Mount '{entry.Id}' needs a shadowRadius above 0");
        }

        string behindPath = Path.GetFullPath(Path.Combine(artDirectory, entry.File));
        string frontPath = Path.GetFullPath(Path.Combine(artDirectory, entry.FrontFile));
        CompiledVectorRig behind = CvgBlueprintCompiler.CompileRig(behindPath, entry.Title, 1, entry.AccentColor);
        CompiledVectorRig front = CvgBlueprintCompiler.CompileRig(frontPath, entry.Title, 1, entry.AccentColor);
        RequireMotions(entry, behind);
        RequireSharedClips(entry, behindPath, frontPath);
        RequireSameSkeleton(entry, behind, front);
        return new CompiledMountArt(
            entry.ItemId,
            entry.Id,
            entry.Title,
            behind.AccentColor,
            behind,
            front,
            Seat(entry, "south"),
            Seat(entry, "side"),
            Seat(entry, "north"),
            entry.ShadowRadius);
    }

    private static Vector2 Seat(CvgMountEntryDto entry, string view) =>
        entry.Seat is not null && entry.Seat.TryGetValue(view, out CvgPointDto? point) && point is not null && point.Y < 0f
            ? new Vector2(point.X, point.Y)
            : throw new InvalidDataException($"Mount '{entry.Id}' needs a seat.{view} above the ground");

    private static void RequireMotions(CvgMountEntryDto entry, CompiledVectorRig behind)
    {
        foreach (string clip in (ReadOnlySpan<string>)["idle", "walk", "run"])
        {
            if (!behind.TryGetAnimation(clip, out _))
            {
                throw new InvalidDataException($"Mount '{entry.Id}' needs the clip '{clip}'");
            }
        }
    }

    // Both rigs are posed once, so the front one has to play the clips of the one behind.
    private static void RequireSharedClips(CvgMountEntryDto entry, string behindPath, string frontPath)
    {
        CvgEntityRigDto front = JsonSerializer.Deserialize(File.ReadAllText(frontPath), CvgJsonContext.Default.CvgEntityRigDto)
            ?? throw new InvalidDataException($"Rig blueprint null: {frontPath}");
        string? source = string.IsNullOrWhiteSpace(front.AnimationsFrom)
            ? null
            : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(frontPath) ?? string.Empty, front.AnimationsFrom));
        if (!string.Equals(source, behindPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Mount '{entry.Id}' frontFile must take its animationsFrom '{entry.File}'");
        }
    }

    private static void RequireSameSkeleton(CvgMountEntryDto entry, CompiledVectorRig behind, CompiledVectorRig front)
    {
        for (VectorBoneId bone = VectorBoneId.Root; bone < VectorBoneId.Count; bone++)
        {
            if (behind.GetBonePivot(bone) != front.GetBonePivot(bone))
            {
                throw new InvalidDataException($"Mount '{entry.Id}' rigs must share their bonePivots ({bone} differs)");
            }
        }
    }
}
