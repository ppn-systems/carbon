// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Enhancement;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// How forge enhancement outcomes look: the outcome colours, the stacked chance bar, chance labels and the outcome
/// caption. Extracted from <see cref="ForgeAnvilModalWidget"/> (audit round 2, SRP); output is unchanged.
/// </summary>
internal static class ForgeOutcomeStyle
{
    internal static readonly ColorRgba Success = new(16, 185, 129, 240);
    internal static readonly ColorRgba NoChange = new(148, 163, 184, 240);
    internal static readonly ColorRgba Downgrade = new(249, 115, 22, 240);
    internal static readonly ColorRgba Destroy = new(225, 29, 72, 240);

    /// <summary>Draws the four outcome chances of the attempt's odds as one stacked bar (success, no change, downgrade, destroy).</summary>
    internal static void DrawOutcomeBar(GeometryBatch batch, RectangleF bar, in (int Success, int NoChange, int Downgrade, int Destroy) odds)
    {
        batch.FillRectangle(bar, new ColorRgba(12, 18, 34, 240));
        float x = bar.X;
        x = FillSegment(batch, bar, x, odds.Success, Success);
        x = FillSegment(batch, bar, x, odds.NoChange, NoChange);
        x = FillSegment(batch, bar, x, odds.Downgrade, Downgrade);
        _ = FillSegment(batch, bar, x, odds.Destroy, Destroy);
        batch.DrawRectangle(bar, new ColorRgba(100, 116, 139, 220), 1f);
    }

    internal static float FillSegment(GeometryBatch batch, RectangleF bar, float x, int permille, ColorRgba color)
    {
        float w = bar.Width * permille / EnhancementTable.WeightTotal;
        if (w > 0f)
        {
            batch.FillRectangle(new RectangleF(x, bar.Y, w, bar.Height), color);
        }

        return x + w;
    }

    internal static ColorRgba OutcomeTextColor(EnhancementOutcome outcome) => outcome switch
    {
        EnhancementOutcome.Success => Success,
        EnhancementOutcome.Downgrade => Downgrade,
        EnhancementOutcome.Destroyed => Destroy,
        EnhancementOutcome.NoChange or EnhancementOutcome.None => UiPalette.TextMuted,
        _ => UiPalette.TextMuted,
    };

    private static readonly CachedText s_outcomeText = new();

    internal static void DrawChance(SpriteBatch spriteBatch, BitmapFont font, string label, int permille, Vector2 pos, ColorRgba color)
    {
        Span<char> buf = stackalloc char[64];
        int posIdx = 0;
        if (label.Length <= buf.Length - 12)
        {
            label.AsSpan().CopyTo(buf);
            posIdx = label.Length;
        }

        buf[posIdx++] = ' ';
        if ((permille / 10).TryFormat(buf[posIdx..], out int wholeLen, provider: System.Globalization.CultureInfo.InvariantCulture))
        {
            posIdx += wholeLen;
        }

        buf[posIdx++] = '.';
        if ((permille % 10).TryFormat(buf[posIdx..], out int fracLen, provider: System.Globalization.CultureInfo.InvariantCulture))
        {
            posIdx += fracLen;
        }

        buf[posIdx++] = '%';
        spriteBatch.DrawOutlinedString(
            font,
            buf[..posIdx],
            pos,
            permille > 0 ? color : UiPalette.TextMuted,
            UiPalette.TextOutline,
            1,
            1f);
    }

    internal static string DescribeOutcome(EnhancementOutcome outcome, byte newLevel) => outcome switch
    {
        EnhancementOutcome.Success => s_outcomeText.Format("forge.outcome.success", new TextArg("level", newLevel)),
        EnhancementOutcome.NoChange => GameText.Get("forge.outcome.no_change"),
        EnhancementOutcome.Downgrade => s_outcomeText.Format("forge.outcome.downgrade", new TextArg("level", newLevel)),
        EnhancementOutcome.Destroyed => GameText.Get("forge.outcome.destroyed"),
        EnhancementOutcome.None => string.Empty,
        _ => string.Empty,
    };
}
