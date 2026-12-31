// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.ArtPixels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Status.StatusEffects;

/// <summary>
/// One icon of the status strip. A buff is square with a green foot and an up chevron; a debuff has its top corners cut,
/// a red top and a down chevron, so the two differ by shape as well as colour. The time gone is a clockwise veil over the
/// icon, and the seconds are written only under <see cref="CountdownBelowSeconds"/>.
/// </summary>
internal sealed class StatusEffectIconPainter
{
    internal const float CountdownBelowSeconds = 10f;
    internal const float CornerCut = 7f;
    private const float EdgeHeight = 2f;
    private const float ArtInset = 10f;
    private const int MaxOutline = 6;

    internal static readonly ColorRgba DebuffColor = HudCardColors.Bad;
    internal static readonly ColorRgba BuffColor = HudCardColors.Good;
    private static readonly ColorRgba s_body = new(38, 46, 66, 245);
    private static readonly ColorRgba s_veil = new(3, 5, 10, 165);
    private static readonly ColorRgba s_sweepEdge = new(236, 240, 245, 120);
    private static readonly ColorRgba s_marked = new(236, 240, 245, 170);
    private static readonly ColorRgba s_numeral = HudCardColors.Brass;

    private readonly CachedText[] _countdowns;

    public StatusEffectIconPainter(int capacity) => _countdowns = CachedText.CreateArray(capacity);

    /// <summary>Returns whether an effect's seconds are written on its icon.</summary>
    internal static bool ShowsCountdown(in LocalStatusEffect effect) => effect.IsTimed && effect.RemainingSeconds < CountdownBelowSeconds;

    /// <summary>Writes the icon's outline, clockwise from the top edge, and returns its point count.</summary>
    internal static int Outline(in RectangleF rect, bool buff, Span<Vector2> points)
    {
        if (buff)
        {
            points[0] = new Vector2(rect.Right, rect.Y);
            points[1] = new Vector2(rect.Right, rect.Bottom);
            points[2] = new Vector2(rect.X, rect.Bottom);
            points[3] = new Vector2(rect.X, rect.Y);
            return 4;
        }

        points[0] = new Vector2(rect.Right - CornerCut, rect.Y);
        points[1] = new Vector2(rect.Right, rect.Y + CornerCut);
        points[2] = new Vector2(rect.Right, rect.Bottom);
        points[3] = new Vector2(rect.X, rect.Bottom);
        points[4] = new Vector2(rect.X, rect.Y + CornerCut);
        points[5] = new Vector2(rect.X + CornerCut, rect.Y);
        return 6;
    }

    /// <summary>
    /// Writes the veil's edge: the top centre, the outline's corners passed, and the point where the hand of
    /// <paramref name="covered"/> (0 to 1, clockwise from 12 o'clock) leaves the icon. Returns the point count.
    /// </summary>
    internal static int Sweep(in RectangleF rect, bool buff, float covered, Span<Vector2> points)
    {
        if (covered <= 0f)
        {
            return 0;
        }

        Span<Vector2> outline = stackalloc Vector2[MaxOutline];
        int corners = Outline(in rect, buff, outline);
        Vector2 centre = rect.Center;
        float end = MathF.Min(1f, covered) * MathF.Tau;
        Vector2 hand = new(MathF.Sin(end), -MathF.Cos(end));
        int count = 0;
        points[count++] = new Vector2(centre.X, rect.Y);
        Vector2 previous = points[0];
        float previousAngle = 0f;
        for (int i = 0; i <= corners; i++)
        {
            Vector2 next = i < corners ? outline[i] : points[0];
            float angle = i < corners ? ClockAngle(next - centre) : MathF.Tau;
            if (end <= angle && end >= previousAngle)
            {
                // Where the hand crosses this side of the outline.
                Vector2 side = next - previous;
                float along = Cross(previous - centre, side) / Cross(hand, side);
                points[count++] = centre + (hand * along);
                return count;
            }

            points[count++] = next;
            previous = next;
            previousAngle = angle;
        }

        return count;
    }

    private static float ClockAngle(Vector2 offset)
    {
        float angle = MathF.Atan2(offset.X, -offset.Y);
        return angle < 0f ? angle + MathF.Tau : angle;
    }

    private static float Cross(Vector2 a, Vector2 b) => (a.X * b.Y) - (a.Y * b.X);

    public static void DrawGeometry(GeometryBatch batch, StatusEffectCatalog catalog, IVectorArtLibrary? art, in LocalStatusEffect effect, in RectangleF rect, bool marked)
    {
        bool known = catalog.TryGet(effect.EffectId, out StatusEffectDefinition def);
        bool buff = known && def.Category == StatusCategory.Buff;
        Span<Vector2> outline = stackalloc Vector2[MaxOutline];
        int corners = Outline(in rect, buff, outline);
        batch.FillConvexPolygon(outline[..corners], s_body);
        // What lies over the icon (the sweep, the edge, the chevron) is on its layer, or the icon would cover it.
        using ArtPixelScope scope = InterfaceArt.Scope(batch);
        Vector2 center = rect.Center;
        if (art is not null && known && art.TryGetUiIcon(def.Icon, out CompiledItemVectorArt? icon))
        {
            InterfaceArt.Icon(batch, icon, center, rect.Width - ArtInset);
        }

        if (effect.IsTimed)
        {
            Span<Vector2> sweep = stackalloc Vector2[MaxOutline + 3];
            int count = Sweep(in rect, buff, 1f - effect.RemainingFraction, sweep);
            for (int i = 1; i < count; i++)
            {
                batch.FillTriangle(center, sweep[i - 1], sweep[i], s_veil);
            }

            if (count > 1)
            {
                batch.DrawLine(center, sweep[count - 1], s_sweepEdge, 1f);
            }
        }

        if (marked)
        {
            for (int i = 0; i < corners; i++)
            {
                batch.DrawLine(outline[i], outline[(i + 1) % corners], s_marked, 1f);
            }
        }

        // The meaning, over the veil: the coloured edge and the chevron in the bottom right.
        Vector2 tip = new(rect.Right - 6f, buff ? rect.Bottom - 10f : rect.Bottom - 4f);
        float wing = buff ? 4f : -4f;
        ColorRgba color = buff ? BuffColor : DebuffColor;
        batch.FillRectangle(
            buff
                ? new RectangleF(rect.X, rect.Bottom - EdgeHeight, rect.Width, EdgeHeight)
                : new RectangleF(rect.X + CornerCut, rect.Y, rect.Width - (CornerCut * 2f), EdgeHeight),
            color);
        batch.DrawLine(tip + new Vector2(-4f, wing), tip, color, 2f);
        batch.DrawLine(tip, tip + new Vector2(4f, wing), color, 2f);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont captionFont, in LocalStatusEffect effect, string? numeral, in RectangleF rect, int index)
    {
        ColorRgba outline = UiPalette.TextOutline;
        if (effect.Stacks > 1)
        {
            Span<char> stack = stackalloc char[NumberText.MaxLength];
            int written = GameText.Numbers.Quantity(effect.Stacks, stack);
            ReadOnlySpan<char> stackSpan = stack[..written];
            float stackW = captionFont.MeasureString(stackSpan, TextLayoutOptions.Default, 1f).Width;
            spriteBatch.DrawOutlinedString(captionFont, stackSpan, new Vector2(MathF.Floor(rect.Right - stackW - 2f), rect.Y + 1f), UiPalette.TextPrimary, outline, 1f);
        }

        if (numeral is not null)
        {
            // Top left: the stack count keeps the top right and the countdown the middle.
            spriteBatch.DrawOutlinedString(captionFont, numeral, new Vector2(rect.X + 2f, rect.Y + 2f), s_numeral, outline, 1f);
        }

        if (ShowsCountdown(in effect))
        {
            string countdown = DurationTextFormatter.FormatShort(_countdowns[index], effect.RemainingSeconds);
            float countdownW = captionFont.MeasureString(countdown, TextLayoutOptions.Default, 1f).Width;
            Vector2 at = new(rect.X + ((rect.Width - countdownW) * 0.5f), rect.Y + ((rect.Height - captionFont.LineHeight) * 0.5f));
            spriteBatch.DrawOutlinedString(captionFont, countdown, new Vector2(MathF.Floor(at.X), MathF.Floor(at.Y)), UiPalette.TextPrimary, outline, 1f);
        }
    }
}
