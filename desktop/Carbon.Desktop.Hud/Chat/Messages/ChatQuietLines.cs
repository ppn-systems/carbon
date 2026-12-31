// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Chat.Messages;

/// <summary>
/// The chat without its box: the newest wrapped rows that have not faded, each over a strip of night that runs out to the
/// right. A row stands at its distance from the newest one, as in the box, so nothing moves when the box comes; a faded
/// row leaves a gap. <see cref="Collect"/> picks them once a frame; drawing allocates nothing.
/// </summary>
internal sealed class ChatQuietLines
{
    /// <summary>How far back from the newest row a line still shows; an open offer shows as far back as the box reaches.</summary>
    internal const int MaxRows = 5;

    private const int MaxShown = 16;
    private const byte StripAlpha = 110;

    private static readonly ColorRgba s_strip = new(11, 15, 24);

    private readonly ChatPanelState _state;
    private readonly ChatLogPainter _log;
    private readonly int[] _distances = new int[MaxShown];
    private readonly float[] _alpha = new float[MaxShown];

    internal ChatQuietLines(ChatPanelState state, ChatLogPainter log)
    {
        _state = state;
        _log = log;
    }

    /// <summary>Gets how many rows stand over the world, after <see cref="Collect"/>.</summary>
    internal int Count { get; private set; }

    /// <summary>Gets the height from the foot of the newest row to the top of the highest one shown.</summary>
    internal float Height => this.Count == 0 ? 0f : (_distances[this.Count - 1] + 1) * _log.RowHeight;

    /// <summary>Gets how many rows back from the newest the shown row <paramref name="shown"/> stands, 0 for the newest.</summary>
    internal int DistanceOf(int shown) => _distances[shown];

    /// <summary>Picks the rows that are still visible, newest first.</summary>
    /// <param name="panel">The panel at its largest; no row stands higher than its box would hold.</param>
    internal void Collect(in RectangleF panel)
    {
        int reach = Math.Min(_log.Rows.Count, (int)MathF.Floor(MathF.Max(0f, panel.Height - ChatPanelLayout.ChromeHeight) / _log.RowHeight));
        int count = 0;
        for (int distance = 0; distance < reach && count < MaxShown; distance++)
        {
            ChatRow row = _log.Rows[_log.Rows.Count - 1 - distance];
            float alpha = _state.Box.LineAlpha(row.Line);
            if (alpha > 0f && (distance < MaxRows || row.Line.HasOpenOffer))
            {
                _distances[count] = distance;
                _alpha[count] = alpha;
                count++;
            }
        }

        this.Count = count;
    }

    private ChatRow RowAt(int shown) => _log.Rows[_log.Rows.Count - 1 - _distances[shown]];

    /// <summary>Gets the rectangle of a shown row, 0 the newest, across the whole panel.</summary>
    internal RectangleF GetRowRect(in RectangleF panel, int shown) =>
        new(panel.X, ChatPanelLayout.GetLinesBottom(in panel) - ((_distances[shown] + 1) * _log.RowHeight), panel.Width, _log.RowHeight);

    /// <summary>Draws the Accept and Decline plates of shown offers.</summary>
    internal void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF panel)
    {
        RectangleF log = ChatPanelLayout.GetLogRect(in panel);
        for (int k = 0; k < this.Count; k++)
        {
            if (this.RowAt(k).IsOfferButtons)
            {
                _log.DrawOfferPlates(spriteBatch, skin, in log, this.GetRowRect(in panel, k).Y);
            }
        }
    }

    /// <summary>Draws the strip behind each row of words.</summary>
    internal void DrawGeometry(GeometryBatch batch, in RectangleF panel)
    {
        for (int k = 0; k < this.Count; k++)
        {
            if (this.RowAt(k).IsOfferButtons)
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
            ChatRow row = this.RowAt(k);
            float y = this.GetRowRect(in panel, k).Y;
            if (row.IsOfferButtons)
            {
                _log.DrawOfferLabels(spriteBatch, font, in log, y);
                continue;
            }

            _log.DrawRow(spriteBatch, font, in row, new Vector2(log.X, y), _alpha[k]);
        }
    }
}
