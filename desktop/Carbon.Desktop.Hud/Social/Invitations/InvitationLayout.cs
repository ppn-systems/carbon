// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Invitations;

/// <summary>Every rectangle of one card at one place above the minimap.</summary>
internal static class InvitationLayout
{
    public const float Height = 44f;

    private const float ButtonSize = 28f;
    private const float ButtonGap = 4f;
    private const float GlyphSize = 24f;

    /// <summary>How far one card pushes the column down.</summary>
    public const float Step = Height + HudColumnLayout.Gap;

    /// <summary>Gets the card at place <paramref name="index"/>, counted from the top.</summary>
    public static RectangleF Card(int viewportWidth, int index) => new(
        viewportWidth - HudColumnLayout.EdgeMargin - HudColumnLayout.ColumnWidth,
        HudColumnLayout.TopMargin + (index * Step),
        HudColumnLayout.ColumnWidth,
        Height);

    public static RectangleF Glyph(in RectangleF card) =>
        new(card.X + UiMetrics.Space2, card.Y + ((card.Height - GlyphSize) * 0.5f), GlyphSize, GlyphSize);

    /// <summary>Gets the decline or take-back button at the right end.</summary>
    public static RectangleF Dismiss(in RectangleF card) =>
        new(card.Right - UiMetrics.Space2 - ButtonSize, card.Y + ((card.Height - ButtonSize) * 0.5f), ButtonSize, ButtonSize);

    /// <summary>Gets the accept button, left of <see cref="Dismiss"/>; an own invitation has none.</summary>
    public static RectangleF Accept(in RectangleF card)
    {
        RectangleF dismiss = Dismiss(in card);
        return new RectangleF(dismiss.X - ButtonGap - ButtonSize, dismiss.Y, ButtonSize, ButtonSize);
    }

    /// <summary>Gets the name's box; an own card has room for one button more.</summary>
    public static RectangleF Name(in RectangleF card, bool isOwn)
    {
        float left = Glyph(in card).Right + UiMetrics.Space2;
        float right = (isOwn ? Dismiss(in card) : Accept(in card)).X - UiMetrics.Space1;
        return new RectangleF(left, card.Y + 6f, right - left, 18f);
    }
}
