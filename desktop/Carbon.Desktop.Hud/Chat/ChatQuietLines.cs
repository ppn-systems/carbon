// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>
/// The chat without its box: the newest wrapped rows that have not faded, each over a strip of night that runs out to the
/// right. <see cref="Collect"/> picks them once a frame; drawing allocates nothing.
/// </summary>
internal sealed class ChatQuietLines
{
    /// <summary>The most rows shown over the world.</summary>
    internal const int MaxRows = 5;

    private const byte StripAlpha = 110;

    private static readonly ColorRgba s_strip = new(11, 15, 24);

    private readonly ChatPanelState _state;
    private readonly ChatLogPainter _log;
    private readonly int[] _rows = new int[MaxRows];
    private readonly float[] _alpha = new float[MaxRows];

    internal ChatQuietLines(ChatPanelState state, ChatLogPainter log)
    {
        _state = state;
        _log = log;
    }

    /// <summary>Gets how many rows stand over the world, after <see cref="Collect"/>.</summary>
    internal int Count { get; private set; }

    /// <summary>Gets the height the shown rows take.</summary>
    internal float Height => this.Count * _log.RowHeight;

    /// <summary>Picks the newest <see cref="MaxRows"/> rows that are still visible, newest first.</summary>
    internal void Collect()
    {
        int count = 0;
        for (int i = _log.Rows.Count - 1; i >= 0 && count < MaxRows; i--)
        {
            float alpha = _state.LineAlpha(_log.Rows[i].Line);
            if (alpha > 0f)
            {
                _rows[count] = i;
                _alpha[count] = alpha;
                count++;
            }
        }

        this.Count = count;
    }

    /// <summary>Gets the rectangle of a shown row, 0 the newest, across the whole panel.</summary>
    internal RectangleF GetRowRect(in RectangleF panel, int shown) =>
        new(panel.X, ChatPanelLayout.GetLinesBottom(in panel) - ((shown + 1) * _log.RowHeight), panel.Width, _log.RowHeight);

    /// <summary>Draws the Accept and Decline plates of shown offers.</summary>
    internal void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF panel)
    {
        RectangleF log = ChatPanelLayout.GetLogRect(in panel);
        for (int k = 0; k < this.Count; k++)
        {
            if (_log.Rows[_rows[k]].IsOfferButtons)
            {
                float y = this.GetRowRect(in panel, k).Y;
                skin.DrawButton(spriteBatch, ChatLogPainter.GetOfferButtonRect(in log, y, accept: true, _log.RowHeight), UiPalette.ConfirmFill, UiPalette.ConfirmBorder);
                skin.DrawButton(spriteBatch, ChatLogPainter.GetOfferButtonRect(in log, y, accept: false, _log.RowHeight), UiPalette.DangerFill, UiPalette.DangerBorder);
            }
        }
    }

    /// <summary>Draws the strip behind each row of words.</summary>
    internal void DrawGeometry(GeometryBatch batch, in RectangleF panel)
    {
        for (int k = 0; k < this.Count; k++)
        {
            if (_log.Rows[_rows[k]].IsOfferButtons)
            {
                continue; // its buttons are under this pass
            }

            RectangleF row = this.GetRowRect(in panel, k);
            ColorRgba left = s_strip with { A = (byte)(StripAlpha * _alpha[k]) };
            ColorRgba right = s_strip with { A = 0 };
            Vector2 topLeft = new(row.X, row.Y);
            Vector2 topRight = new(row.Right, row.Y);
            Vector2 bottomLeft = new(row.X, row.Bottom);
            Vector2 bottomRight = new(row.Right, row.Bottom);
            batch.FillTriangle(topLeft, topRight, bottomRight, left, right, right);
            batch.FillTriangle(topLeft, bottomRight, bottomLeft, left, right, left);
        }
    }

    /// <summary>Draws the rows.</summary>
    internal void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF panel)
    {
        RectangleF log = ChatPanelLayout.GetLogRect(in panel);
        for (int k = 0; k < this.Count; k++)
        {
            ChatRow row = _log.Rows[_rows[k]];
            float y = this.GetRowRect(in panel, k).Y;
            if (row.IsOfferButtons)
            {
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("chat.offer.accept"), ChatLogPainter.GetOfferButtonRect(in log, y, accept: true, _log.RowHeight), UiPalette.TextPrimary, UiPalette.TextOutline, ChatLogPainter.OfferScale);
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("chat.offer.decline"), ChatLogPainter.GetOfferButtonRect(in log, y, accept: false, _log.RowHeight), UiPalette.TextPrimary, UiPalette.TextOutline, ChatLogPainter.OfferScale);
                continue;
            }

            _log.DrawRow(spriteBatch, font, in row, new Vector2(log.X, y), _alpha[k]);
        }
    }
}
