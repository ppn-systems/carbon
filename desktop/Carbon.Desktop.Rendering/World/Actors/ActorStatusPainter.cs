// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Draws the status effects an actor shows as small pixel glyphs with a dark outline and two frames: flames, bubbles,
/// drops, ice crystals at the feet and stars circling the head. Each shape differs in black alone, and a figure never
/// takes more than <see cref="MaxQuads"/> quads however many effects it carries.
/// </summary>
internal static class ActorStatusPainter
{
    /// <summary>Quads one figure's glyphs may take, shared by the effects it shows.</summary>
    public const int MaxQuads = 30;

    /// <summary>The effects that have a glyph; any other draws none.</summary>
    public const ActorVisualEffectMask Glyphs = ActorVisualEffectMask.Burning | ActorVisualEffectMask.Poisoned |
        ActorVisualEffectMask.Bleeding | ActorVisualEffectMask.Frostbite | ActorVisualEffectMask.Stunned;

    private const float FrameSeconds = 0.1f;

    private const int FlameQuads = 6;
    private const int BubbleQuads = 6;
    private const int BloodQuads = 3;
    private const int CrystalQuads = 4;
    private const int StarQuads = 4;

    private const int Flames = 5;
    private const int Bubbles = 3;
    private const int Drops = 3;
    private const int Crystals = 3;
    private const int Stars = 3;

    private static readonly ColorRgba s_outline = new(15, 23, 42, 235);
    private static readonly ColorRgba s_flameHeart = new(255, 243, 176);
    private static readonly ColorRgba s_flameBody = new(249, 115, 22);
    private static readonly ColorRgba s_flameTip = new(185, 28, 28);
    private static readonly ColorRgba s_bubble = new(190, 242, 100);
    private static readonly ColorRgba s_drop = new(220, 38, 80);
    private static readonly ColorRgba s_crystal = new(125, 211, 252);
    private static readonly ColorRgba s_star = new(253, 224, 71);

    /// <summary>The stars on the far side of the head; drawn before the figure so it covers them.</summary>
    public static void DrawBehind(GeometryBatch batch, Vector2 foot, float radius, float height, ActorVisualEffectMask effects, float animTime, ulong seed) =>
        DrawStars(batch, foot, radius, height, effects, animTime, seed, behind: true);

    /// <summary>Every glyph in front of the figure. <paramref name="animTime"/> of 0 holds them still.</summary>
    public static void Draw(GeometryBatch batch, Vector2 foot, float radius, float height, ActorVisualEffectMask effects, float animTime, ulong seed)
    {
        if ((effects & Glyphs) == 0)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);
        float phase = seed % 17 * 0.37f;
        int frame = (int)(animTime / FrameSeconds) & 1;

        if ((effects & ActorVisualEffectMask.Frostbite) != 0)
        {
            int count = Count(effects, CrystalQuads, Crystals);
            for (int i = 0; i < count; i++)
            {
                float side = count == 1 ? -1f : i - ((count - 1) * 0.5f);
                Crystal(batch, px, foot + new Vector2(side * radius * 1.05f, i == 1 && count > 2 ? 2.5f * px : -px), ((frame + i) & 1) == 0);
            }
        }

        if ((effects & ActorVisualEffectMask.Burning) != 0)
        {
            int count = Count(effects, FlameQuads, Flames);
            for (int i = 0; i < count; i++)
            {
                // Flames lick the body at five places, low ones at the sides, and rise a few pixels before starting again.
                float rise = ((animTime * 1.6f) + phase + (i * 0.37f)) % 1f;
                Vector2 at = foot + new Vector2(FlameX(i) * radius, -(height * FlameY(i)) - (rise * 4f * px));
                Flame(batch, px, at, ((frame + i) & 1) == 0);
            }
        }

        if ((effects & ActorVisualEffectMask.Poisoned) != 0)
        {
            int count = Count(effects, BubbleQuads, Bubbles);
            for (int i = 0; i < count; i++)
            {
                float rise = ((animTime * 0.8f) + phase + (i * 0.33f)) % 1f;
                float x = ((i & 1) == 0 ? -0.95f : 0.95f) * radius * (i == 2 ? 0.2f : 1f);
                Bubble(batch, px, foot + new Vector2(x + (frame * px), -(height * 0.35f) - (rise * height * 0.75f)));
            }
        }

        if ((effects & ActorVisualEffectMask.Bleeding) != 0)
        {
            int count = Count(effects, BloodQuads, Drops);
            for (int i = 0; i < count; i++)
            {
                float fall = ((animTime * 1.3f) + phase + 0.5f + (i * 0.33f)) % 1f;
                float x = (i - 1) * radius * 0.75f;
                Drop(batch, px, foot + new Vector2(x, -(height * 0.55f) + (fall * height * 0.5f)));
            }
        }

        DrawStars(batch, foot, radius, height, effects, animTime, seed, behind: false);
    }

    // What one effect may draw when the others on the figure take their share of the quads.
    private static int Count(ActorVisualEffectMask effects, int cost, int most)
    {
        int shown = System.Numerics.BitOperations.PopCount((uint)(effects & Glyphs));
        return Math.Clamp(MaxQuads / Math.Max(1, shown) / cost, 1, most);
    }

    private static float FlameX(int i) => i switch { 0 => -0.9f, 1 => 0.9f, 2 => -0.35f, 3 => 0.45f, _ => 0.05f };

    private static float FlameY(int i) => i switch { 0 => 0.12f, 1 => 0.3f, 2 => 0.5f, 3 => 0.08f, _ => 0.82f };

    private static void DrawStars(GeometryBatch batch, Vector2 foot, float radius, float height, ActorVisualEffectMask effects, float animTime, ulong seed, bool behind)
    {
        if ((effects & ActorVisualEffectMask.Stunned) == 0)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);
        Vector2 head = foot + new Vector2(0f, -height - (2f * px));
        int count = Count(effects, StarQuads, Stars);
        for (int i = 0; i < count; i++)
        {
            float angle = (animTime * 5.5f) + (seed % 17 * 0.37f) + (i * (MathF.Tau / count)) + 0.5f;
            (float sin, float cos) = MathF.SinCos(angle);
            if ((sin < 0f) == behind)
            {
                Star(batch, px, head + new Vector2(cos * MathF.Max(8f, radius * 1.15f), sin * 3.5f));
            }
        }
    }

    private static (int Column, int Row) Cell(Vector2 at, float px) => ((int)MathF.Round(at.X / px), (int)MathF.Round(at.Y / px));

    // 2 x 3 cells, the tip leaning to the other side in the second frame.
    private static void Flame(GeometryBatch batch, float px, Vector2 at, bool leanLeft)
    {
        (int x, int y) = Cell(at, px);
        int tip = leanLeft ? x - 1 : x;
        PixelGround.Block(batch, px, x - 2, y - 2, 4, 2, s_outline);
        PixelGround.Block(batch, px, x - 1, y - 3, 2, 4, s_outline);
        PixelGround.Block(batch, px, tip, y - 4, 1, 1, s_outline);
        PixelGround.Block(batch, px, x - 1, y - 1, 2, 1, s_flameHeart);
        PixelGround.Block(batch, px, x - 1, y - 2, 2, 1, s_flameBody);
        PixelGround.Block(batch, px, tip, y - 3, 1, 1, s_flameTip);
    }

    // A hollow 3 x 3 bubble: four cells around a dark middle.
    private static void Bubble(GeometryBatch batch, float px, Vector2 at)
    {
        (int x, int y) = Cell(at, px);
        PixelGround.Block(batch, px, x - 2, y - 1, 5, 3, s_outline);
        PixelGround.Block(batch, px, x - 1, y - 2, 3, 5, s_outline);
        PixelGround.Block(batch, px, x, y - 1, 1, 1, s_bubble);
        PixelGround.Block(batch, px, x, y + 1, 1, 1, s_bubble);
        PixelGround.Block(batch, px, x - 1, y, 1, 1, s_bubble);
        PixelGround.Block(batch, px, x + 1, y, 1, 1, s_bubble);
    }

    private static void Drop(GeometryBatch batch, float px, Vector2 at)
    {
        (int x, int y) = Cell(at, px);
        PixelGround.Block(batch, px, x - 1, y, 3, 2, s_outline);
        PixelGround.Block(batch, px, x, y - 1, 1, 4, s_outline);
        PixelGround.Block(batch, px, x, y, 1, 2, s_drop);
    }

    // A shard standing on the ground, taller in one frame than the other.
    private static void Crystal(GeometryBatch batch, float px, Vector2 at, bool tall)
    {
        (int x, int y) = Cell(at, px);
        int top = tall ? 4 : 3;
        PixelGround.Block(batch, px, x - 1, y - top - 1, 3, top + 2, s_outline);
        PixelGround.Block(batch, px, x - 2, y - 3, 5, 2, s_outline);
        PixelGround.Block(batch, px, x, y - top, 1, top, s_crystal);
        PixelGround.Block(batch, px, x - 1, y - 3, 3, 2, s_crystal);
    }

    private static void Star(GeometryBatch batch, float px, Vector2 at)
    {
        (int x, int y) = Cell(at, px);
        PixelGround.Block(batch, px, x - 2, y - 1, 5, 3, s_outline);
        PixelGround.Block(batch, px, x - 1, y - 2, 3, 5, s_outline);
        PixelGround.Block(batch, px, x - 1, y, 3, 1, s_star);
        PixelGround.Block(batch, px, x, y - 1, 1, 3, s_star);
    }
}
