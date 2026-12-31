// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Chat.Messages;

/// <summary>
/// The chat log (ADR-058): the wrapped rows of the tab on screen, where they sit and how they are drawn and hit. Rows are
/// rebuilt only when the log, tab, width, font, language or known villages change, so a steady frame draws without allocating.
/// </summary>
internal sealed class ChatLogPainter
{
    private const float OfferScale = 0.8f;
    private const float OfferButtonWidth = 76f;
    private const float OfferButtonGap = 6f;

    private readonly ChatPanelState _state;
    private readonly List<ChatRow> _rows = new(256);
    private readonly List<(int Start, int Length)> _wrap = new(8);
    private readonly ChatTextMeasure _measure;
    private BitmapFont? _measureFont;
    private long _builtVersion = -1;
    private ChatTab _builtTab;
    private float _builtWidth;
    private BitmapFont? _builtFont;
    private int _builtRevision = -1;
    private ILocalizer? _builtLocalizer;
    private (ulong, int, int) _builtVillages;
    private float _rowHeight = 14f;

    internal ChatLogPainter(ChatPanelState state)
    {
        _state = state;
        _measure = this.Measure;
    }

    /// <summary>Gets or sets the villages notices may name; the rows are built again when the hero learns of another.</summary>
    internal KnownVillages? Villages { get; set; }

    /// <summary>Gets the drawn rows.</summary>
    internal IReadOnlyList<ChatRow> Rows => _rows;

    /// <summary>Gets the font the rows were last measured with.</summary>
    internal BitmapFont? Font => _measureFont;

    /// <summary>Gets the height of one row.</summary>
    internal float RowHeight => _rowHeight;

    /// <summary>Rebuilds the wrapped rows when the log, tab, width, font or language changed.</summary>
    /// <param name="font">The font the log is drawn with.</param>
    /// <param name="width">Log width.</param>
    internal void EnsureRows(BitmapFont font, float width)
    {
        ArgumentNullException.ThrowIfNull(font);
        _measureFont = font;
        _rowHeight = MathF.Ceiling(font.LineHeight * ChatPanelWidget.TextScale) + 1f;
        this.EnsureRows(_measure, width, font);
    }

    /// <summary>Rebuilds the wrapped rows with an explicit measure (tests).</summary>
    internal void EnsureRows(ChatTextMeasure measure, float width, object? fontKey = null)
    {
        ArgumentNullException.ThrowIfNull(measure);
        ChatLog log = _state.Log;
        bool onlyNewLines = _builtTab == _state.View.Tab && Math.Abs(_builtWidth - width) < 0.01f && _builtRevision == _state.Offers.Revision &&
            ReferenceEquals(_builtFont, fontKey) && ReferenceEquals(_builtLocalizer, GameText.Current);
        (ulong, int, int) villages = this.Villages?.Revision ?? default;
        if (onlyNewLines && _builtVersion == log.Version && _builtVillages == villages)
        {
            return;
        }

        // The lines that arrived since the rows were last built. A full log drops its oldest for each, so the number of
        // rows says nothing about them.
        long firstNew = log.Count - Math.Min(log.Count, log.Version - _builtVersion);
        int newRows = 0;
        _rows.Clear();
        for (int i = 0; i < log.Count; i++)
        {
            int rowsBefore = _rows.Count;
            ChatLine line = log[i];
            if (!ChatTabs.Shows(_state.View.Tab, line))
            {
                continue;
            }

            string display = ChatLineFormatter.Format(line, out int nameStart, out int nameLength, this.Villages);
            ColorRgba color = ChatLineFormatter.ColorOf(line);
            _wrap.Clear();
            _ = ChatTextWrapper.Wrap(display, width, measure, _wrap);
            for (int r = 0; r < _wrap.Count; r++)
            {
                (int start, int length) = _wrap[r];
                _rows.Add(new ChatRow(line, display, start, length, nameStart, nameLength, IsOfferButtons: false, color));
            }

            if (line.HasOpenOffer)
            {
                _rows.Add(new ChatRow(line, display, 0, 0, -1, 0, IsOfferButtons: true, color));
            }

            if (i >= firstNew)
            {
                newRows += _rows.Count - rowsBefore;
            }
        }

        // Keep the view still while the player reads older lines.
        if (onlyNewLines && _state.View.ScrollRows > 0)
        {
            _state.View.Scroll(newRows);
        }

        _builtVillages = villages;
        _builtVersion = log.Version;
        _builtTab = _state.View.Tab;
        _builtWidth = width;
        _builtFont = fontKey as BitmapFont;
        _builtRevision = _state.Offers.Revision;
        _builtLocalizer = GameText.Current;
    }

    /// <summary>Draws the Accept and Decline plates of the visible offer rows.</summary>
    internal void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF log)
    {
        int first = this.FirstVisibleRow(in log, out int visible);
        for (int j = 0; j < visible; j++)
        {
            if (_rows[first + j].IsOfferButtons)
            {
                this.DrawOfferPlates(spriteBatch, skin, in log, RowY(in log, visible, j, _rowHeight));
            }
        }
    }

    /// <summary>Draws the plates of an offer's two buttons on the row at <paramref name="rowY"/>.</summary>
    internal void DrawOfferPlates(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF log, float rowY)
    {
        skin.DrawButton(spriteBatch, GetOfferButtonRect(in log, rowY, accept: true, _rowHeight), UiPalette.ConfirmFill, UiPalette.ConfirmBorder);
        skin.DrawButton(spriteBatch, GetOfferButtonRect(in log, rowY, accept: false, _rowHeight), UiPalette.DangerFill, UiPalette.DangerBorder);
    }

    /// <summary>Draws the labels of an offer's two buttons on the row at <paramref name="rowY"/>.</summary>
    internal void DrawOfferLabels(SpriteBatch spriteBatch, BitmapFont font, in RectangleF log, float rowY)
    {
        UiText.DrawCenteredText(spriteBatch, font, GameText.Get("chat.offer.accept"), GetOfferButtonRect(in log, rowY, accept: true, _rowHeight), UiPalette.TextPrimary, UiPalette.TextOutline, OfferScale);
        UiText.DrawCenteredText(spriteBatch, font, GameText.Get("chat.offer.decline"), GetOfferButtonRect(in log, rowY, accept: false, _rowHeight), UiPalette.TextPrimary, UiPalette.TextOutline, OfferScale);
    }

    /// <summary>Draws the visible rows and the labels of their offer buttons.</summary>
    internal void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF log, float alpha)
    {
        int first = this.FirstVisibleRow(in log, out int visible);
        for (int j = 0; j < visible; j++)
        {
            ChatRow row = _rows[first + j];
            float y = RowY(in log, visible, j, _rowHeight);
            if (row.IsOfferButtons)
            {
                this.DrawOfferLabels(spriteBatch, font, in log, y);
                continue;
            }

            this.DrawRow(spriteBatch, font, in row, new Vector2(log.X, y), alpha);
        }
    }

    /// <summary>Gets the offer button rectangle of a row at <paramref name="rowY"/>.</summary>
    internal static RectangleF GetOfferButtonRect(in RectangleF log, float rowY, bool accept, float rowHeight = 14f) =>
        new(log.X + 4f + (accept ? 0f : OfferButtonWidth + OfferButtonGap), rowY, OfferButtonWidth, MathF.Max(12f, rowHeight));

    internal static float RowY(in RectangleF log, int visible, int j, float rowHeight) => log.Bottom - ((visible - j) * rowHeight);

    internal static ColorRgba Fade(ColorRgba c, float alpha) => new(c.R, c.G, c.B, (byte)Math.Clamp(c.A * alpha, 0f, 255f));

    internal float Measure(ReadOnlySpan<char> text) =>
        _measureFont is null ? text.Length * 7f : _measureFont.MeasureString(text, TextLayoutOptions.Default, ChatPanelWidget.TextScale).Width;

    internal int FirstVisibleRow(in RectangleF log, out int visible)
    {
        int capacity = Math.Max(0, (int)MathF.Floor(log.Height / _rowHeight));
        int maxScroll = Math.Max(0, _rows.Count - capacity);
        _state.View.Limit(maxScroll);
        int end = _rows.Count - _state.View.ScrollRows;
        visible = Math.Min(capacity, end);
        return end - visible;
    }

    internal bool TryHitRow(in RectangleF log, Vector2 mouse, out int rowIndex, out float rowY)
    {
        rowIndex = -1;
        rowY = 0f;
        if (!log.Contains(mouse))
        {
            return false;
        }

        int first = this.FirstVisibleRow(in log, out int visible);
        for (int j = 0; j < visible; j++)
        {
            float y = RowY(in log, visible, j, _rowHeight);
            if (mouse.Y >= y && mouse.Y < y + _rowHeight)
            {
                rowIndex = first + j;
                rowY = y;
                return true;
            }
        }

        return false;
    }

    internal bool HitName(in ChatRow row, in RectangleF log, float mouseX)
    {
        int nameFrom = Math.Max(row.NameStart, row.Start);
        int nameTo = Math.Min(row.NameStart + row.NameLength, row.Start + row.Length);
        float x0 = log.X + this.Measure(row.Display.AsSpan(row.Start, nameFrom - row.Start));
        float x1 = x0 + this.Measure(row.Display.AsSpan(nameFrom, nameTo - nameFrom));
        return mouseX >= x0 && mouseX <= x1;
    }

    internal void DrawRow(SpriteBatch spriteBatch, BitmapFont font, in ChatRow row, Vector2 position, float alpha)
    {
        ColorRgba color = Fade(row.Color, alpha);
        ColorRgba outline = Fade(UiPalette.TextOutline, alpha);
        ReadOnlySpan<char> slice = row.Display.AsSpan(row.Start, row.Length);
        if (!row.HasName)
        {
            spriteBatch.DrawOutlinedString(font, slice, position, color, outline, ChatPanelWidget.TextScale);
            return;
        }

        int nameFrom = Math.Max(row.NameStart, row.Start) - row.Start;
        int nameTo = Math.Min(row.NameStart + row.NameLength, row.Start + row.Length) - row.Start;
        ReadOnlySpan<char> before = slice[..nameFrom];
        ReadOnlySpan<char> name = slice[nameFrom..nameTo];
        ReadOnlySpan<char> after = slice[nameTo..];
        float x = position.X;
        spriteBatch.DrawOutlinedString(font, before, new Vector2(x, position.Y), color, outline, ChatPanelWidget.TextScale);
        x += this.Measure(before);
        spriteBatch.DrawOutlinedString(font, name, new Vector2(x, position.Y), Fade(ChatLineFormatter.NameColor, alpha), outline, ChatPanelWidget.TextScale);
        x += this.Measure(name);
        spriteBatch.DrawOutlinedString(font, after, new Vector2(x, position.Y), color, outline, ChatPanelWidget.TextScale);
    }
}
