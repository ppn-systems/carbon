// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>
/// Renders and hit-tests the Brigadier-style slash command autocomplete popup and syntax hint bar (ADR-065).
/// Uses native <c>1.0f</c> scaling on <c>hudFonts.Caption</c> so glyphs stay crisp without fractional scaling blur.
/// </summary>
internal static class ChatAutocompleteOverlay
{
    internal const int MaxVisibleRows = 7;
    internal const float RowHeight = 20f;
    internal const float SyntaxHeight = 22f;
    private const float PadX = 8f;
    private const float NativeScale = 1f;

    private static readonly ColorRgba s_backdrop = new(13, 17, 25, 250);
    private static readonly ColorRgba s_border = new(82, 98, 126, 255);
    private static readonly ColorRgba s_syntaxFill = new(21, 27, 39, 255);
    private static readonly ColorRgba s_syntaxDivider = new(56, 68, 92, 220);
    private static readonly ColorRgba s_selectedFill = new(46, 64, 96, 245);
    private static readonly ColorRgba s_hoverFill = new(34, 46, 70, 220);
    private static readonly ColorRgba s_selectedText = new(255, 224, 128, 255);
    private static readonly ColorRgba s_hintText = new(148, 168, 198, 255);

    /// <summary>Computes the popup bounds positioned directly above the chat input box.</summary>
    internal static RectangleF GetPopupRect(in RectangleF panel, int visibleSuggestionCount, bool hasSyntaxHint)
    {
        RectangleF input = ChatPanelLayout.GetInputRect(in panel);
        int rows = Math.Min(MaxVisibleRows, Math.Max(0, visibleSuggestionCount));
        float totalHeight = (rows * RowHeight) + (hasSyntaxHint ? SyntaxHeight : 0f) + 4f;
        float width = MathF.Floor(MathF.Max(260f, input.Width));
        float x = MathF.Floor(input.X);
        float y = MathF.Floor(MathF.Max(4f, input.Y - totalHeight - 3f));
        return new RectangleF(x, y, width, MathF.Floor(totalHeight));
    }

    /// <summary>
    /// Hit-tests <paramref name="mouse"/> against visible suggestion rows: returns the suggestion index when a row was
    /// clicked, <c>-2</c> if another spot inside the popup was clicked, or <c>-1</c> if outside.
    /// </summary>
    internal static int HitTest(
        in RectangleF panel,
        IReadOnlyList<CommandHintPart> hint,
        IReadOnlyList<CommandSuggestion> suggestions,
        int scrollOffset,
        Vector2 mouse)
    {
        bool hasSyntax = hint.Count > 0;
        if (suggestions.Count == 0 && !hasSyntax)
        {
            return -1;
        }

        int visible = Math.Min(MaxVisibleRows, Math.Max(0, suggestions.Count - scrollOffset));
        RectangleF popup = GetPopupRect(in panel, visible, hasSyntax);
        if (!popup.Contains(mouse))
        {
            return -1;
        }

        float rowsTop = popup.Y + 2f + (hasSyntax ? SyntaxHeight : 0f);
        if (mouse.Y >= rowsTop && visible > 0)
        {
            int row = (int)MathF.Floor((mouse.Y - rowsTop) / RowHeight);
            if ((uint)row < (uint)visible)
            {
                return scrollOffset + row;
            }
        }

        return -2;
    }

    /// <summary>Draws the syntax hint strip and suggestion list in top overlay order.</summary>
    internal static void Draw(
        SpriteBatch spriteBatch,
        GeometryBatch geometry,
        BitmapFont font,
        in Matrix4x4 screenProj,
        in RectangleF panel,
        IReadOnlyList<CommandHintPart> hint,
        IReadOnlyList<CommandSuggestion> suggestions,
        int selectedIndex,
        int scrollOffset,
        Vector2? hoverMouse)
    {
        bool hasSyntax = hint.Count > 0;
        if (suggestions.Count == 0 && !hasSyntax)
        {
            return;
        }

        int visible = Math.Min(MaxVisibleRows, Math.Max(0, suggestions.Count - scrollOffset));
        RectangleF popup = GetPopupRect(in panel, visible, hasSyntax);

        geometry.Begin(screenProj);
        geometry.FillRectangle(in popup, s_backdrop);
        geometry.DrawRectangle(in popup, s_border, 1f);

        float yCursor = popup.Y + 2f;
        if (hasSyntax)
        {
            RectangleF syntaxBar = new(popup.X + 1f, yCursor, popup.Width - 2f, SyntaxHeight);
            geometry.FillRectangle(in syntaxBar, s_syntaxFill);
            if (visible > 0)
            {
                geometry.FillRectangle(new RectangleF(popup.X + 2f, syntaxBar.Bottom - 1f, popup.Width - 4f, 1f), s_syntaxDivider);
            }

            yCursor += SyntaxHeight;
        }

        int hoveredIdx = hoverMouse is Vector2 m
            ? HitTest(in panel, hint, suggestions, scrollOffset, m)
            : -1;

        for (int r = 0; r < visible; r++)
        {
            int idx = scrollOffset + r;
            RectangleF rowRect = new(popup.X + 2f, yCursor + (r * RowHeight), popup.Width - 4f, RowHeight);
            if (idx == selectedIndex)
            {
                geometry.FillRectangle(in rowRect, s_selectedFill);
                geometry.FillRectangle(new RectangleF(rowRect.X, rowRect.Y, 2f, rowRect.Height), UiPalette.BorderActive);
            }
            else if (idx == hoveredIdx)
            {
                geometry.FillRectangle(in rowRect, s_hoverFill);
            }
        }

        geometry.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        Span<char> scratch = stackalloc char[160];
        float textYOffset = MathF.Floor((RowHeight - font.LineHeight) * 0.5f);
        float textYCursor = popup.Y + 2f;
        if (hasSyntax)
        {
            float syntaxYOffset = MathF.Floor((SyntaxHeight - font.LineHeight) * 0.5f);
            float maxSyntaxW = MathF.Max(0f, popup.Width - (PadX * 2f));
            Vector2 at = new(MathF.Floor(popup.X + PadX), MathF.Floor(textYCursor + syntaxYOffset));
            DrawHint(spriteBatch, font, hint, at, maxSyntaxW, scratch);
            textYCursor += SyntaxHeight;
        }

        for (int r = 0; r < visible; r++)
        {
            int idx = scrollOffset + r;
            CommandSuggestion item = suggestions[idx];
            ColorRgba color = idx == selectedIndex ? s_selectedText : UiPalette.TextPrimary;
            float rowY = MathF.Floor(textYCursor + (r * RowHeight) + textYOffset);
            float labelX = MathF.Floor(popup.X + PadX);
            spriteBatch.DrawString(
                font,
                item.DisplayText.AsSpan(),
                new Vector2(labelX, rowY),
                color,
                NativeScale);

            if (!string.IsNullOrEmpty(item.Hint))
            {
                float labelW = font.MeasureString(item.DisplayText, TextLayoutOptions.Default, NativeScale).Width;
                float hintX = MathF.Floor(labelX + labelW + 10f);
                float maxHintW = popup.Right - hintX - PadX;
                if (maxHintW >= 24f)
                {
                    ReadOnlySpan<char> shownHint = NineSliceUiSkin.TruncateToWidth(font, item.Hint.AsSpan(), maxHintW, scratch, out _, NativeScale);
                    spriteBatch.DrawString(
                        font,
                        shownHint,
                        new Vector2(hintX, rowY),
                        s_hintText,
                        NativeScale);
                }
            }
        }

        spriteBatch.End();
    }

    private static void DrawHint(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IReadOnlyList<CommandHintPart> hint,
        Vector2 at,
        float maxWidth,
        Span<char> scratch)
    {
        float used = 0f;
        for (int i = 0; i < hint.Count; i++)
        {
            CommandHintPart part = hint[i];
            float width = font.MeasureString(part.Text, TextLayoutOptions.Default, NativeScale).Width;
            bool fits = used + width <= maxWidth;
            ReadOnlySpan<char> shown = fits
                ? part.Text
                : NineSliceUiSkin.TruncateToWidth(font, part.Text.AsSpan(), maxWidth - used, scratch, out _, NativeScale);
            spriteBatch.DrawString(
                font,
                shown,
                new Vector2(at.X + MathF.Floor(used), at.Y),
                part.IsAccent ? UiPalette.BorderActive : s_hintText,
                NativeScale);
            if (!fits)
            {
                return;
            }

            used += width;
        }
    }
}
