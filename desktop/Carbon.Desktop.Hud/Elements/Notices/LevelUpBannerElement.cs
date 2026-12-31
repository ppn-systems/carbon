// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Rendering.Effects.Moments;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Elements.Notices;

/// <summary>The level-up banner at the top centre with the points to spend.</summary>
internal sealed class LevelUpBannerElement(HudSurface surface) : HudElementView, ITopBanner
{
    private readonly LevelUpBannerWidget _widget = new();
    private byte _lastSeenRealmTier;

    private bool IsWaiting => surface.TopStack.IsHeld(TopBanner.LevelUp);

    public TopCard CardOf(BitmapFont font, int viewportWidth) => _widget.CardOf(font, viewportWidth);

    public float GetVisibleBottom(IWorldReadModel world)
    {
        _widget.Top = surface.TopStack.LevelUp;
        return this.IsWaiting ? 0f : _widget.VisibleBottom;
    }

    public void Show(byte tier, string code, bool hold = false) => _widget.Show(tier, code, hold);

    /// <summary>Holds the banner on screen for the current realm (screenshot previews).</summary>
    public void Preview(IWorldCombatView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        Carbon.Progression.Config.PowerRealmTierConfig? realm = world.Progression?.Current?.PowerRealms.Resolve(world.LocalPlayerPower);
        _widget.Show(realm?.Tier ?? 1, realm?.Code ?? "forsaken_stray", hold: true);
    }

    internal override void Step(in HudStep step)
    {
        if (step.World.Progression?.Current?.PowerRealms.Resolve(step.World.LocalPlayerPower) is { } realm)
        {
            if (RealmRise.Is(_lastSeenRealmTier, realm.Tier))
            {
                _widget.Show(realm.Tier, realm.Code);
            }

            _lastSeenRealmTier = realm.Tier;
        }

        _widget.ReduceMotion = surface.Settings.Display.ReduceMotion;
        _widget.ShowMotes = surface.QualityInUse != GraphicsQuality.Low;
        _widget.Step(step.FrameDt, step.Covered || surface.TopStack.IsHeld(TopBanner.LevelUp));
        if (surface.TopStack.IsEvicted(TopBanner.LevelUp))
        {
            _widget.Dismiss();
        }
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (_widget.IsVisible && !this.IsWaiting)
        {
            _widget.Top = surface.TopStack.LevelUp;
            _widget.DrawGeometry(f.Geometry, f.Font, f.Fonts.Display, f.ViewportWidth);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!this.IsWaiting)
        {
            _widget.DrawText(spriteBatch, f.Font, f.Fonts.Display, f.ViewportWidth, 0, 0);
        }
    }
}
