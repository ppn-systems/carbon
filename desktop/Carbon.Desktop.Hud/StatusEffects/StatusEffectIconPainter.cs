// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Combat.Statuses.Config;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.StatusEffects;

/// <summary>One icon of the status strip: its backing, art, duration ring, stack count, level numeral and countdown.</summary>
internal sealed class StatusEffectIconPainter
{
    private const float CountdownPlateHeight = 12f;

    internal static readonly ColorRgba DebuffColor = new(220, 80, 70, 255);
    internal static readonly ColorRgba BuffColor = new(110, 200, 120, 255);
    private static readonly ColorRgba s_ring = new(250, 230, 160, 235);
    private static readonly Vector2[] s_ringPoints = BuildRingPoints(28);

    private readonly CachedText[] _countdowns;

    public StatusEffectIconPainter(int capacity) => _countdowns = CachedText.CreateArray(capacity);

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF rect, bool buff) =>
        skin.DrawInset(spriteBatch, rect, UiPalette.WindowFill, buff ? BuffColor : DebuffColor);

    public static void DrawGeometry(GeometryBatch batch, StatusEffectCatalog catalog, IVectorArtLibrary? art, in LocalStatusEffect effect, in RectangleF rect, bool marked)
    {
        Vector2 center = new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
        if (art is not null && catalog.TryGet(effect.EffectId, out StatusEffectDefinition def) &&
            art.TryGetUiIcon(def.Icon, out CompiledItemVectorArt? icon))
        {
            VectorRigRenderer.DrawItemIcon(batch, icon, center, rect.Width - 10f);
        }

        if (effect.IsTimed)
        {
            DrawRing(batch, center, (rect.Width * 0.5f) - 1.5f, effect.RemainingFraction);

            // A dark plate under the countdown keeps it legible over the icon art.
            batch.FillRectangle(new RectangleF(rect.X + 2f, rect.Bottom - CountdownPlateHeight - 2f, rect.Width - 4f, CountdownPlateHeight), UiPalette.BarShade);
        }

        if (marked)
        {
            batch.DrawRectangle(rect, s_ring, 1f);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont captionFont, in LocalStatusEffect effect, string? numeral, in RectangleF rect, int index)
    {
        ColorRgba outline = UiPalette.TextOutline;
        if (effect.Stacks > 1)
        {
            Span<char> stack = stackalloc char[4];
            _ = effect.Stacks.TryFormat(stack, out int written, provider: System.Globalization.CultureInfo.InvariantCulture);
            ReadOnlySpan<char> stackSpan = stack[..written];
            float stackW = captionFont.MeasureString(stackSpan, TextLayoutOptions.Default, 1f).Width;
            spriteBatch.DrawOutlinedString(captionFont, stackSpan, new Vector2(rect.X + rect.Width - stackW - 2f, rect.Y + 1f), UiPalette.TextPrimary, outline, 1, 1f);
        }

        if (numeral is not null)
        {
            // Top left: the stack count keeps the top right and the countdown the bottom left.
            spriteBatch.DrawOutlinedString(captionFont, numeral, new Vector2(rect.X + 2f, rect.Y + 1f), s_ring, outline, 1, 1f);
        }

        if (effect.IsTimed)
        {
            string countdown = DurationTextFormatter.FormatShort(_countdowns[index], effect.RemainingSeconds);
            // The next row (or the toasts) sits right under each icon, so the countdown goes inside it, bottom left.
            float countdownW = captionFont.MeasureString(countdown, TextLayoutOptions.Default, 1f).Width;
            float countdownY = rect.Bottom - CountdownPlateHeight - 2f + MathF.Floor((CountdownPlateHeight - captionFont.LineHeight) * 0.5f);
            spriteBatch.DrawOutlinedString(captionFont, countdown, new Vector2(MathF.Floor(rect.X + ((rect.Width - countdownW) * 0.5f)), countdownY), UiPalette.TextPrimary, outline, 1, 1f);
        }
    }

    private static void DrawRing(GeometryBatch batch, Vector2 center, float radius, float fraction)
    {
        int segments = s_ringPoints.Length - 1;
        int lit = (int)MathF.Ceiling(segments * Math.Clamp(fraction, 0f, 1f));
        for (int s = 0; s < lit; s++)
        {
            // Clockwise from 12 o'clock; the lit arc shrinks as the effect runs out.
            batch.DrawLine(
                center + (s_ringPoints[s] * radius),
                center + (s_ringPoints[s + 1] * radius),
                s_ring,
                2f);
        }
    }

    private static Vector2[] BuildRingPoints(int segments)
    {
        Vector2[] pts = new Vector2[segments + 1];
        for (int s = 0; s <= segments; s++)
        {
            float a = (-MathF.PI * 0.5f) + (s * MathF.Tau / segments);
            pts[s] = new Vector2(MathF.Cos(a), MathF.Sin(a));
        }

        return pts;
    }
}
