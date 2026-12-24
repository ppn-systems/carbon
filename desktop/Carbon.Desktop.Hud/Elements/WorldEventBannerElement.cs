// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Banners;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Top-centre banner announcing nocturnal world events such as Blood Moon (ADR-068).</summary>
internal sealed class WorldEventBannerElement : HudElementView, ITopBanner
{
    private readonly WorldEventBannerWidget _widget = new();

    internal override HudElement Element => HudElement.WorldEventBanner;

    public float GetVisibleBottom(IWorldReadModel world) => _widget.VisibleBottom;

    /// <summary>Shows the banner of an event's phase (tests and previews).</summary>
    public void Show(NightEventKind activeEvent, NightEventPhase phase) => _widget.Update(activeEvent, phase, 0f);

    internal override void Step(in HudStep step) =>
        _widget.Update(step.World.AuthoritativeNightEvent, step.World.AuthoritativeNightEventPhase, step.FrameDt);

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawSkin(spriteBatch, f.Skin, f.Font, f.ViewportWidth);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawText(spriteBatch, f.Font, f.ViewportWidth);
}
