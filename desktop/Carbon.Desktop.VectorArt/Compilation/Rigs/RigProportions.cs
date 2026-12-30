// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Rigs;

namespace Carbon.Desktop.VectorArt.Compilation.Rigs;

/// <summary>How tall and how wide a rig stands.</summary>
internal static class RigProportions
{
    /// <summary>Where a head mark sits: what the file states, else nine tenths of the world height.</summary>
    public static float HeadTop(CvgEntityRigDto dto) => dto.HeadTopOffset > 0f ? dto.HeadTopOffset : dto.WorldHeight * 0.9f;

    /// <summary>
    /// The highest point the body's own parts are drawn at, which a head mark may not cover. Weapons and staffs ride the
    /// arm bones and may tower over it.
    /// </summary>
    public static float DrawnTop(CvgEntityRigDto dto)
    {
        float top = 0f;
        foreach (CvgShapeDto shape in dto.Shapes)
        {
            if (shape.Bone is "head" or "headgear" or "body" or "cape")
            {
                top = MathF.Min(top, TopOf(shape));
            }
        }

        return top;
    }

    public static float TorsoWidthScale(CvgEntityRigDto dto, string filePath) =>
        dto.TorsoWidthScale is > 0.5f and <= 1.5f
            ? dto.TorsoWidthScale
            : throw new InvalidDataException($"Rig '{dto.Id}' torsoWidthScale must be in (0.5, 1.5] in {filePath}");

    private static float TopOf(CvgShapeDto shape)
    {
        if (shape.Points is { Count: > 0 } points)
        {
            float highest = points[0][1];
            foreach (float[] point in points)
            {
                highest = MathF.Min(highest, point[1]);
            }

            return highest;
        }

        return shape.Kind switch
        {
            "ellipse" or "ring" => shape.Y - shape.Ry,
            "line" or "capsule" => MathF.Min(shape.Y, shape.Y2) - (shape.Thickness * 0.5f),
            _ => shape.Y,
        };
    }
}
