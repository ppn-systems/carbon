// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Construction;

namespace Carbon.Desktop.Rendering.World.Structures.Bakers;

/// <summary>
/// Bakes the blueprint or frame of a floor being laid under a piece: a tinted tile with its rim, before the pieces, so
/// that the piece stands over it.
/// </summary>
internal static class UnderFloorSiteBaker
{
    private static readonly ColorRgba s_blueprintFill = new(59, 130, 246, 110);
    private static readonly ColorRgba s_blueprintRim = new(147, 197, 253, 255);
    private static readonly ColorRgba s_frameFill = new(180, 130, 70, 140);
    private static readonly ColorRgba s_frameRim = new(230, 180, 100, 255);

    public static void Bake(ChunkMeshBuilder builder, float x, float y, float size, ConstructionStage stage)
    {
        bool frame = stage == ConstructionStage.Frame;
        ColorRgba rim = frame ? s_frameRim : s_blueprintRim;
        float line = size / 16f;
        builder.AddRectangle(new RectangleF(x, y, size, size), frame ? s_frameFill : s_blueprintFill);
        builder.AddRectangle(new RectangleF(x, y, size, line), rim);
        builder.AddRectangle(new RectangleF(x, y + size - line, size, line), rim);
        builder.AddRectangle(new RectangleF(x, y + line, line, size - (2f * line)), rim);
        builder.AddRectangle(new RectangleF(x + size - line, y + line, line, size - (2f * line)), rim);
    }
}
