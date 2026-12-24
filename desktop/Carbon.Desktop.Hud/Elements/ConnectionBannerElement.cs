// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Banners;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The server link banner at the top centre while reconnecting, offline or signed out.</summary>
internal sealed class ConnectionBannerElement(HudSurface surface) : HudElementView
{
    private readonly ConnectionBannerWidget _widget = new();

    internal override HudElement Element => HudElement.ConnectionBanner;

    internal override bool IsShown => _widget.IsVisible;

    public SessionLinkState State => _widget.State;

    public TopCard CardOf(BitmapFont font, int viewportWidth) => _widget.CardOf(font, viewportWidth);

    internal override void Step(in HudStep step) => _widget.Update(surface.State.LinkPreview ?? step.World.LinkState, step.FrameDt);

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        _widget.Top = surface.TopStack.Connection;
        _widget.DrawSkin(spriteBatch, f.Skin, f.Font, f.ViewportWidth);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawText(spriteBatch, f.Font, f.ViewportWidth);
}
