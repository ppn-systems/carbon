// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Catalogs;

namespace Carbon.Desktop.VectorArt.Compilation;

/// <summary>Compiles one entry of a mount or a boat catalogue and refuses one that cannot be drawn.</summary>
internal static class RideArtCompiler
{
    public static CompiledRideArt CompileMount(string artDirectory, CvgRideEntryDto entry)
    {
        CompiledRideArt mount = Compile(artDirectory, entry, RideDrive.Legs, ["idle", "walk", "run"]);
        return mount.SeatSouth.Y < 0f && mount.SeatSide.Y < 0f && mount.SeatNorth.Y < 0f
            ? mount
            : throw new InvalidDataException($"Mount '{entry.Id}' needs its seats above the ground");
    }

    public static CompiledRideArt CompileBoat(string artDirectory, CvgRideEntryDto entry)
    {
        (RideDrive drive, string[] clips) = entry.Drive switch
        {
            "oars" => (RideDrive.Oars, new[] { "row_side", "row_front", "row_back" }),
            "sail" => (RideDrive.Sail, ["fill"]),
            _ => throw new InvalidDataException($"Boat '{entry.Id}' drive '{entry.Drive}' must be oars or sail"),
        };
        if (entry.Length <= 0f || entry.Beam <= 0f)
        {
            throw new InvalidDataException($"Boat '{entry.Id}' needs a length and a beam above 0");
        }

        return Compile(artDirectory, entry, drive, clips) with
        {
            Length = entry.Length,
            Beam = entry.Beam,
            BladesSide = Blades(entry, "side", drive),
            BladesSouth = Blades(entry, "south", drive),
            BladesNorth = Blades(entry, "north", drive),
        };
    }

    private static CompiledRideArt Compile(string artDirectory, CvgRideEntryDto entry, RideDrive drive, string[] clips)
    {
        if (entry.ItemId == 0U || string.IsNullOrWhiteSpace(entry.Id))
        {
            throw new InvalidDataException($"Ride '{entry.Id}' needs an itemId and an id");
        }

        if (entry.ShadowRadius <= 0f)
        {
            throw new InvalidDataException($"Ride '{entry.Id}' needs a shadowRadius above 0");
        }

        string behindPath = Path.GetFullPath(Path.Combine(artDirectory, entry.File));
        string frontPath = Path.GetFullPath(Path.Combine(artDirectory, entry.FrontFile));
        CompiledVectorRig behind = CvgBlueprintCompiler.CompileRig(behindPath, entry.Title, 1, entry.AccentColor);
        CompiledVectorRig front = CvgBlueprintCompiler.CompileRig(frontPath, entry.Title, 1, entry.AccentColor);
        foreach (string clip in clips)
        {
            if (!behind.TryGetAnimation(clip, out _))
            {
                throw new InvalidDataException($"Ride '{entry.Id}' needs the clip '{clip}'");
            }
        }

        RequireSharedClips(entry, behindPath, frontPath);
        RequireSameSkeleton(entry, behind, front);
        return new CompiledRideArt(
            entry.ItemId,
            entry.Id,
            entry.Title,
            behind.AccentColor,
            behind,
            front,
            Seat(entry, "south"),
            Seat(entry, "side"),
            Seat(entry, "north"),
            entry.ShadowRadius,
            drive);
    }

    private static Vector2 Seat(CvgRideEntryDto entry, string view) =>
        entry.Seat is not null && entry.Seat.TryGetValue(view, out CvgPointDto? point) && point is not null
            ? new Vector2(point.X, point.Y)
            : throw new InvalidDataException($"Ride '{entry.Id}' needs a seat.{view}");

    private static Vector2[] Blades(CvgRideEntryDto entry, string view, RideDrive drive)
    {
        if (drive != RideDrive.Oars)
        {
            return [];
        }

        if (entry.Blades is null || !entry.Blades.TryGetValue(view, out List<CvgPointDto>? points) || points.Count == 0)
        {
            throw new InvalidDataException($"Boat '{entry.Id}' needs blades.{view}");
        }

        Vector2[] blades = new Vector2[points.Count];
        for (int i = 0; i < blades.Length; i++)
        {
            blades[i] = new Vector2(points[i].X, points[i].Y);
        }

        return blades;
    }

    // Both rigs are posed once, so the front one has to play the clips of the one behind.
    private static void RequireSharedClips(CvgRideEntryDto entry, string behindPath, string frontPath)
    {
        CvgEntityRigDto front = JsonSerializer.Deserialize(File.ReadAllText(frontPath), CvgJsonContext.Default.CvgEntityRigDto)
            ?? throw new InvalidDataException($"Rig blueprint null: {frontPath}");
        string? source = string.IsNullOrWhiteSpace(front.AnimationsFrom)
            ? null
            : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(frontPath) ?? string.Empty, front.AnimationsFrom));
        if (!string.Equals(source, behindPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Ride '{entry.Id}' frontFile must take its animationsFrom '{entry.File}'");
        }
    }

    private static void RequireSameSkeleton(CvgRideEntryDto entry, CompiledVectorRig behind, CompiledVectorRig front)
    {
        for (VectorBoneId bone = VectorBoneId.Root; bone < VectorBoneId.Count; bone++)
        {
            if (behind.GetBonePivot(bone) != front.GetBonePivot(bone))
            {
                throw new InvalidDataException($"Ride '{entry.Id}' rigs must share their bonePivots ({bone} differs)");
            }
        }
    }
}
