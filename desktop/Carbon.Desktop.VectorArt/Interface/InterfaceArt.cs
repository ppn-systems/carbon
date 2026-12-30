// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.ArtPixels;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.VectorArt.Interface;

/// <summary>
/// The one way the interface draws a figure or an icon from the art (ADR-188): on the art-pixel grid of its pass, standing
/// on a corner of a square. What stands around it (panels, frames, gauges, text) stays sharp. No widget rounds or scales art
/// on its own; where the batch has no grid (Pixel Art off, Low) everything is drawn as it always was.
/// </summary>
internal static class InterfaceArt
{
    /// <summary>Takes several shapes of one picture onto the grid together: a figure's shadow, a wash over a portrait.</summary>
    public static ArtPixelScope Scope(GeometryBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        return batch.ArtPixels();
    }

    /// <summary>Draws <paramref name="rig"/> facing south within <paramref name="side"/> units around <paramref name="center"/>.</summary>
    public static void Portrait(
        GeometryBatch batch,
        CompiledVectorRig rig,
        Vector2 center,
        float side,
        IVectorArtLibrary? art,
        float time = 0f,
        string clip = "idle",
        CharacterPalette? palette = null)
    {
        using ArtPixelScope scope = Scope(batch);
        VectorRigRenderer.DrawPortraitRig(batch, rig, batch.SnapToArtPixel(center), side, Direction8.South, clip, time, palette: palette, art: art);
    }

    /// <summary>Draws <paramref name="rig"/> whole, standing on <paramref name="feet"/>, <paramref name="height"/> units tall.</summary>
    public static void Figure(
        GeometryBatch batch,
        CompiledVectorRig rig,
        Vector2 feet,
        float height,
        Direction8 facing,
        IVectorArtLibrary? art,
        float time,
        CharacterPalette? palette = null,
        VisualEquipmentLoadout equipment = default,
        CompiledItemVectorArt? held = null)
    {
        using ArtPixelScope scope = Scope(batch);
        VectorRigRenderer.DrawEntityRig(
            batch,
            rig,
            batch.SnapToArtPixel(feet),
            facing,
            "idle",
            time,
            isNormalized: false,
            targetHeightOverride: height,
            equippedItem: held,
            palette: palette,
            equipment: equipment,
            art: art);
    }

    /// <summary>Draws an item with its forge and enchant effects, <paramref name="size"/> units across.</summary>
    public static void Gear(
        GeometryBatch batch,
        CompiledItemVectorArt item,
        Vector2 center,
        float size,
        byte upgradeLevel,
        EnchantGlow glow,
        float time,
        GraphicsQuality quality,
        byte alpha = 255)
    {
        using ArtPixelScope scope = Scope(batch);
        GearIcon.Draw(batch, item, batch.SnapToArtPixel(center), size, upgradeLevel, glow, time, quality, alpha);
    }

    /// <summary>Draws a sign or a bare item, <paramref name="size"/> units across.</summary>
    public static void Icon(GeometryBatch batch, CompiledItemVectorArt item, Vector2 center, float size)
    {
        using ArtPixelScope scope = Scope(batch);
        VectorRigRenderer.DrawItemIcon(batch, item, batch.SnapToArtPixel(center), size);
    }

    /// <summary>Draws the shapes of a structure or a prop from <paramref name="origin"/>, one art unit <paramref name="scale"/> units.</summary>
    public static void Shapes(
        GeometryBatch batch, ReadOnlySpan<CompiledVectorShape> shapes, Vector2 origin, float scale, byte alpha = 255)
    {
        using ArtPixelScope scope = Scope(batch);
        ShapeListPainter.Draw(batch, shapes, batch.SnapToArtPixel(origin), scale, scale, alpha: alpha);
    }

    /// <summary>Draws a structure's drawing, whose art lives in a 32 x 32 tile, centred and <paramref name="size"/> units across.</summary>
    public static void Structure(GeometryBatch batch, ReadOnlySpan<CompiledVectorShape> shapes, Vector2 center, float size)
    {
        float scale = size / 32f;
        Shapes(batch, shapes, center - new Vector2(16f * scale, 16f * scale), scale);
    }
}
