// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Diagnostics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The ping beside the minimap, while the player wants it; the player's own world has none.</summary>
internal sealed class PingLineElement(HudSurface surface, HudColumn column) : HudElementView
{
    private readonly PingChip _chip = new();

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (this.TryGet(in f, out PingReading reading, out RectangleF rect))
        {
            PingChip.DrawSkin(spriteBatch, f.Skin, in rect, in reading);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (this.TryGet(in f, out PingReading reading, out RectangleF rect))
        {
            _chip.DrawText(spriteBatch, f.Fonts.Caption, in rect, in reading);
        }
    }

    private bool TryGet(in HudFrame f, out PingReading reading, out RectangleF rect)
    {
        reading = surface.PinnedPing ?? f.World.Ping;
        rect = PingLinePlace.Rect(f.ViewportWidth, surface.Settings.Display.ShowMinimap, column.Inset);
        return surface.Settings.Display.ShowPing && !surface.State.IsSingleplayer && reading.State != PingState.None;
    }
}
