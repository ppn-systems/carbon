// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.ItemCells.Stage;

/// <summary>
/// A thing on a stage, for a window that makes or makes better: a well with a floor, a soft light in square cells in the
/// colour of the thing's rarity, and the thing with its level, aura and sheen as <see cref="GearIcon"/> draws them. When
/// told that the thing came or changed it swells and its light flares. Nothing is allocated.
/// </summary>
internal sealed class ThingStage
{
    private const float LightCell = 6f;
    private const float FloorShare = 0.72f;
    private const float BehindShare = 1.5f;
    private const float CrowdedShare = 0.7f;
    private const float CrowdedLight = 3f;
    private const float FootHeight = 3f;
    private const float ShadowShare = 0.56f;

    private static readonly ColorRgba s_well = new(6, 8, 13, 150);
    private static readonly ColorRgba s_floor = new(255, 255, 255, 10);
    private static readonly ColorRgba s_floorLight = new(255, 255, 255, 24);
    private static readonly ColorRgba s_ledge = new(0, 0, 0, 90);
    private static readonly ColorRgba s_shadow = new(0, 0, 0, 150);
    private static readonly ColorRgba s_plain = new(196, 176, 140, 255);

    // Outer to inner: the share of the stage's height, then the alpha at rest and what the flare adds.
    private static readonly (float Radius, byte Still, byte Flare)[] s_rings = [(0.44f, 12, 20), (0.34f, 14, 26), (0.23f, 18, 34)];

    private float _came = -100f;

    /// <summary>Takes that the thing on the stage came or changed, at <paramref name="time"/> seconds of the window.</summary>
    public void Arrive(float time) => _came = time;

    /// <summary>Draws the well and its floor, in a skin pass.</summary>
    public static void DrawWell(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF stage)
    {
        ArgumentNullException.ThrowIfNull(skin);
        UiSurface.DrawCard(spriteBatch, skin, in stage);
        skin.DrawFill(spriteBatch, in stage, s_well);
        float floor = MathF.Floor(stage.Y + (stage.Height * FloorShare));
        skin.DrawFill(spriteBatch, new RectangleF(stage.X, floor, stage.Width, stage.Bottom - floor), s_floor);
        skin.DrawEdge(spriteBatch, new RectangleF(stage.X, floor, stage.Width, 2f), UiSide.Top, 2f, s_floorLight);
        skin.DrawEdge(spriteBatch, in stage, UiSide.Top, 3f, s_ledge);
    }

    /// <summary>Draws the light and the thing centred on <paramref name="center"/>, in a geometry pass.</summary>
    public void DrawThing(
        GeometryBatch batch,
        IVectorArtLibrary? art,
        in ItemCellState thing,
        in RectangleF stage,
        Vector2 center,
        float size,
        float time,
        in ThingStageStyle style)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float age = time - _came;
        ColorRgba tint = thing.Rarity.A > 0 ? thing.Rarity : s_plain;
        DrawLight(batch, in stage, center, size, tint, ThingStageMotion.Flare(age, style.ReduceFlashes), style.Light);

        // Over the shadow, which reaches the foot under a thing this large.
        if (size > stage.Height * CrowdedShare && !thing.Empty)
        {
            batch.FillRectangle(new RectangleF(stage.X, stage.Bottom - FootHeight, stage.Width, FootHeight), tint);
        }

        if (thing.Empty || art is null || !art.TryGetItem(thing.ItemId, out CompiledItemVectorArt? item))
        {
            return;
        }

        InterfaceArt.Gear(batch, item, center, size * ThingStageMotion.Scale(age, style.ReduceMotion), thing.Level, thing.Glow, time, style.Sheen);
    }

    /// <summary>
    /// Draws the light behind a thing and the shadow under it, centred on <paramref name="center"/>, for what stands on a
    /// stage and is not an item: a creature, a villager, a building.
    /// </summary>
    /// <param name="batch">The geometry pass.</param>
    /// <param name="stage">The stage, which nothing leaves.</param>
    /// <param name="center">The middle of the thing.</param>
    /// <param name="size">How far across the thing is.</param>
    /// <param name="tint">The colour of the light; none is the plain warm one.</param>
    /// <param name="flare">How far above its rest the light is, from 1 down to 0.</param>
    /// <param name="quality">Low quality draws no light.</param>
    /// <param name="strength">How many times stronger than on a bench the light is, on a stage that only shows.</param>
    /// <param name="shadowShare">How far under the middle the shadow lies, as a share of <paramref name="size"/>.</param>
    public static void DrawLight(
        GeometryBatch batch, in RectangleF stage, Vector2 center, float size, ColorRgba tint, float flare, GraphicsQuality quality,
        float strength = 1f, float shadowShare = ShadowShare)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ColorRgba color = tint.A > 0 ? tint : s_plain;

        // A thing that fills its stage hides most of the light: it is stronger there, and the foot takes the colour too.
        if (quality != GraphicsQuality.Low)
        {
            float boost = strength * (size > stage.Height * CrowdedShare ? CrowdedLight : 1f);
            foreach ((float radius, byte still, byte extra) in s_rings)
            {
                // Never hidden behind a thing that fills its stage.
                float side = MathF.Max(stage.Height * radius, size * radius * BehindShare);
                Disk(batch, in stage, center, side, side * 0.82f, LightCell, color.WithAlpha((byte)Math.Min(255f, (still + (extra * flare)) * boost)));
            }
        }

        Disk(batch, in stage, new Vector2(center.X, center.Y + (size * shadowShare)), size * 0.42f, size * 0.09f, 4f, s_shadow);
    }

    // A filled ellipse of whole cells, row by row, kept inside the stage.
    private static void Disk(GeometryBatch batch, in RectangleF stage, Vector2 center, float radiusX, float radiusY, float cell, ColorRgba color)
    {
        int rows = (int)MathF.Round(radiusY / cell);
        for (int y = -rows; y <= rows; y++)
        {
            float t = y / (rows + 0.5f);
            float half = MathF.Round(radiusX * MathF.Sqrt(MathF.Max(0f, 1f - (t * t))) / cell) * cell;
            float left = MathF.Max(stage.X, MathF.Floor(center.X) - half);
            float right = MathF.Min(stage.Right, MathF.Floor(center.X) + half);
            float top = MathF.Max(stage.Y, MathF.Floor(center.Y) + (y * cell) - (cell * 0.5f));
            float bottom = MathF.Min(stage.Bottom, top + cell);
            if (right > left && bottom > top)
            {
                batch.FillRectangle(new RectangleF(left, top, right - left, bottom - top), color);
            }
        }
    }
}
