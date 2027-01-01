// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Connection;
using Carbon.App.Hud.Banners;
using Carbon.App.Hud.Common.Toasts;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Elements.Notices;

/// <summary>The server link banner at the top centre while reconnecting, offline or signed out.</summary>
internal sealed class ConnectionBannerElement(HudSurface surface, IConnectionStatus connection) : ElementView
{
    private readonly ConnectionBannerWidget _widget = new();

    internal override bool IsShown => _widget.IsVisible;

    public SessionLinkState State => _widget.State;

    public TopCard CardOf(BitmapFont font, int viewportWidth) => _widget.CardOf(font, viewportWidth);

    internal override void Step(in ElementStep step) => _widget.Update(surface.State.LinkPreview ?? connection.LinkState, step.FrameDt);

    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame f)
    {
        _widget.Top = surface.TopStack.Connection;
        _widget.DrawSkin(spriteBatch, f.Skin, f.Font, f.ViewportWidth);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f) => _widget.DrawText(spriteBatch, f.Font, f.ViewportWidth);
}
