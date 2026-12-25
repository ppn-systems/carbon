// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>
/// The still things of the camp, all from the art catalog at one art pixel a cell, so a mod that replaces their art
/// changes the camp too: tent, pack, sword, log, campfire, waystone, lantern and bushes.
/// </summary>
internal static class CampScenery
{
    /// <summary>World units of one art pixel (look rule 1), so of one cell.</summary>
    public const float WorldPerCell = 1.5f;

    // Low enough to sit on.
    private const float LogScale = 0.75f;
    private const float Scale = 1f / WorldPerCell;
    private const uint IronSword = 3;
    private const uint IronLantern = 354;
    private static readonly ColorRgba s_earth = new(98, 78, 68, 255);
    private static readonly ColorRgba s_earthLit = new(164, 128, 96, 255);
    private static readonly ColorRgba s_shadow = new(10, 14, 28, 170);

    /// <summary>Draws the scenery; one unit of <paramref name="batch"/> is one cell.</summary>
    public static void Draw(GeometryBatch batch, IVectorArtLibrary art, SceneLayout layout)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(art);
        ArgumentNullException.ThrowIfNull(layout);
        int ground = layout.Ground;

        DrawProp(batch, art, MapPropKind.Bush, layout.TentX - 40, ground - 8, 0.85f);
        DrawCamp(batch, art, "camp_tent", layout.TentX, ground);
        DrawItem(batch, art, IronSword, new Vector2(layout.TentX + 32, ground - 8), 1.05f, MathF.PI * 0.75f);
        // Earth heaped over the lower blade, with its shadow, so the sword stands in the ground.
        batch.FillRectangle(new RectangleF(layout.TentX + 25, ground + 2, 15f, 3f), s_shadow);
        batch.FillRectangle(new RectangleF(layout.TentX + 28, ground + 1, 9f, 2f), s_earth);
        batch.FillRectangle(new RectangleF(layout.TentX + 30, ground, 5f, 1f), s_earthLit);
        DrawCamp(batch, art, "camp_pack", layout.TentX - 25, ground - 1);
        DrawCamp(batch, art, "camp_log", layout.LogX, ground + 1, LogScale);
        DrawStructure(batch, art, StructureKind.Campfire, layout.FireX, ground + 8);

        DrawStructure(batch, art, StructureKind.Waystone, layout.WaystoneX, ground + 3);
        DrawItem(batch, art, IronLantern, new Vector2(layout.LanternLightX, layout.LanternLightY), 0.9f, 0f);
        DrawProp(batch, art, MapPropKind.Bush, layout.CottageLeft + 66, ground + 1, 1.0f);
        DrawProp(batch, art, MapPropKind.Bush, layout.CottageLeft - 4, ground + 2, 0.7f);
    }

    private static void DrawCamp(GeometryBatch batch, IVectorArtLibrary art, string id, int x, int foot, float size = 1f)
    {
        if (art.TryGetUiIcon(id, out CompiledItemVectorArt? icon))
        {
            RigShapePainter.DrawItemShapes(batch, icon, new Vector2(x, foot), Scale * size, 0f, ItemArtTint.None);
        }
    }

    // The icon's design box is 20 units, drawn as large as the item is in the hand.
    private static void DrawItem(GeometryBatch batch, IVectorArtLibrary art, uint itemId, Vector2 centre, float size, float turn)
    {
        if (art.TryGetItem(itemId, out CompiledItemVectorArt? item))
        {
            RigShapePainter.DrawItemShapes(batch, item, centre, size, turn, ItemArtTint.None);
        }
    }

    private static void DrawStructure(GeometryBatch batch, IVectorArtLibrary art, StructureKind kind, int x, int foot)
    {
        if (!art.TryGetStructure((byte)kind, out CompiledStructureArt? structure))
        {
            return;
        }

        // Structure art fills a 32-unit tile and stands near its foot.
        BonePose pose = BonePose.Identity;
        Vector2 origin = new(x - (16f * Scale), foot - (29f * Scale));
        foreach (CompiledVectorShape shape in structure.Shapes)
        {
            RigShapePainter.DrawShapeAt(batch, in shape, in pose, origin, Scale, Scale);
        }
    }

    private static void DrawProp(GeometryBatch batch, IVectorArtLibrary art, MapPropKind kind, int x, int foot, float size)
    {
        if (!art.TryGetProp((byte)kind, out CompiledPropArt? prop) || prop.GroundBodies[0].Length == 0)
        {
            return;
        }

        BonePose pose = BonePose.Identity;
        foreach (CompiledVectorShape shape in prop.GroundBodies[0][0])
        {
            RigShapePainter.DrawShapeAt(batch, in shape, in pose, new Vector2(x, foot - (8f * size * Scale)), size * Scale, size * Scale);
        }
    }
}
