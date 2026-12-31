// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Chat.Input;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>Draws the panel pass by pass: the closed chat's lines and chip, or the box with its tabs, log and input.</summary>
internal sealed class ChatPanelPainter(
    ChatPanelState state,
    ChatBoxView box,
    ChatLogPainter log,
    ChatTabStrip tabs,
    ChatInputBox input,
    ChatQuietLines quiet,
    ChatUnreadChip chip)
{
    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int viewportWidth, int viewportHeight)
    {
        RectangleF full = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        if (full.Width <= 0f || full.Height <= 0f)
        {
            return;
        }

        log.EnsureRows(font, ChatPanelLayout.GetLogRect(in full).Width);
        quiet.Collect(in full);
        if (!state.ShowsBox)
        {
            quiet.DrawSkin(spriteBatch, skin, in full);
            chip.DrawSkin(spriteBatch, skin, font, in full);
            return;
        }

        RectangleF panel = box.Rect(viewportWidth, viewportHeight);
        box.DrawSkin(spriteBatch, skin, in panel);
    }

    public void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, int viewportWidth, int viewportHeight, Vector2? hoverMouse)
    {
        RectangleF full = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        if (full.Width <= 0f || full.Height <= 0f)
        {
            return;
        }

        if (!state.ShowsBox)
        {
            quiet.DrawGeometry(batch, in full);
            return;
        }

        RectangleF panel = box.Rect(viewportWidth, viewportHeight);
        float act = state.Box.Open;
        box.DrawHairlines(batch, in panel);
        tabs.DrawHighlights(batch, in panel, hoverMouse, act);
        box.DrawScrollbar(batch, in panel);
        input.DrawGeometry(batch, art, in panel);
        tabs.DrawBadgePills(batch, in panel, log.Font, act);
    }

    // A tab label too long for the UI font uses the condensed caption font at scale 1.
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, BitmapFont captionFont, int viewportWidth, int viewportHeight, long diamonds)
    {
        RectangleF full = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        if (full.Width <= 0f || full.Height <= 0f)
        {
            return;
        }

        if (!state.ShowsBox)
        {
            quiet.DrawText(spriteBatch, font, in full);
            chip.DrawText(spriteBatch, font, in full);
            return;
        }

        RectangleF panel = box.Rect(viewportWidth, viewportHeight);
        float act = state.Box.Open;
        tabs.DrawText(spriteBatch, font, captionFont, in panel, act);
        RectangleF rows = ChatPanelLayout.GetLogRect(in panel);
        log.DrawText(spriteBatch, font, in rows, act);
        input.DrawText(spriteBatch, font, in panel, diamonds);
    }
}
