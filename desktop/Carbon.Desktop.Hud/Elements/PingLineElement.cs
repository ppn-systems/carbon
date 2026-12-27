// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Diagnostics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The ping at the top of the screen, faint, while the player wants it; the player's own world has none.</summary>
internal sealed class PingLineElement(HudSurface surface) : HudElementView
{
    // It stays over the game all the time, so the world shows through.
    private const float Opacity = 0.65f;

    private readonly PingChip _chip = new();

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (this.TryGet(in f, out PingReading reading, out RectangleF rect))
        {
            PingChip.DrawSkin(spriteBatch, f.Skin, in rect, in reading, Opacity);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (this.TryGet(in f, out PingReading reading, out RectangleF rect))
        {
            _chip.DrawText(spriteBatch, f.Fonts.Caption, in rect, in reading, Opacity);
        }
    }

    /// <summary>Gets whether the line shows over <paramref name="world"/>.</summary>
    public bool ShowsOver(IWorldReadModel world) => this.Shows(surface.PinnedPing ?? world.Ping);

    private bool Shows(in PingReading reading) =>
        surface.Settings.Display.ShowPing && !surface.State.IsSingleplayer && reading.State != PingState.None;

    private bool TryGet(in HudFrame f, out PingReading reading, out RectangleF rect)
    {
        reading = surface.PinnedPing ?? f.World.Ping;
        rect = PingLinePlace.Rect(f.ViewportWidth);
        return this.Shows(in reading);
    }
}
