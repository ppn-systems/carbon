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
    internal const float HintRowHeight = 18f;
    internal const float MaxHeight = (MaxVisibleRows * RowHeight) + SyntaxHeight + 4f;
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

    /// <summary>Gets how many rows the lines above the list take: one for each form.</summary>
    internal static int HintRows(IReadOnlyList<CommandHintPart> hint)
    {
        int rows = hint.Count > 0 ? 1 : 0;
        for (int i = 1; i < hint.Count; i++)
        {
            rows += hint[i].StartsRow ? 1 : 0;
        }

        // One suggestion always keeps its row below the forms.
        return Math.Min(rows, (int)((MaxHeight - RowHeight - 4f - SyntaxHeight) / HintRowHeight) + 1);
    }

    /// <summary>Gets how many suggestions fit below <paramref name="hintRows"/> forms.</summary>
    internal static int SuggestionRows(int hintRows) =>
        Math.Min(MaxVisibleRows, (int)((MaxHeight - 4f - HintHeight(hintRows)) / RowHeight));

    /// <summary>Computes the popup bounds positioned directly above the chat input box.</summary>
    internal static RectangleF GetPopupRect(in RectangleF panel, int visibleSuggestionCount, int hintRows)
    {
        RectangleF input = ChatPanelLayout.GetInputRect(in panel);
        int rows = Math.Min(SuggestionRows(hintRows), Math.Max(0, visibleSuggestionCount));
        float totalHeight = (rows * RowHeight) + HintHeight(hintRows) + 4f;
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
        int hintRows = HintRows(hint);
        if (suggestions.Count == 0 && hintRows == 0)
        {
            return -1;
        }

        int visible = Math.Min(SuggestionRows(hintRows), Math.Max(0, suggestions.Count - scrollOffset));
        RectangleF popup = GetPopupRect(in panel, visible, hintRows);
        if (!popup.Contains(mouse))
        {
            return -1;
        }

        float rowsTop = popup.Y + 2f + HintHeight(hintRows);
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
        int hintRows = HintRows(hint);
        bool hasSyntax = hintRows > 0;
        if (suggestions.Count == 0 && !hasSyntax)
        {
            return;
        }

        int visible = Math.Min(SuggestionRows(hintRows), Math.Max(0, suggestions.Count - scrollOffset));
        RectangleF popup = GetPopupRect(in panel, visible, hintRows);

        geometry.Begin(screenProj);
        geometry.FillRectangle(in popup, s_backdrop);
        geometry.DrawRectangle(in popup, s_border, 1f);

        float yCursor = popup.Y + 2f;
        if (hasSyntax)
        {
            RectangleF syntaxBar = new(popup.X + 1f, yCursor, popup.Width - 2f, HintHeight(hintRows));
            geometry.FillRectangle(in syntaxBar, s_syntaxFill);
            if (visible > 0)
            {
                geometry.FillRectangle(new RectangleF(popup.X + 2f, syntaxBar.Bottom - 1f, popup.Width - 4f, 1f), s_syntaxDivider);
            }

            yCursor += HintHeight(hintRows);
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
            DrawHint(spriteBatch, font, hint, at, maxSyntaxW, hintRows, scratch);
            textYCursor += HintHeight(hintRows);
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

    private static float HintHeight(int rows) => rows > 0 ? SyntaxHeight + ((rows - 1) * HintRowHeight) : 0f;

    // A form that is wider than the popup is cut at its own end; the forms after it are drawn all the same.
    private static void DrawHint(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IReadOnlyList<CommandHintPart> hint,
        Vector2 at,
        float maxWidth,
        int rows,
        Span<char> scratch)
    {
        float used = 0f;
        int row = 0;
        bool isCut = false;
        for (int i = 0; i < hint.Count; i++)
        {
            CommandHintPart part = hint[i];
            if (part.StartsRow && i > 0)
            {
                if (++row >= rows)
                {
                    return;
                }

                used = 0f;
                isCut = false;
            }

            if (isCut)
            {
                continue;
            }

            float width = font.MeasureString(part.Text, TextLayoutOptions.Default, NativeScale).Width;
            isCut = used + width > maxWidth;
            ReadOnlySpan<char> shown = isCut
                ? NineSliceUiSkin.TruncateToWidth(font, part.Text.AsSpan(), maxWidth - used, scratch, out _, NativeScale)
                : part.Text;
            spriteBatch.DrawString(
                font,
                shown,
                new Vector2(at.X + MathF.Floor(used), at.Y + (row * HintRowHeight)),
                part.IsAccent ? UiPalette.BorderActive : s_hintText,
                NativeScale);
            used += width;
        }
    }
}
