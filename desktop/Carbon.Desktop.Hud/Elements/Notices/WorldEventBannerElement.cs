// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Elements.Notices;

/// <summary>Top-centre banner announcing nocturnal world events such as Blood Moon (ADR-068).</summary>
internal sealed class WorldEventBannerElement(HudSurface surface) : HudElementView, ITopBanner
{
    private readonly WorldEventBannerWidget _widget = new();

    private bool IsWaiting => surface.TopStack.IsHeld(TopBanner.WorldEvent);

    public TopCard CardOf(BitmapFont font, int viewportWidth) => _widget.CardOf(font, viewportWidth);

    public float GetVisibleBottom(IWorldReadModel world)
    {
        _widget.Top = surface.TopStack.WorldEvent;
        return this.IsWaiting ? 0f : _widget.VisibleBottom;
    }

    /// <summary>Shows the banner of an event's phase (tests and previews).</summary>
    public void Show(NightEventKind activeEvent, NightEventPhase phase) => _widget.Update(activeEvent, phase, 0f);

    internal override void Step(in HudStep step)
    {
        _widget.Update(step.World.Sky.NightEvent, step.World.Sky.NightEventPhase, step.FrameDt, step.Covered || this.IsWaiting);
        if (surface.TopStack.IsEvicted(TopBanner.WorldEvent))
        {
            _widget.Dismiss();
        }
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!this.IsWaiting)
        {
            _widget.Top = surface.TopStack.WorldEvent;
            _widget.DrawSkin(spriteBatch, f.Skin, f.Font, f.ViewportWidth);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!this.IsWaiting)
        {
            _widget.DrawText(spriteBatch, f.Font, f.ViewportWidth);
        }
    }
}
