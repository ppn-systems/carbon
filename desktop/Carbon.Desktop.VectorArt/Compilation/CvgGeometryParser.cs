// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Motion;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Rigs;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compilation;

/// <summary>
/// Parses low-level <c>.cvg.json</c> shape primitives, animation tracks, bone pivots, and palette colours
/// into runtime-ready vector art structures.
/// </summary>
internal static class CvgGeometryParser
{
    public static CompiledVectorShape[] CompileShapes(
        List<CvgShapeDto> list,
        Dictionary<string, string>? palette,
        string filePath)
    {
        CompiledVectorShape[] compiled = new CompiledVectorShape[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            CvgShapeDto s = list[i];
            VectorShapeKind kind = ParseShapeKind(s.Kind, filePath);
            VectorBoneId bone = ParseBone(s.Bone);
            VectorFacingFilter facing = ParseFacing(s.Facing);

            Vector2[]? pts = null;
            if (kind == VectorShapeKind.Polygon)
            {
                if (s.Points is null || s.Points.Count < 3 || s.Points.Count > 12)
                {
                    throw new InvalidDataException($"Polygon must have 3..12 vertices in {filePath}");
                }

                pts = new Vector2[s.Points.Count];
                for (int v = 0; v < s.Points.Count; v++)
                {
                    pts[v] = new Vector2(s.Points[v][0], s.Points[v][1]);
                }
            }

            Vector2 p0 = new(s.X, s.Y);
            Vector2 p1 = kind switch
            {
                VectorShapeKind.Rect => new Vector2(s.W, s.H),
                VectorShapeKind.Capsule or VectorShapeKind.Line => new Vector2(s.X2, s.Y2),
                VectorShapeKind.Ring => new Vector2(s.Rx, s.Ry > 0f ? s.Ry : s.Rx * 0.45f),
                VectorShapeKind.Ellipse or VectorShapeKind.Polygon or _ => new Vector2(s.Rx, s.Ry),
            };

            bool hasOutline = !string.IsNullOrWhiteSpace(s.OutlineColor);
            ColorRgba outline = hasOutline ? ParseColor(s.OutlineColor!, palette) : default;
            VectorPaletteRole role = ParseRole(s.Role);

            compiled[i] = new CompiledVectorShape(
                kind,
                bone,
                facing,
                p0,
                p1,
                s.RotDeg * (MathF.PI / 180f),
                s.Thickness > 0f ? s.Thickness : 1.5f,
                ParseColor(s.Color, palette),
                hasOutline,
                outline,
                s.OutlineThickness > 0f ? s.OutlineThickness : 1.1f,
                pts,
                role,
                MathF.Max(0f, s.Shade))
            {
                Bend = s.Bend,
                Hangs = s.Hangs,
            };
        }

        return compiled;
    }

    public static Dictionary<string, CompiledVectorAnimation> CompileAnimations(Dictionary<string, CvgAnimationDto> raw)
    {
        Dictionary<string, CompiledVectorAnimation> dict = new(raw.Count, StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, CvgAnimationDto> kvp in raw)
        {
            CvgAnimationDto src = kvp.Value;
            CompiledKeyframe[] frames = new CompiledKeyframe[src.Tracks.Count];
            for (int i = 0; i < src.Tracks.Count; i++)
            {
                CvgKeyframeDto kfDto = src.Tracks[i];
                BonePose[] bones = new BonePose[(int)VectorBoneId.Count];
                for (int b = 0; b < bones.Length; b++)
                {
                    bones[b] = BonePose.Identity;
                }

                foreach (KeyValuePair<string, CvgBonePoseDto> bk in kfDto.Bones)
                {
                    int idx = (int)ParseBone(bk.Key);
                    CvgBonePoseDto p = bk.Value;
                    bones[idx] = new BonePose
                    {
                        Dx = p.Dx,
                        Dy = p.Dy,
                        RotRad = p.RotDeg * (MathF.PI / 180f),
                        ScaleX = p.ScaleX ?? 1f,
                        ScaleY = p.ScaleY ?? 1f,
                    };
                }

                frames[i] = new CompiledKeyframe(kfDto.T, bones, KeyframeEasing.Parse(kfDto.Ease));
            }

            Array.Sort(frames, static (a, b) => a.Time.CompareTo(b.Time));
            AttackPhaseMarks? marks = src.PhaseMarks is null
                ? null
                : AttackPhaseMarks.Create(src.PhaseMarks.WindupEnd, src.PhaseMarks.TravelEnd, src.PhaseMarks.ActiveEnd);
            if (src.Wrist is not null && src.Wrist.Length != HeroAttackPose.WristKeyCount)
            {
                throw new InvalidDataException($"Clip '{kvp.Key}' wrist must list {HeroAttackPose.WristKeyCount} angles (apex, cock, impact, follow-through, settle)");
            }

            dict[kvp.Key] = new CompiledVectorAnimation(src.Duration, src.Loop, frames, marks, src.BlendIn, src.StrideLength, src.Wrist)
            {
                MadeForHeight = src.MadeForHeight,
            };
        }

        return dict;
    }

    public static Vector2[] CompilePivots(Dictionary<string, CvgPointDto>? raw, float designHeight)
    {
        float h = MathF.Max(16f, designHeight);
        Vector2[] pivots = new Vector2[(int)VectorBoneId.Count];
        pivots[(int)VectorBoneId.Root] = Vector2.Zero;
        pivots[(int)VectorBoneId.Cape] = new Vector2(0f, -h * 0.52f);
        pivots[(int)VectorBoneId.Tail] = new Vector2(0f, -h * 0.28f);
        pivots[(int)VectorBoneId.LegLeft] = new Vector2(-h * 0.08f, -h * 0.28f);
        pivots[(int)VectorBoneId.LegRight] = new Vector2(h * 0.08f, -h * 0.28f);
        pivots[(int)VectorBoneId.Body] = new Vector2(0f, -h * 0.42f);
        pivots[(int)VectorBoneId.ArmBack] = new Vector2(-h * 0.16f, -h * 0.56f);
        pivots[(int)VectorBoneId.ArmFront] = new Vector2(h * 0.16f, -h * 0.56f);
        pivots[(int)VectorBoneId.Head] = new Vector2(0f, -h * 0.72f);
        pivots[(int)VectorBoneId.Headgear] = new Vector2(0f, -h * 0.76f);
        pivots[(int)VectorBoneId.Aura] = new Vector2(0f, -h * 0.48f);

        if (raw is not null)
        {
            foreach (KeyValuePair<string, CvgPointDto> kvp in raw)
            {
                if (kvp.Value is not null)
                {
                    int idx = (int)ParseBone(kvp.Key);
                    pivots[idx] = new Vector2(kvp.Value.X, kvp.Value.Y);
                }
            }
        }

        return pivots;
    }

    /// <summary>
    /// The joints of a profile: <paramref name="pivots"/>, with those of <paramref name="side"/> in their place. A giant's
    /// shoulders lie far apart seen from the front and nearly behind each other seen from the side.
    /// <see langword="null"/> when the rig names none for its profile.
    /// </summary>
    public static Vector2[]? CompileSidePivots(Dictionary<string, CvgPointDto>? side, Vector2[] pivots)
    {
        if (side is null)
        {
            return null;
        }

        Vector2[] profile = [.. pivots];
        foreach ((string bone, CvgPointDto point) in side)
        {
            profile[(int)ParseBone(bone)] = new Vector2(point.X, point.Y);
        }

        return profile;
    }

    public static Vector2 ResolveGrip(Dictionary<string, CvgPointDto>? grips, string key, Vector2 fallback)
    {
        if (grips is not null && grips.TryGetValue(key, out CvgPointDto? pt) && pt is not null)
        {
            return new Vector2(pt.X, pt.Y);
        }

        return fallback;
    }

    public static ColorRgba ParseColor(string raw, Dictionary<string, string>? palette)
    {
        string value = raw;
        if (value.StartsWith('$') && palette is not null && palette.TryGetValue(value[1..], out string? mapped))
        {
            value = mapped;
        }

        ReadOnlySpan<char> hex = value.StartsWith('#') ? value.AsSpan(1) : value.AsSpan();
        if (hex.Length == 6)
        {
            byte r = byte.Parse(hex[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte g = byte.Parse(hex.Slice(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte b = byte.Parse(hex.Slice(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new ColorRgba(r, g, b, 255);
        }

        if (hex.Length == 8)
        {
            byte r = byte.Parse(hex[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte g = byte.Parse(hex.Slice(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte b = byte.Parse(hex.Slice(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte a = byte.Parse(hex.Slice(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new ColorRgba(r, g, b, a);
        }

        return ColorRgba.White;
    }

    private static VectorShapeKind ParseShapeKind(string kind, string filePath) => kind.ToLowerInvariant() switch
    {
        "ellipse" or "circle" => VectorShapeKind.Ellipse,
        "rect" => VectorShapeKind.Rect,
        "capsule" => VectorShapeKind.Capsule,
        "polygon" or "triangle" => VectorShapeKind.Polygon,
        "line" => VectorShapeKind.Line,
        "ring" => VectorShapeKind.Ring,
        _ => throw new InvalidDataException($"Unknown shape kind '{kind}' in {filePath}"),
    };

    public static VectorBoneId ParseBone(string bone) => KnownBone(bone) ?? VectorBoneId.Body;

    /// <summary>Gets the bone <paramref name="bone"/> names, or <see langword="null"/> when it names none.</summary>
    public static VectorBoneId? KnownBone(string bone) => bone.ToLowerInvariant() switch
    {
        "root" => VectorBoneId.Root,
        "cape" => VectorBoneId.Cape,
        "tail" => VectorBoneId.Tail,
        "legleft" => VectorBoneId.LegLeft,
        "legright" => VectorBoneId.LegRight,
        "body" => VectorBoneId.Body,
        "armback" => VectorBoneId.ArmBack,
        "head" => VectorBoneId.Head,
        "headgear" => VectorBoneId.Headgear,
        "armfront" => VectorBoneId.ArmFront,
        "aura" => VectorBoneId.Aura,
        _ => null,
    };

    private static VectorFacingFilter ParseFacing(string facing) => facing.ToLowerInvariant() switch
    {
        "south" => VectorFacingFilter.South,
        "side" => VectorFacingFilter.Side,
        "north" => VectorFacingFilter.North,
        "notnorth" => VectorFacingFilter.NotNorth,
        "notside" => VectorFacingFilter.NotSide,
        "any" or _ => VectorFacingFilter.Any,
    };

    private static VectorPaletteRole ParseRole(string? role) =>
        string.IsNullOrWhiteSpace(role)
            ? VectorPaletteRole.None
            : role.ToLowerInvariant() switch
            {
                "skin" => VectorPaletteRole.Skin,
                "skinshadow" or "skin_shadow" => VectorPaletteRole.SkinShadow,
                "hair" => VectorPaletteRole.Hair,
                "eye" => VectorPaletteRole.Eye,
                _ => VectorPaletteRole.None,
            };
}
