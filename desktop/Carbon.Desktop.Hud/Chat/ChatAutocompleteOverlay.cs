// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Ui.UiSkin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>
/// Renders and hit-tests the Brigadier-style slash command autocomplete popup and syntax hint bar (ADR-065).
/// </summary>
internal static class ChatAutocompleteOverlay
{
    internal const int MaxVisibleRows = 7;
    internal const float RowHeight = 18f;
    internal const float SyntaxHeight = 18f;
    private const float PadX = 6f;
    private const float TextScale = UiMetrics.CaptionScale;

    private static readonly ColorRgba s_backdrop = new(14, 18, 26, 232);
    private static readonly ColorRgba s_syntaxFill = new(24, 30, 44, 240);
    private static readonly ColorRgba s_selectedFill = new(56, 78, 114, 230);
    private static readonly ColorRgba s_hoverFill = new(42, 56, 82, 200);
    private static readonly ColorRgba s_selectedText = new(255, 224, 128, 255);
    private static readonly ColorRgba s_syntaxText = new(156, 178, 214, 255);

    /// <summary>Computes the popup bounds positioned directly above the chat input box.</summary>
    internal static RectangleF GetPopupRect(in RectangleF panel, int visibleSuggestionCount, bool hasSyntaxHint)
    {
        RectangleF input = ChatPanelLayout.GetInputRect(in panel);
        int rows = Math.Min(MaxVisibleRows, Math.Max(0, visibleSuggestionCount));
        float totalHeight = (rows * RowHeight) + (hasSyntaxHint ? SyntaxHeight : 0f) + 4f;
        float width = MathF.Max(220f, input.Width);
        return new RectangleF(input.X, MathF.Max(4f, input.Y - totalHeight - 3f), width, totalHeight);
    }

    /// <summary>
    /// Hit-tests <paramref name="mouse"/> against visible suggestion rows: returns the suggestion index when a row was
    /// clicked, <c>-2</c> if another spot inside the popup was clicked, or <c>-1</c> if outside.
    /// </summary>
    internal static int HitTest(
        in RectangleF panel,
        string syntaxHint,
        IReadOnlyList<CommandSuggestion> suggestions,
        int scrollOffset,
        Vector2 mouse)
    {
        bool hasSyntax = !string.IsNullOrEmpty(syntaxHint);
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
        string syntaxHint,
        IReadOnlyList<CommandSuggestion> suggestions,
        int selectedIndex,
        int scrollOffset,
        Vector2? hoverMouse)
    {
        bool hasSyntax = !string.IsNullOrEmpty(syntaxHint);
        if (suggestions.Count == 0 && !hasSyntax)
        {
            return;
        }

        int visible = Math.Min(MaxVisibleRows, Math.Max(0, suggestions.Count - scrollOffset));
        RectangleF popup = GetPopupRect(in panel, visible, hasSyntax);

        geometry.Begin(screenProj);
        geometry.FillRectangle(in popup, s_backdrop);
        geometry.DrawRectangle(in popup, UiPalette.BorderOuter, 1f);

        float yCursor = popup.Y + 2f;
        if (hasSyntax)
        {
            RectangleF syntaxBar = new(popup.X + 1f, yCursor, popup.Width - 2f, SyntaxHeight);
            geometry.FillRectangle(in syntaxBar, s_syntaxFill);
            yCursor += SyntaxHeight;
        }

        int hoveredIdx = hoverMouse is Vector2 m
            ? HitTest(in panel, syntaxHint, suggestions, scrollOffset, m)
            : -1;

        for (int r = 0; r < visible; r++)
        {
            int idx = scrollOffset + r;
            RectangleF rowRect = new(popup.X + 2f, yCursor + (r * RowHeight), popup.Width - 4f, RowHeight);
            if (idx == selectedIndex)
            {
                geometry.FillRectangle(in rowRect, s_selectedFill);
            }
            else if (idx == hoveredIdx)
            {
                geometry.FillRectangle(in rowRect, s_hoverFill);
            }
        }

        geometry.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        float textYOffset = MathF.Floor((RowHeight - (font.LineHeight * TextScale)) * 0.5f);
        float textYCursor = popup.Y + 2f;
        if (hasSyntax)
        {
            spriteBatch.DrawOutlinedString(
                font,
                syntaxHint,
                new Vector2(popup.X + PadX, textYCursor + textYOffset),
                s_syntaxText,
                UiPalette.TextOutline,
                1,
                TextScale);
            textYCursor += SyntaxHeight;
        }

        for (int r = 0; r < visible; r++)
        {
            int idx = scrollOffset + r;
            CommandSuggestion item = suggestions[idx];
            ColorRgba color = idx == selectedIndex ? s_selectedText : UiPalette.TextPrimary;
            float rowY = textYCursor + (r * RowHeight) + textYOffset;
            spriteBatch.DrawOutlinedString(
                font,
                item.DisplayText,
                new Vector2(popup.X + PadX, rowY),
                color,
                UiPalette.TextOutline,
                1,
                TextScale);

            if (!string.IsNullOrEmpty(item.Hint))
            {
                float labelW = font.MeasureString(item.DisplayText, TextLayoutOptions.Default, TextScale).Width;
                float hintX = popup.X + PadX + labelW + 10f;
                if (hintX + 40f < popup.Right)
                {
                    spriteBatch.DrawOutlinedString(
                        font,
                        item.Hint,
                        new Vector2(hintX, rowY),
                        s_syntaxText,
                        UiPalette.TextOutline,
                        1,
                        TextScale * 0.9f);
                }
            }
        }

        spriteBatch.End();
    }
}
