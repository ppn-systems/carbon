// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Banners;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Top-centre banner announcing nocturnal world events such as Blood Moon (ADR-068).</summary>
internal sealed class WorldEventBannerElement(HudSurface surface) : HudElementView
{
    private readonly WorldEventBannerWidget _widget = new();

    public TopCard CardOf(BitmapFont font, int viewportWidth) => _widget.CardOf(font, viewportWidth);

    internal override HudElement Element => HudElement.WorldEventBanner;

    internal override void Step(in HudStep step) =>
        _widget.Update(step.World.AuthoritativeNightEvent, step.World.AuthoritativeNightEventPhase, step.FrameDt, step.Covered);

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        _widget.Top = surface.TopStack.WorldEvent;
        _widget.DrawSkin(spriteBatch, f.Skin, f.Font, f.ViewportWidth);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawText(spriteBatch, f.Font, f.ViewportWidth);
}
