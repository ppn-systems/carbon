// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Activities.Quests.Presentation;

/// <summary>Draws the quest list and the line above it.</summary>
internal sealed class QuestLogPainter
{
    private const float MarkColumn = 20f;

    private readonly CachedLabel<(int Done, int Total, int Version)> _count = new();

    /// <summary>The row backs, the tick of a finished quest, the mark of the current one and the scroll bar.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, QuestLog log, int completed, in RectangleF panel, Vector2? mouse)
    {
        UiRowList rows = log.Rows(QuestWindowLayout.List(in panel));
        for (int i = log.Range.First; i < log.Range.First + rows.Drawn; i++)
        {
            QuestLogEntry entry = log.Entries[i];
            if (entry.IsCaption || !rows.TryGetRect(i, out RectangleF row))
            {
                continue;
            }

            UiRow.Draw(spriteBatch, skin, in row, mouse is { } point && row.Contains(point), entry.Quest == log.Chosen);
            Vector2 mark = new(row.X + 12f, row.Y + (row.Height * 0.5f));
            if (entry.Quest < completed)
            {
                UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Tick, mark, UiPalette.SuccessText);
            }
            else
            {
                UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.ArrowRight, mark, UiPalette.Ember);
            }
        }

        RectangleF track = QuestWindowLayout.ScrollTrack(in panel);
        log.ScrollBar.Draw(spriteBatch, skin, in track, log.Range, mouse);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, QuestLog log, int completed, int total, in RectangleF panel)
    {
        ColorRgba outline = UiPalette.TextOutline;
        RectangleF caption = QuestWindowLayout.ListCaption(in panel);
        string count = _count.Get(
            (completed, total, GameText.Current.Version),
            static k => GameText.Format("quest.list_count", new TextArg("done", k.Done), new TextArg("total", k.Total)));
        float width = font.MeasureString(count, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
        spriteBatch.DrawOutlinedString(font, count, new Vector2(caption.Right - width, caption.Y + 3f), UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, GameText.Get("quest.list_title"), new Vector2(caption.X, caption.Y + 3f), caption.Width - width - UiMetrics.Space2,
            UiPalette.TextWarm, outline, UiMetrics.CaptionScale);

        UiRowList rows = log.Rows(QuestWindowLayout.List(in panel));
        for (int i = log.Range.First; i < log.Range.First + rows.Drawn; i++)
        {
            if (!rows.TryGetRect(i, out RectangleF row))
            {
                continue;
            }

            QuestLogEntry entry = log.Entries[i];
            string text = GameText.Get(entry.TextKey);
            if (entry.IsCaption)
            {
                UiText.DrawTruncatedOutlinedString(
                    spriteBatch, font, text, new Vector2(row.X, row.Bottom - (font.LineHeight * UiMetrics.CaptionScale) - 2f), row.Width,
                    UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
                continue;
            }

            UiText.DrawTruncatedOutlinedString(
                spriteBatch, font, text, new Vector2(row.X + MarkColumn + 4f, row.Y + ((row.Height - (font.LineHeight * UiMetrics.BodyScale)) * 0.5f)),
                row.Width - MarkColumn - 8f, entry.Quest == log.Chosen ? UiPalette.TextPrimary : UiPalette.TextMuted, outline, UiMetrics.BodyScale);
        }
    }
}
