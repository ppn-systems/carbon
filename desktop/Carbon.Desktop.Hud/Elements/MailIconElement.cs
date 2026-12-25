// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Mail;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The envelope beside the clock while unopened letters wait (ADR-110).</summary>
internal sealed class MailIconElement(HudSurface surface, HudColumn column) : HudElementView
{
    private readonly MailIconWidget _widget = new();

    internal override HudElement Element => HudElement.Mail;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (surface.State.MailUnread > 0)
        {
            MailIconWidget.DrawSkin(spriteBatch, f.Skin, HudColumnLayout.GetClockRect(f.ViewportWidth, surface.Settings.Display.ShowMinimap, column.ClockInset));
        }
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (surface.State.MailUnread > 0)
        {
            MailIconWidget.DrawGeometry(f.Geometry, HudColumnLayout.GetClockRect(f.ViewportWidth, surface.Settings.Display.ShowMinimap, column.ClockInset));
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (surface.State.MailUnread > 0)
        {
            _widget.DrawText(spriteBatch, f.Font, HudColumnLayout.GetClockRect(f.ViewportWidth, surface.Settings.Display.ShowMinimap, column.ClockInset), surface.State.MailUnread);
        }
    }
}
