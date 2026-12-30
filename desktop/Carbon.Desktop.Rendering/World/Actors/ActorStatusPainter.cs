// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Draws the status effects an actor shows as small pixel glyphs with a dark outline and two frames: flames, bubbles,
/// drops, ice crystals at the feet, stars circling above the head, a broken blade beside the shoulder and a dark band before
/// the eyes. Only that band, which is what blindness is, touches the face. Each shape differs in black alone, and a figure
/// never takes more than <see cref="MaxQuads"/> quads however many effects it carries. A sign that is growing or leaving shows fewer of its glyphs, and as buds while it is under half
/// (<see cref="SignLevels"/>).
/// </summary>
internal static class ActorStatusPainter
{
    /// <summary>Quads one figure's glyphs may take, shared by the effects it shows.</summary>
    public const int MaxQuads = 72;

    /// <summary>The effects that have a glyph; any other draws none.</summary>
    public static readonly ActorVisualEffectMask Glyphs = SignLevels.Whole((ActorVisualEffectMask)ushort.MaxValue).Shown;

    private const float FrameSeconds = 0.1f;

    // What the effects with several glyphs divide between them; each still shows one however many there are.
    private const int SharedQuads = 45;

    private const int FlameQuads = 9;
    private const int BubbleQuads = 9;
    private const int BloodQuads = 3;
    private const int CrystalQuads = 4;
    private const int StarQuads = 4;
    private const float BudLevel = 0.5f;

    private const int Flames = 5;
    private const int Bubbles = 3;
    private const int Drops = 3;
    private const int Crystals = 3;
    private const int Stars = 3;

    /// <summary>The stars on the far side of the head; drawn before the figure so it covers them.</summary>
    public static void DrawBehind(GeometryBatch batch, Vector2 foot, float radius, float height, in SignLevels signs, float animTime, ulong seed) =>
        DrawStars(batch, foot, radius, height, in signs, animTime, seed, behind: true);

    /// <summary>Every glyph in front of the figure. <paramref name="animTime"/> of 0 holds them still.</summary>
    public static void Draw(GeometryBatch batch, Vector2 foot, float radius, float height, in SignLevels signs, float animTime, ulong seed)
    {
        ActorVisualEffectMask effects = signs.Shown;
        if (effects == 0)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);
        float phase = seed % 17 * 0.37f;
        int frame = (int)(animTime / FrameSeconds) & 1;

        if (signs.Frost > 0f)
        {
            int count = Count(effects, CrystalQuads, Crystals);
            for (int i = 0; i < Standing(count, signs.Frost); i++)
            {
                float side = count == 1 ? -1f : i - ((count - 1) * 0.5f);
                Vector2 at = foot + new Vector2(side * radius * 1.05f, i == 1 && count > 2 ? 2.5f * px : -px);
                if (signs.Frost < BudLevel)
                {
                    StatusGlyphs.Bud(batch, px, at, StatusGlyphs.CrystalInk);
                }
                else
                {
                    StatusGlyphs.Crystal(batch, px, at, ((frame + i) & 1) == 0);
                }
            }
        }

        for (int i = 0; signs.Burning > 0f && i < Standing(Count(effects, FlameQuads, Flames), signs.Burning); i++)
        {
            // Flames stand at five places clear of the face - low at the sides, on both shoulders and on the head - and rise a
            // few pixels before starting again.
            float rise = ((animTime * 1.6f) + phase + (i * 0.37f)) % 1f;
            Vector2 at = foot + new Vector2(FlameX(i) * radius, -(height * FlameY(i)) - (rise * 4f * px));
            if (signs.Burning < BudLevel)
            {
                StatusGlyphs.Bud(batch, px, at, StatusGlyphs.FlameBody);
            }
            else
            {
                StatusGlyphs.Flame(batch, px, at, ((frame + i) & 1) == 0);
            }
        }

        for (int i = 0; signs.Poisoned > 0f && i < Standing(Count(effects, BubbleQuads, Bubbles), signs.Poisoned); i++)
        {
            float rise = ((animTime * 0.8f) + phase + (i * 0.33f)) % 1f;
            // Both lanes rise beside the head, never before it.
            float side = (i & 1) == 0 ? -1f : 1f;
            float x = side * ((radius * (i == 2 ? 1.75f : 1.6f)) + (frame * px));
            Vector2 at = foot + new Vector2(x, -(height * 0.35f) - (rise * height * 0.75f));
            if (signs.Poisoned < BudLevel)
            {
                StatusGlyphs.Bud(batch, px, at, StatusGlyphs.BubbleInk);
            }
            else
            {
                StatusGlyphs.Bubble(batch, px, at);
            }
        }

        for (int i = 0; signs.Bleeding > 0f && i < Standing(Count(effects, BloodQuads, Drops), signs.Bleeding); i++)
        {
            float fall = ((animTime * 1.3f) + phase + 0.5f + (i * 0.33f)) % 1f;
            float x = (i - 1) * radius * 0.75f;
            Vector2 at = foot + new Vector2(x, -(height * 0.55f) + (fall * height * 0.5f));
            if (signs.Bleeding < BudLevel)
            {
                StatusGlyphs.Bud(batch, px, at, StatusEffectTints.Bleed);
            }
            else
            {
                StatusGlyphs.Drop(batch, px, at);
            }
        }

        DrawStars(batch, foot, radius, height, in signs, animTime, seed, behind: false);

        // Weakness and blindness are one glyph each, whatever else the figure carries.
        if (signs.Weakened > 0f)
        {
            Vector2 at = foot + new Vector2(radius * 1.5f, -(height * 0.55f));
            if (signs.Weakened < BudLevel)
            {
                StatusGlyphs.Bud(batch, px, at, StatusGlyphs.Hilt);
            }
            else
            {
                StatusGlyphs.BrokenBlade(batch, px, at);
            }
        }

        if (signs.Blinded > 0f)
        {
            Vector2 at = foot + new Vector2(0f, -(height * 0.78f));
            if (signs.Blinded < BudLevel)
            {
                StatusGlyphs.Bud(batch, px, at, StatusGlyphs.Smoke);
            }
            else
            {
                StatusGlyphs.Blindfold(batch, px, at, frame);
            }
        }
    }

    // How many of a sign's glyphs stand at this level: at least one while anything shows.
    private static int Standing(int count, float level) => (int)MathF.Ceiling(count * MathF.Min(1f, level));

    // What one effect may draw when the others on the figure take their share of the quads.
    private static int Count(ActorVisualEffectMask effects, int cost, int most)
    {
        int shown = System.Numerics.BitOperations.PopCount((uint)(effects & Glyphs));
        return Math.Clamp(SharedQuads / Math.Max(1, shown) / cost, 1, most);
    }

    private static float FlameX(int i) => i switch { 0 => -1f, 1 => 1f, 2 => -1.5f, 3 => 1.5f, _ => 0.05f };

    private static float FlameY(int i) => i switch { 0 => 0.12f, 1 => 0.22f, 2 => 0.5f, 3 => 0.5f, _ => 1.08f };

    private static void DrawStars(GeometryBatch batch, Vector2 foot, float radius, float height, in SignLevels signs, float animTime, ulong seed, bool behind)
    {
        if (signs.Stunned <= 0f)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);
        Vector2 head = foot + new Vector2(0f, -height - (4f * px));
        int count = Count(signs.Shown, StarQuads, Stars);
        for (int i = 0; i < Standing(count, signs.Stunned); i++)
        {
            float angle = (animTime * 5.5f) + (seed % 17 * 0.37f) + (i * (MathF.Tau / count)) + 0.5f;
            (float sin, float cos) = MathF.SinCos(angle);
            if ((sin < 0f) != behind)
            {
                continue;
            }

            Vector2 at = head + new Vector2(cos * MathF.Max(8f, radius * 1.15f), sin * 3.5f);
            if (signs.Stunned < BudLevel)
            {
                StatusGlyphs.Bud(batch, px, at, StatusGlyphs.StarInk);
            }
            else
            {
                StatusGlyphs.Star(batch, px, at);
            }
        }
    }
}
