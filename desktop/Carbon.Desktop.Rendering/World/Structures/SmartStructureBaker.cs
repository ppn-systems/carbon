// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Context-aware 2.5D architectural geometry baker for walls, doors, and floors (ADR-047).
/// Eliminates grid seams, draws exposed-edge trim/drop-shadows only where geometry meets open air,
/// varies planks and flagstones deterministically by world coordinate, and renders doors oriented to
/// either East–West or North–South walls (auto-snapped or manually rotated via <c>[R]</c>).
/// </summary>
internal static partial class SmartStructureBaker
{
    private readonly record struct SurfaceTarget(ChunkMeshBuilder? Mesh, GeometryBatch? Batch, byte Alpha)
    {
        public void Rect(float x, float y, float w, float h, ColorRgba col)
        {
            if (w <= 0f || h <= 0f || col.A == 0)
            {
                return;
            }

            ColorRgba c = this.Alpha == 255
                ? col
                : new ColorRgba(col.R, col.G, col.B, (byte)(col.A * this.Alpha / 255));
            RectangleF rect = new(x, y, w, h);
            if (this.Mesh is not null)
            {
                this.Mesh.AddRectangle(in rect, c);
            }
            else
            {
                this.Batch?.FillRectangle(rect, c);
            }
        }
    }

    private static bool IsWallConnectable(ChunkWorld2D world, int tx, int ty) =>
        world.Buildings.TryGetStructure(tx, ty, out StructureTile s) &&
        !s.IsDestroyed &&
        WallAutotiler.CanConnectToWall(s.Category);

    private static bool IsWallLikeBuildingOrSite(ChunkWorld2D world, int tx, int ty)
    {
        if (IsWallConnectable(world, tx, ty))
        {
            return true;
        }

        return world.Construction.TryGetSiteAt(tx, ty, out _, out _, out ConstructionSite site) &&
               site.Type is StructureKind.WoodWall or StructureKind.StoneWall or StructureKind.SandstoneWall or
               StructureKind.MetalWall or StructureKind.WoodDoor or StructureKind.StoneDoor or
               StructureKind.MetalDoor or StructureKind.RoofPillar;
    }

    private static bool HasFloorContinuity(ChunkWorld2D world, int tx, int ty)
    {
        if (world.Buildings.TryGetStructure(tx, ty, out StructureTile s) && !s.IsDestroyed)
        {
            if (s.Category == StructureCategory.Floor || WallAutotiler.CanConnectToWall(s.Category))
            {
                return true;
            }
        }

        return world.Construction.TryGetRecord(tx, ty, out StructureRecord rec) && rec.FloorBeneath != StructureKind.None;
    }

    private static bool HasBridgeOrFloor(ChunkWorld2D world, int tx, int ty)
    {
        if (world.Buildings.TryGetStructure(tx, ty, out StructureTile s) &&
            !s.IsDestroyed &&
            s.Category == StructureCategory.Floor)
        {
            return true;
        }

        return world.Construction.TryGetRecord(tx, ty, out StructureRecord rec) &&
               rec.FloorBeneath != StructureKind.None;
    }

    private static uint TileHash(int x, int y)
    {
        unchecked
        {
            uint h = ((uint)x * 0x9E3779B1U) ^ ((uint)y * 0x85EBCA77U);
            h ^= h >> 16;
            h *= 0x7FEB352DU;
            h ^= h >> 15;
            return h;
        }
    }

    private static ColorRgba VaryColor(ColorRgba c, uint hash, int deltaRange)
    {
        int span = (deltaRange * 2) + 1;
        int delta = (int)(hash % (uint)span) - deltaRange;
        return new ColorRgba(
            (byte)Math.Clamp(c.R + delta, 0, 255),
            (byte)Math.Clamp(c.G + delta, 0, 255),
            (byte)Math.Clamp(c.B + (delta / 2), 0, 255),
            c.A);
    }
}
