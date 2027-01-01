// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Hud.Banners;
using Carbon.App.Hud.Common.Toasts;
using Carbon.Configuration.Modding.Assets;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Elements.Notices;

/// <summary>Top-centre banner showing active server resource-pack download progress (ADR-071).</summary>
internal sealed class ModAssetSyncBannerElement(HudSurface surface, Func<ModAssetSyncProgress> progress) : ElementView
{
    private readonly ModAssetSyncBannerWidget _widget = new();

    internal override bool IsShown => _widget.IsVisible;

    public TopCard CardOf(BitmapFont font, int viewportWidth) => _widget.CardOf(font, viewportWidth);

    internal override void Step(in ElementStep step) => _widget.Update(surface.State.ModSyncPreview ?? progress(), step.FrameDt);

    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame f)
    {
        _widget.Top = surface.TopStack.ModSync;
        _widget.DrawSkin(spriteBatch, f.Skin, f.Font, f.ViewportWidth);
    }

    internal override void DrawGeometry(in ElementFrame f) => _widget.DrawGeometry(f.Geometry, f.Font, f.ViewportWidth);

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f) => _widget.DrawText(spriteBatch, f.Font, f.ViewportWidth);
}
