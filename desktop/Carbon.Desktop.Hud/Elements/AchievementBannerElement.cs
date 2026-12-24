// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Achievements;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Banners;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The banner of an achievement just earned (ADR-108).</summary>
internal sealed class AchievementBannerElement(HudSurface surface) : HudElementView, ITopBanner
{
    private readonly AchievementBannerWidget _widget = new();

    public TopCard CardOf(BitmapFont font, int viewportWidth) => _widget.CardOf(font, viewportWidth);

    internal override HudElement Element => HudElement.AchievementBanner;

    public float GetVisibleBottom(IWorldReadModel world)
    {
        _widget.Top = surface.TopStack.Achievement;
        return _widget.VisibleBottom;
    }

    public void Show(string achievementId, bool hold) => _widget.Show(achievementId, hold: hold);

    internal override void Step(in HudStep step) => _widget.Step(step.FrameDt, step.World as IAchievementSession, step.Covered);

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        _widget.Top = surface.TopStack.Achievement;
        _widget.DrawSkin(spriteBatch, f.Skin, f.Font, f.ViewportWidth);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawText(spriteBatch, f.Font, f.ViewportWidth);
}
