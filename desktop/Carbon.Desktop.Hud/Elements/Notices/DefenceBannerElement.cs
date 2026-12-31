// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Banners;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Notices;

/// <summary>Top-centre display of a base defence battle and its result (ADR-096).</summary>
internal sealed class DefenceBannerElement(HudSurface surface, IWorldTerrainView terrain) : HudElementView, ITopBanner
{
    private readonly DefenceBannerWidget _widget = new();

    public float GetVisibleBottom()
    {
        _widget.Top = surface.TopStack.Defence;
        return _widget.GetVisibleBottom(terrain.Defence.View);
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        _widget.Top = surface.TopStack.Defence;
        _widget.DrawSkin(spriteBatch, f.Skin, terrain.Defence.View, f.ViewportWidth);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawText(spriteBatch, f.Font, terrain.Defence.View, f.ViewportWidth);
}
