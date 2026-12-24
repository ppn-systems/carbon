// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Banners;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Top-centre banner showing active server resource-pack download progress (ADR-071).</summary>
internal sealed class ModAssetSyncBannerElement(HudSurface surface) : HudElementView
{
    private readonly ModAssetSyncBannerWidget _widget = new();

    internal override HudElement Element => HudElement.ModAssetSyncBanner;

    internal override bool IsShown => _widget.IsVisible;

    public TopCard CardOf(BitmapFont font, int viewportWidth) => _widget.CardOf(font, viewportWidth);

    internal override void Step(in HudStep step) => _widget.Update(surface.State.ModSyncPreview ?? step.World.ModAssetSyncProgress, step.FrameDt);

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        _widget.Top = surface.TopStack.ModSync;
        _widget.DrawSkin(spriteBatch, f.Skin, f.Font, f.ViewportWidth);
    }

    internal override void DrawGeometry(in HudFrame f) => _widget.DrawGeometry(f.Geometry, f.Font, f.ViewportWidth);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawText(spriteBatch, f.Font, f.ViewportWidth);
}
