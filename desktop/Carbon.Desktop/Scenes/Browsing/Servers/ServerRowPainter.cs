// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Menu.Joining;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Menu.Server;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Menu.Widgets.Emblems;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Browsing.Servers;

/// <summary>
/// What a server's row shows over the shared row: its picture, the signal bars, the name and what it answered. Each
/// showing slot keeps its own built line.
/// </summary>
internal sealed class ServerRowPainter(int slots)
{
    private readonly CachedText[] _statusLines = CachedText.CreateArray(slots);

    public static void DrawGeometry(GeometryBatch geometry, in RectangleF b, ServerStatus status, bool selected)
    {
        RectangleF thumb = new(b.X + 8f, b.Y + 8f, 44f, 44f);
        geometry.FillRectangle(in thumb, UiPalette.SlotFill);
        geometry.DrawRectangle(in thumb, selected ? UiPalette.BorderActive : UiPalette.BorderOuter, 1.5f);
        Vector2 icon = new(thumb.X + (thumb.Width * 0.5f), thumb.Y + (thumb.Height * 0.5f));
        if (selected)
        {
            MenuIcons.DrawCheck(geometry, icon, UiPalette.BorderActive);
        }
        else
        {
            MenuIcons.DrawField(geometry, MenuFieldIcon.Globe, icon, MenuPalette.Icon);
        }

        MenuEmblems.DrawSignal(geometry, b, status);
    }

    public void DrawTexts(
        SpriteBatch spriteBatch, BitmapFont font, int slot, GameServer server, ServerStatus status, in RectangleF b, bool selected)
    {
        ColorRgba black = UiPalette.TextOutline;
        float textW = b.Width - 68f - 64f;
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, ServerNameWording.Of(server), new Vector2(b.X + 64f, b.Y + 10f), textW, selected ? UiPalette.TextWarm : UiPalette.TextPrimary, black, 1f);

        string line = status.QualityKey is { } qualityKey
            ? _statusLines[slot].Format("login.server_status.line", new TextArg("status", GameText.Get(status.StatusKey)), new TextArg("quality", GameText.Get(qualityKey)))
            : GameText.Get(status.StatusKey);
        ColorRgba color = status.Health switch
        {
            ServerHealth.Online => MenuPalette.SuccessText,
            ServerHealth.Unreachable => MenuPalette.ErrorText,
            ServerHealth.Checking => UiPalette.TextMuted,
            _ => UiPalette.TextMuted,
        };
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, line, new Vector2(b.X + 64f, b.Y + 32f), textW, color, black, 1f);
    }
}
