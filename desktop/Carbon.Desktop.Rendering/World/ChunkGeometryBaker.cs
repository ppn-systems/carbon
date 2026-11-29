// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Desktop.Rendering.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Maps.Topography;
using static Carbon.Desktop.Rendering.World.ChunkTerrainRenderer;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Bakes the static geometry of one terrain chunk (ground, decals, cliffs, ramps, structures, player bridges) into a
/// <see cref="ChunkMeshBuilder"/>. Pure CPU work with no GPU calls, so it runs headless in tests. Owns its scratch
/// buffers, so two renderers never share bake state (audit TS-11). Not thread-safe: one bake at a time per instance.
/// </summary>
internal sealed partial class ChunkGeometryBaker
{
    // Waterfall edges and ripple spots found while baking the current chunk.
    private readonly List<WaterfallEdge> _waterfalls = new();
    private readonly List<RippleSpot> _ripples = new();

    /// <summary>Gets the waterfall edges found by the last <see cref="Bake"/>.</summary>
    public IReadOnlyList<WaterfallEdge> Waterfalls => _waterfalls;

    /// <summary>Gets the ripple spots found by the last <see cref="Bake"/>.</summary>
    public IReadOnlyList<RippleSpot> Ripples => _ripples;

    private (ColorRgba rockBase, ColorRgba rockStrata, ColorRgba rockHighlight, ColorRgba rockShadow) GetCliffPalette(
        BiomeType biome,
        IVectorArtStore? art)
    {
        if (art is not null && art.TryGetBiome((byte)biome, out CompiledBiomeArt? biomeArt))
        {
            return (biomeArt.CliffBase, biomeArt.CliffStrata, biomeArt.CliffHighlight, biomeArt.CliffShadow);
        }

        return biome switch
        {
            BiomeType.RedMesa => (
                new ColorRgba(160, 80, 56, 255),
                new ColorRgba(135, 65, 44, 255),
                new ColorRgba(215, 125, 88, 230),
                new ColorRgba(95, 42, 28, 255)
            ),
            BiomeType.FrozenTundra => (
                new ColorRgba(125, 140, 155, 255),
                new ColorRgba(105, 120, 135, 255),
                new ColorRgba(220, 232, 245, 240),
                new ColorRgba(75, 90, 105, 255)
            ),
            BiomeType.AlpinePeaks => (
                new ColorRgba(165, 180, 198, 255),
                new ColorRgba(135, 150, 168, 255),
                new ColorRgba(240, 248, 255, 250),
                new ColorRgba(95, 110, 128, 255)
            ),
            BiomeType.DuneDesert => (
                new ColorRgba(180, 128, 70, 255),
                new ColorRgba(155, 105, 55, 255),
                new ColorRgba(225, 168, 95, 230),
                new ColorRgba(115, 75, 35, 255)
            ),
            BiomeType.Savanna => (
                new ColorRgba(175, 135, 80, 255),
                new ColorRgba(145, 110, 60, 255),
                new ColorRgba(220, 180, 120, 230),
                new ColorRgba(110, 80, 40, 255)
            ),
            BiomeType.VolcanicAshland => (
                new ColorRgba(45, 44, 50, 255),
                new ColorRgba(34, 33, 38, 255),
                new ColorRgba(105, 105, 115, 230),
                new ColorRgba(22, 21, 25, 255)
            ),
            BiomeType.BlossomWoods => (
                new ColorRgba(85, 90, 88, 255),
                new ColorRgba(65, 72, 70, 255),
                new ColorRgba(210, 180, 195, 230),
                new ColorRgba(45, 50, 48, 255)
            ),
            BiomeType.AncientForest or BiomeType.LushPlains or BiomeType.MistySwamp or BiomeType.TropicalJungle or
            BiomeType.DeepOcean or BiomeType.ShallowWater or BiomeType.BeachSand or _ => (
                new ColorRgba(70, 76, 82, 255),
                new ColorRgba(54, 59, 65, 255),
                new ColorRgba(165, 172, 180, 230),
                new ColorRgba(36, 40, 45, 255)
            )
        };
    }

    private ColorRgba ResolveBiomeColor(BiomeType biome, uint fallbackColorHex, IVectorArtStore? art) =>
        art is not null && art.TryGetBiome((byte)biome, out CompiledBiomeArt? biomeArt)
            ? biomeArt.GroundColor
            : HexToColor(fallbackColorHex);

    private const float CliffFaceHeight = 14f;

    private static readonly ColorRgba s_foam = new(255, 255, 255, 235);
    private static readonly ColorRgba s_foamSoft = new(224, 242, 254, 170);
    private static readonly ColorRgba s_curtainTop = new(110, 205, 245, 235);
    private static readonly ColorRgba s_curtainBottom = new(40, 150, 210, 235);
    private static readonly ColorRgba s_streak = new(200, 236, 252, 220);

    // Quad as two triangles: a, b along the top edge, then the bottom edge offset by `drop`.
    private void AddSlantedBand(ChunkMeshBuilder builder, Vector2 a, Vector2 b, float top, float height, ColorRgba color)
    {
        Vector2 a0 = a + new Vector2(0f, top);
        Vector2 b0 = b + new Vector2(0f, top);
        Vector2 a1 = a0 + new Vector2(0f, height);
        Vector2 b1 = b0 + new Vector2(0f, height);
        builder.AddTriangle(a0, b0, b1, color);
        builder.AddTriangle(a0, b1, a1, color);
    }

    // A cliff face (rock) or a waterfall curtain hanging under the edge a-b (a-b may be slanted).
    private void AddFace(
        ChunkMeshBuilder builder, Vector2 a, Vector2 b, bool isWater, int wtx, int wty,
        ColorRgba rockBase, ColorRgba rockStrata, ColorRgba rockHighlight, ColorRgba rockShadow)
    {
        const float H = CliffFaceHeight;
        if (!isWater)
        {
            this.AddSlantedBand(builder, a, b, 0f, H, rockBase);
            this.AddSlantedBand(builder, a, b, 0f, 2f, rockHighlight);
            this.AddSlantedBand(builder, a, b, 5f, 2.5f, rockStrata);
            this.AddSlantedBand(builder, a, b, 10f, 1.5f, rockStrata);
            this.AddSlantedBand(builder, a, b, H - 2f, 2f, rockShadow);
            return;
        }

        // Waterfall: lighter top half, deeper bottom half, a foaming lip, and falling streaks.
        _waterfalls.Add(new WaterfallEdge(a, b, (wtx * 73856093) ^ (wty * 19349663)));
        this.AddSlantedBand(builder, a, b, 0f, H * 0.5f, s_curtainTop);
        this.AddSlantedBand(builder, a, b, H * 0.5f, H * 0.5f, s_curtainBottom);
        Vector2 dir = b - a;
        uint h = (uint)((wtx * 73856093) ^ (wty * 19349663));
        for (int i = 0; i < 5; i++)
        {
            h = (h ^ (h >> 13)) * 0x5BD1E995;
            float t = ((i + 0.5f) / 5f) + (((((h >> 8) & 0xFF) / 255f) - 0.5f) * 0.12f);
            float w = 1.5f + ((h & 3) * 0.75f);
            Vector2 p = a + (dir * t);
            float len = H * (0.55f + (((h >> 16) & 0xFF) / 255f * 0.45f));
            builder.AddRectangle(new RectangleF(p.X - (w * 0.5f), p.Y + 2f, w, len), (i & 1) == 0 ? s_streak : s_foamSoft);
        }

        // Foam lip with small bubbles along the edge
        this.AddSlantedBand(builder, a, b, -1f, 3f, s_foam);
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = a + (dir * ((i + 0.5f) / 4f));
            builder.AddRectangle(new RectangleF(p.X - 2.5f, p.Y - 2.5f, 5f, 3f), s_foam);
        }
    }

    // Splash pool drawn on the lower tile right below a waterfall (the falling tile's own cell cannot draw
    // there: the next row of tiles is drawn after it and would cover the splash).
    private void BakeTileWaterfallSplash(
        ChunkMeshBuilder builder, int lx, int ly, int wtx, int wty, float x, float y, in MapTile tile, float tileSize)
    {
        if (tile.Biome != BiomeType.ShallowWater)
        {
            return;
        }

        ref readonly MapTile north = ref this.BakeTile(lx, ly - 1);
        if (north.Biome != BiomeType.ShallowWater || north.HeightLevel <= tile.HeightLevel)
        {
            return;
        }

        // Scattered foam clumps rather than a full-width bar, so slanted falls do not leave a staircase.
        float s = tileSize;
        uint h = (uint)((wtx * 83492791) ^ (wty * 19349663));
        for (int i = 0; i < 4; i++)
        {
            h = (h ^ (h >> 13)) * 0x5BD1E995;
            float bx = x + 2f + ((h & 0xFF) / 255f * (s - 14f));
            float by = y + 1f + (((h >> 8) & 0xFF) / 255f * 8f);
            float w = 7f + ((h >> 16) & 7);
            builder.AddRectangle(new RectangleF(bx, by, w, 3f), s_foam);
            builder.AddRectangle(new RectangleF(bx + 1f, by + 3f, w - 2f, 2f), s_foamSoft);
        }
    }

    private void BakeTileCliffFaces(
        ChunkMeshBuilder builder,
        int lx,
        int ly,
        int wtx,
        int wty,
        float x,
        float y,
        in MapTile tile,
        ChunkWorld2D world,
        float tileSize,
        IVectorArtStore? art)
    {
        if (tile.HeightLevel == 0)
        {
            return;
        }

        CliffFaceMask mask = CliffAutotiler.ComputeCliffMask(
            tile.HeightLevel,
            this.BakeTile(lx, ly - 1).HeightLevel,
            this.BakeTile(lx + 1, ly).HeightLevel,
            this.BakeTile(lx, ly + 1).HeightLevel,
            this.BakeTile(lx - 1, ly).HeightLevel);

        if (mask == CliffFaceMask.None)
        {
            return;
        }

        float s = tileSize;
        (ColorRgba rockBase, ColorRgba rockStrata, ColorRgba rockHighlight, ColorRgba rockShadow) = this.GetCliffPalette(tile.Biome, art);
        ColorRgba dropShadow = new(0, 0, 0, 80);

        const float H = CliffFaceHeight;
        bool isWater = tile.Biome == BiomeType.ShallowWater;
        bool south = (mask & CliffFaceMask.South) != 0 &&
            world.NavGrid.GetRamp(wtx, wty) != RampDirection.South &&
            world.NavGrid.GetRamp(wtx, wty + 1) != RampDirection.South;
        bool east = (mask & CliffFaceMask.East) != 0 &&
            world.NavGrid.GetRamp(wtx, wty) != RampDirection.East &&
            world.NavGrid.GetRamp(wtx + 1, wty) != RampDirection.East;
        bool west = (mask & CliffFaceMask.West) != 0 &&
            world.NavGrid.GetRamp(wtx, wty) != RampDirection.West &&
            world.NavGrid.GetRamp(wtx - 1, wty) != RampDirection.West;

        // Outer corners on a diagonal edge are chamfered: one slanted face replaces the south face and the
        // side face, and the lower ground fills the cut-away triangle. Consecutive corner tiles line up,
        // so a diagonal cliff (or waterfall) reads as one straight slope instead of a staircase.
        if (south && (east ^ west))
        {
            ref readonly MapTile below = ref this.BakeTile(lx, ly + 1);
            ColorRgba nw = this.CornerColor(lx, ly, in below, art);
            ColorRgba ne = this.CornerColor(lx + 1, ly, in below, art);
            ColorRgba se = this.CornerColor(lx + 1, ly + 1, in below, art);
            ColorRgba sw = this.CornerColor(lx, ly + 1, in below, art);
            if (east)
            {
                Vector2 a = new(x, y + s - H);
                Vector2 b = new(x + s, y - H);
                builder.AddTriangle(new Vector2(x + s, y), new Vector2(x + s, y + s), new Vector2(x, y + s), ne, se, sw);
                this.AddFace(builder, a, b, isWater, wtx, wty, rockBase, rockStrata, rockHighlight, rockShadow);
                if (!isWater)
                {
                    builder.AddTriangle(new Vector2(x, y + s), new Vector2(x + s, y), new Vector2(x + s, y + 6f), dropShadow);
                }
            }
            else
            {
                Vector2 a = new(x, y - H);
                Vector2 b = new(x + s, y + s - H);
                builder.AddTriangle(new Vector2(x, y), new Vector2(x + s, y + s), new Vector2(x, y + s), nw, se, sw);
                this.AddFace(builder, a, b, isWater, wtx, wty, rockBase, rockStrata, rockHighlight, rockShadow);
                if (!isWater)
                {
                    builder.AddTriangle(new Vector2(x, y), new Vector2(x + s, y + s), new Vector2(x, y + 6f), dropShadow);
                }
            }

            east = false;
            west = false;
            south = false;
        }

        // 1. South Face: the 2.5D wall (or waterfall curtain) facing the camera
        if (south)
        {
            this.AddFace(builder, new Vector2(x, y + s - H), new Vector2(x + s, y + s - H), isWater, wtx, wty, rockBase, rockStrata, rockHighlight, rockShadow);
        }

        // 2. North Face: Top edge drop shadow down onto northern tile
        if ((mask & CliffFaceMask.North) != 0)
        {
            if (world.NavGrid.GetRamp(wtx, wty) != RampDirection.North &&
                world.NavGrid.GetRamp(wtx, wty - 1) != RampDirection.North)
            {
                builder.AddRectangle(new RectangleF(x, y, s, 2.5f), rockShadow);
                builder.AddRectangle(new RectangleF(x, y - 6f, s, 6f), dropShadow);
            }
        }

        // 3. East / West faces: seen from above as narrow strips
        if (east)
        {
            if (isWater)
            {
                builder.AddRectangle(new RectangleF(x + s - 7f, y, 7f, s), s_curtainTop);
                builder.AddRectangle(new RectangleF(x + s - 3f, y, 3f, s), s_curtainBottom);
                builder.AddRectangle(new RectangleF(x + s - 8f, y, 2f, s), s_foam);
            }
            else
            {
                builder.AddRectangle(new RectangleF(x + s - 7f, y, 7f, s), rockBase);
                builder.AddRectangle(new RectangleF(x + s - 7f, y, 1.5f, s), rockHighlight);
                builder.AddRectangle(new RectangleF(x + s - 3f, y, 3f, s), rockShadow);
            }
        }

        if (west)
        {
            if (isWater)
            {
                builder.AddRectangle(new RectangleF(x, y, 7f, s), s_curtainTop);
                builder.AddRectangle(new RectangleF(x, y, 3f, s), s_curtainBottom);
                builder.AddRectangle(new RectangleF(x + 6f, y, 2f, s), s_foam);
            }
            else
            {
                builder.AddRectangle(new RectangleF(x, y, 7f, s), rockBase);
                builder.AddRectangle(new RectangleF(x + 5.5f, y, 1.5f, s), rockHighlight);
                builder.AddRectangle(new RectangleF(x, y, 2f, s), rockShadow);
            }
        }
    }

    private void BakeTileRamps(
        ChunkMeshBuilder builder,
        int wtx,
        int wty,
        float x,
        float y,
        in MapTile tile,
        ChunkWorld2D world,
        float tileSize,
        IVectorArtStore? art)
    {
        RampDirection ramp = world.NavGrid.GetRamp(wtx, wty);
        if (ramp == RampDirection.None)
        {
            return;
        }

        float s = tileSize;
        ColorRgba groundBed = this.ResolveBiomeColor(tile.Biome, tile.ColorRgba, art);
        (ColorRgba rockBase, ColorRgba rockStrata, ColorRgba rockHighlight, ColorRgba rockShadow) = this.GetCliffPalette(tile.Biome, art);

        ColorRgba stairBed = new(
            (byte)Math.Clamp((groundBed.R * 0.55f) + (rockBase.R * 0.45f), 0, 255),
            (byte)Math.Clamp((groundBed.G * 0.55f) + (rockBase.G * 0.45f), 0, 255),
            (byte)Math.Clamp((groundBed.B * 0.55f) + (rockBase.B * 0.45f), 0, 255),
            255);
        ColorRgba treadTop = new(
            (byte)Math.Clamp(rockHighlight.R + 14, 0, 255),
            (byte)Math.Clamp(rockHighlight.G + 14, 0, 255),
            (byte)Math.Clamp(rockHighlight.B + 14, 0, 255),
            255);
        ColorRgba treadAlt = rockBase;
        ColorRgba riserShadow = new(rockShadow.R, rockShadow.G, rockShadow.B, 225);
        ColorRgba footShadow = new(0, 0, 0, 58);

        const float wallW = 4.5f;
        const int steps = 4;

        if (ramp is RampDirection.West or RampDirection.East)
        {
            bool upMate = world.NavGrid.GetRamp(wtx, wty - 1) == ramp;
            bool downMate = world.NavGrid.GetRamp(wtx, wty + 1) == ramp;
            float padTop = upMate ? 0f : wallW;
            float padBot = downMate ? 0f : wallW;
            const float apron = 5f;
            float trailX = ramp == RampDirection.West ? x - apron : x;
            float trailW = s + apron;
            float innerY = y + padTop;
            float innerH = s - padTop - padBot;

            // Blended compacted earthen-stone bed + gravel foot shadow.
            builder.AddRectangle(new RectangleF(trailX, innerY, trailW, innerH), stairBed);
            float footX = ramp == RampDirection.West ? trailX - 3f : trailX + trailW;
            builder.AddRectangle(new RectangleF(footX, innerY + 1f, 3f, innerH - 2f), footShadow);

            // Exterior carved stone curbs only on true outside edges so 2-tile stairs fuse seamlessly.
            if (!upMate)
            {
                builder.AddRectangle(new RectangleF(trailX, y, trailW, wallW), rockBase);
                builder.AddRectangle(new RectangleF(trailX, y + wallW - 1.5f, trailW, 1.5f), rockShadow);
                builder.AddRectangle(new RectangleF(trailX, y, trailW, 1.2f), rockHighlight);
            }

            if (!downMate)
            {
                builder.AddRectangle(new RectangleF(trailX, y + s - wallW, trailW, wallW), rockBase);
                builder.AddRectangle(new RectangleF(trailX, y + s - wallW, trailW, 1.2f), rockHighlight);
                builder.AddRectangle(new RectangleF(trailX, y + s - 1.5f, trailW, 1.5f), rockShadow);
            }

            // 4 carved vertical stone treads with beveled riser drop shadows along slope.
            float stepW = (trailW - 4f) / steps;
            float treadY = innerY + (upMate ? 0f : 2f);
            float treadH = innerH - (upMate ? 0f : 2f) - (downMate ? 0f : 2f);
            for (int i = 0; i < steps; i++)
            {
                int logicalStep = ramp == RampDirection.West ? steps - 1 - i : i;
                float sx = trailX + 2f + (logicalStep * stepW);
                ColorRgba treadColor = (i & 1) == 0 ? treadTop : treadAlt;
                builder.AddRectangle(new RectangleF(sx + 1f, treadY, MathF.Max(2f, stepW - 2.5f), treadH), treadColor);
                float lipX = ramp == RampDirection.West ? sx : sx + stepW - 2f;
                builder.AddRectangle(new RectangleF(lipX, treadY, 2f, treadH), riserShadow);
                builder.AddRectangle(new RectangleF(sx + 1f, treadY, MathF.Max(2f, stepW - 2.5f), 1.2f), rockHighlight);
            }
        }
        else
        {
            bool leftMate = world.NavGrid.GetRamp(wtx - 1, wty) == ramp;
            bool rightMate = world.NavGrid.GetRamp(wtx + 1, wty) == ramp;
            float padLeft = leftMate ? 0f : wallW;
            float padRight = rightMate ? 0f : wallW;
            const float apron = 6f;
            float trailY = ramp == RampDirection.South ? y : y - apron;
            float trailH = s + apron;
            float innerX = x + padLeft;
            float innerW = s - padLeft - padRight;

            // Blended compacted earthen-stone ramp bed + bottom shadow apron.
            builder.AddRectangle(new RectangleF(innerX, trailY, innerW, trailH), stairBed);
            float footY = ramp == RampDirection.South ? trailY + trailH : trailY - 3f;
            builder.AddRectangle(new RectangleF(innerX + 1f, footY, innerW - 2f, 3f), footShadow);

            // Outer stone retaining walls aligned with adjacent cliff rock thickness (merged across paired tiles).
            if (!leftMate)
            {
                builder.AddRectangle(new RectangleF(x, trailY, wallW, trailH), rockBase);
                builder.AddRectangle(new RectangleF(x, trailY, 1.5f, trailH), rockShadow);
                builder.AddRectangle(new RectangleF(x + wallW - 1.2f, trailY, 1.2f, trailH), rockHighlight);
            }

            if (!rightMate)
            {
                builder.AddRectangle(new RectangleF(x + s - wallW, trailY, wallW, trailH), rockBase);
                builder.AddRectangle(new RectangleF(x + s - wallW, trailY, 1.2f, trailH), rockHighlight);
                builder.AddRectangle(new RectangleF(x + s - 1.5f, trailY, 1.5f, trailH), rockShadow);
            }

            // 4 crisp horizontal carved stone stair treads with sunlit top edge and dark riser underneath.
            float stepH = (trailH - 4f) / steps;
            float treadX = innerX + (leftMate ? 0f : 2f);
            float treadW = innerW - (leftMate ? 0f : 2f) - (rightMate ? 0f : 2f);
            for (int i = 0; i < steps; i++)
            {
                int logicalStep = ramp == RampDirection.North ? steps - 1 - i : i;
                float sy = trailY + 2f + (logicalStep * stepH);
                ColorRgba treadColor = (i & 1) == 0 ? treadTop : treadAlt;
                float slabH = MathF.Max(2f, stepH - 2.5f);
                builder.AddRectangle(new RectangleF(treadX, sy, treadW, slabH), treadColor);
                builder.AddRectangle(new RectangleF(treadX, sy, treadW, 1.2f), rockStrata);
                builder.AddRectangle(new RectangleF(treadX, sy + slabH, treadW, 2.2f), riserShadow);
            }
        }
    }

    private static void BakeTileBuildings(
        ChunkMeshBuilder builder,
        int wtx,
        int wty,
        float x,
        float y,
        ChunkWorld2D world,
        float tileSize,
        IVectorArtStore? art)
    {
        if (!world.Buildings.TryGetStructure(wtx, wty, out StructureTile structure))
        {
            return;
        }

        float s = tileSize;
        bool hasRecord = world.Construction.TryGetRecord(wtx, wty, out StructureRecord record);
        if (hasRecord && record.FloorBeneath != StructureType.None && structure.Category != StructureCategory.Floor)
        {
            SmartStructureBaker.BakeFloor(builder, wtx, wty, x, y, record.FloorBeneath, world, s);
        }

        switch (structure.Category)
        {
            case StructureCategory.Floor:
                SmartStructureBaker.BakeFloor(builder, wtx, wty, x, y, structure.Type, world, s);
                break;

            case StructureCategory.Wall:
                SmartStructureBaker.BakeWall(builder, wtx, wty, x, y, structure.Type, world, s);
                break;

            case StructureCategory.Door:
                SmartStructureBaker.BakeDoor(builder, wtx, wty, x, y, in structure, hasRecord ? record.Rotation : StructureRotation.North, world, s);
                break;

            case StructureCategory.Pillar:
            case StructureCategory.Station:
            case StructureCategory.Furniture:
            case StructureCategory.None:
            default:
                if (art is not null && art.TryGetStructure((byte)structure.Type, out CompiledStructureArt? structArt))
                {
                    ReadOnlySpan<CompiledVectorShape> shapes = structure.DoorState == DoorState.Open && structArt.OpenShapes.Length > 0
                        ? structArt.OpenShapes
                        : structArt.Shapes;
                    if (structArt.IsMultiTile && hasRecord)
                    {
                        // Multi-tile art (beds, workbenches, market stalls) is drawn once across the footprint, at its anchor.
                        if (record.AnchorOffsetX == 0 && record.AnchorOffsetY == 0)
                        {
                            VectorMeshBaker.StampFootprintShapes(builder, shapes, x, y, s, structArt.FootprintWidth, structArt.FootprintHeight, (int)record.Rotation);
                        }
                    }
                    else
                    {
                        VectorMeshBaker.StampTileShapes(builder, shapes, x, y, s);
                    }
                }
                else
                {
                    ColorRgba fallbackCol = structure.Category switch
                    {
                        StructureCategory.Floor => new ColorRgba(150, 130, 100, 255),
                        StructureCategory.Wall => new ColorRgba(120, 115, 110, 255),
                        StructureCategory.Door => new ColorRgba(135, 95, 60, 255),
                        StructureCategory.Pillar => new ColorRgba(120, 125, 135, 255),
                        StructureCategory.Station => new ColorRgba(72, 82, 98, 255),
                        StructureCategory.Furniture => new ColorRgba(140, 100, 70, 255),
                        StructureCategory.None or _ => default,
                    };
                    if (fallbackCol.A > 0)
                    {
                        builder.AddRectangle(new RectangleF(x + 1f, y + 1f, s - 2f, s - 2f), fallbackCol);
                    }
                }

                break;
        }

        if (world.Buildings.IsRoofedAt(wtx, wty))
        {
            builder.AddRectangle(new RectangleF(x, y, s, s), new ColorRgba(20, 30, 45, 35));
        }
    }

    private static ColorRgba HexToColor(uint hex)
    {
        byte r = (byte)((hex >> 24) & 0xFF);
        byte g = (byte)((hex >> 16) & 0xFF);
        byte b = (byte)((hex >> 8) & 0xFF);
        byte a = (byte)(hex & 0xFF);
        return new ColorRgba(r, g, b, a);
    }
}
