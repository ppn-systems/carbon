// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Social.Mail;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements.Trackers;

/// <summary>The envelope beside the clock while unopened letters wait (ADR-110).</summary>
internal sealed class MailIconElement(HudSurface surface, RightColumn column) : ElementView
{
    private readonly MailIconWidget _widget = new();

    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame f)
    {
        if (surface.State.MailUnread > 0)
        {
            MailIconWidget.DrawSkin(spriteBatch, f.Skin, RightColumnLayout.GetClockRect(f.ViewportWidth, surface.Settings.Display.ShowMinimap, column.ClockInset));
        }
    }

    internal override void DrawGeometry(in ElementFrame f)
    {
        if (surface.State.MailUnread > 0)
        {
            MailIconWidget.DrawGeometry(f.Geometry, RightColumnLayout.GetClockRect(f.ViewportWidth, surface.Settings.Display.ShowMinimap, column.ClockInset));
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f)
    {
        if (surface.State.MailUnread > 0)
        {
            _widget.DrawText(spriteBatch, f.Font, RightColumnLayout.GetClockRect(f.ViewportWidth, surface.Settings.Display.ShowMinimap, column.ClockInset), surface.State.MailUnread);
        }
    }
}
