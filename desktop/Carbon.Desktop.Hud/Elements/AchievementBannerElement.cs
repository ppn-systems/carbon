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

    // A duel's banner and its ending have the top of the screen: an achievement earned in it waits until they are gone.
    private bool Waits => surface.State.DuelBoard.IsShown;

    private bool IsHeld => surface.TopStack.IsHeld(TopBanner.Achievement);

    public TopCard CardOf(BitmapFont font, int viewportWidth) => this.Waits ? default : _widget.CardOf(font, viewportWidth);

    internal override HudElement Element => HudElement.AchievementBanner;

    public float GetVisibleBottom(IWorldReadModel world)
    {
        _widget.Top = surface.TopStack.Achievement;
        return this.Waits || this.IsHeld ? 0f : _widget.VisibleBottom;
    }

    public void Show(string achievementId, bool hold) => _widget.Show(achievementId, hold: hold);

    internal override void Step(in HudStep step)
    {
        if (!this.Waits)
        {
            _widget.ReduceMotion = surface.Settings.Display.ReduceMotion;
            _widget.Step(step.FrameDt, step.World as IAchievementSession, step.Covered || this.IsHeld);
            if (surface.TopStack.IsEvicted(TopBanner.Achievement))
            {
                _widget.Dismiss();
            }
        }
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (this.Waits || this.IsHeld)
        {
            return;
        }

        _widget.Top = surface.TopStack.Achievement;
        _widget.DrawSkin(spriteBatch, f.Skin, f.Font, f.ViewportWidth);
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (!this.Waits && !this.IsHeld)
        {
            _widget.DrawGeometry(f.Geometry, f.Font, f.ViewportWidth);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!this.Waits && !this.IsHeld)
        {
            _widget.DrawText(spriteBatch, f.Font, f.ViewportWidth);
        }
    }
}
