// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>The box of the chat on the canvas: where it is, its frame and its scroll bar.</summary>
/// <param name="state">The chat.</param>
/// <param name="log">The rows that decide its height.</param>
internal sealed class ChatBoxView(ChatPanelState state, ChatLogPainter log)
{
    private const float BoxSlide = 8f;

    private static readonly ColorRgba s_inputFill = new(255, 255, 255, 20);
    private static readonly ColorRgba s_idleInputFill = new(255, 255, 255, 12);
    private static readonly ColorRgba s_scrollTrack = new(255, 255, 255, 22);
    private static readonly ColorRgba s_scrollThumb = new(224, 202, 152, 190);

    /// <summary>Gets or sets whether the box comes without sliding.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Gets the box where it comes to rest; rows are hit there.</summary>
    public RectangleF RestingRect(int viewportWidth, int viewportHeight)
    {
        RectangleF full = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        return ChatPanelLayout.GetBoxRect(in full, log.Rows.Count * log.RowHeight);
    }

    /// <summary>Gets the box as drawn and hit now: as tall as its lines, sliding in from below and out again.</summary>
    public RectangleF Rect(int viewportWidth, int viewportHeight)
    {
        RectangleF box = this.RestingRect(viewportWidth, viewportHeight);
        if (this.ReduceMotion)
        {
            return box;
        }

        float open = state.Box.Open;
        float away = state.HasBox ? 1f - UiMotion.EaseOutBack(open) : UiMotion.EaseInCubic(1f - open);
        return new RectangleF(box.X, box.Y + MathF.Round(BoxSlide * away), box.Width, box.Height);
    }

    /// <summary>Draws the plate, the offer buttons of the log and the input's fill.</summary>
    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF panel)
    {
        HudPlate.Draw(spriteBatch, skin, in panel);
        RectangleF rows = ChatPanelLayout.GetLogRect(in panel);
        log.DrawSkin(spriteBatch, skin, in rows);

        RectangleF input = ChatPanelLayout.GetInputRect(in panel);
        if (state.InputLine.IsTyping)
        {
            skin.DrawFill(spriteBatch, in input, s_inputFill);
            skin.DrawFill(spriteBatch, new RectangleF(input.X, input.Bottom - 2f, input.Width, 2f), UiPalette.Ember);
        }
        else
        {
            skin.DrawFill(spriteBatch, in input, ChatLogPainter.Fade(s_idleInputFill, state.Box.Open));
        }
    }

    /// <summary>Draws the lines under the tabs and over the input.</summary>
    public void DrawHairlines(GeometryBatch batch, in RectangleF panel)
    {
        ColorRgba color = ChatLogPainter.Fade(UiPalette.Hairline, state.Box.Open);
        float x = panel.X + ChatPanelLayout.Pad;
        float width = panel.Width - (ChatPanelLayout.Pad * 2f);
        batch.FillRectangle(new RectangleF(x, panel.Y + 4f + ChatPanelLayout.TabHeight + 2f, width, 1f), color);
        batch.FillRectangle(new RectangleF(x, panel.Bottom - ChatPanelLayout.InputHeight - 6f, width, 1f), color);
    }

    /// <summary>Draws the track and thumb, when more rows stand than the log holds.</summary>
    public void DrawScrollbar(GeometryBatch batch, in RectangleF panel)
    {
        RectangleF rows = ChatPanelLayout.GetLogRect(in panel);
        int capacity = Math.Max(0, (int)MathF.Floor(rows.Height / log.RowHeight));
        if (log.Rows.Count <= capacity || capacity <= 0)
        {
            return;
        }

        float act = state.Box.Open;
        RectangleF track = ChatPanelLayout.GetScrollbarTrackRect(in rows);
        batch.FillRectangle(in track, ChatLogPainter.Fade(s_scrollTrack, act));
        float thumbH = MathF.Max(14f, track.Height * ((float)capacity / log.Rows.Count));
        int maxScroll = Math.Max(1, log.Rows.Count - capacity);
        float progress = 1f - ((float)state.View.ScrollRows / maxScroll);
        batch.FillRectangle(new RectangleF(track.X, track.Y + ((track.Height - thumbH) * progress), track.Width, thumbH), ChatLogPainter.Fade(s_scrollThumb, act));
    }
}
