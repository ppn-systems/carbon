// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// What stands around a page of the settings window: over a world the window frame, its cross and title, on a menu screen
/// the heading; and the Done button under the rows.
/// </summary>
internal static class SettingsChrome
{
    public static void DrawSkin(SettingsPageView page, in SettingsSkinPass pass, RectangleF panel)
    {
        if (page.Context.InWorld)
        {
            RectangleF close = UiWindowFrame.CloseRect(in panel);
            UiWindowFrame.Draw(pass.SpriteBatch, pass.Skin, in panel, UiButton.Resolve(in close, pass.Mouse, pointerDown: false));
            pass.Skin.Requests.Flat = true;
        }

        page.DrawSkin(in pass, panel.X, panel.Y);
        if (page.HasDone)
        {
            RectangleF done = Done(page, panel);
            UiButton.Draw(pass.SpriteBatch, pass.Skin, in done, page.DoneKind, UiButton.Resolve(in done, pass.Mouse, pointerDown: false));
        }

        pass.Skin.Requests.Flat = false;
    }

    public static void DrawGeometry(SettingsPageView page, in SettingsGeometryPass pass, RectangleF panel)
    {
        if (page.Context.InWorld)
        {
            UiWindowFrame.DrawCloseGlyph(pass.Geometry, panel);
        }

        page.DrawGeometry(in pass, panel.X, panel.Y);
    }

    public static void DrawText(SettingsPageView page, SpriteBatch spriteBatch, BitmapFont font, RectangleF panel, bool showTitle)
    {
        ColorRgba black = UiPalette.TextOutline;
        if (showTitle)
        {
            string heading = GameText.Get(page.HeadingKey);
            if (page.Context.InWorld)
            {
                UiWindowFrame.DrawTitle(spriteBatch, font, heading, panel.X + 16f, panel.Y, panel.Width - 64f);
            }
            else
            {
                RectangleF band = new(panel.X + 10f, panel.Y + 6f, panel.Width - 20f, 32f);
                UiText.DrawCenteredText(spriteBatch, font, heading, in band, UiPalette.TextWarm, black, page.TitleScale);
            }
        }

        page.DrawText(spriteBatch, font, panel.X, panel.Y);
        if (page.HasDone)
        {
            UiText.DrawCenteredText(
                spriteBatch, font, GameText.Get("settings.done"), Done(page, panel), UiPalette.TextPrimary, black, 1f);
        }
    }

    private static RectangleF Done(SettingsPageView page, RectangleF panel) =>
        GetDoneButtonRect(panel.X, panel.Y, panel.Width, page.Id, page.Context.IsOwnWorld);
}
