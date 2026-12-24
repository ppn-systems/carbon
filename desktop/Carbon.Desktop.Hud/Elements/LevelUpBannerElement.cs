// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Banners;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The level-up banner at the top centre with the points to spend.</summary>
internal sealed class LevelUpBannerElement(BountyTrackerElement bountyTracker) : HudElementView
{
    private readonly LevelUpBannerWidget _widget = new();
    private byte _lastSeenRealmTier;

    internal override HudElement Element => HudElement.LevelUpBanner;

    public void Show(byte tier, string code, bool hold = false) => _widget.Show(tier, code, hold);

    internal override void Step(in HudStep step)
    {
        if (step.World.Progression?.Current?.PowerRealms.Resolve(step.World.LocalPlayerPower) is { } realm)
        {
            if (_lastSeenRealmTier != 0 && realm.Tier > _lastSeenRealmTier)
            {
                _widget.Show(realm.Tier, realm.Code);
            }

            _lastSeenRealmTier = realm.Tier;
        }

        _widget.Step(step.FrameDt);
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawSkin(spriteBatch, f.Skin, f.Font, f.ViewportWidth, 0, 0);

    // Kept from the old dispatch, whose LevelUpBanner case fell through to the bounty tracker: this element's geometry
    // pass draws the tracker's geometry a second time. Draw calls and pixels stay as they were (ADR-111 D7).
    internal override void DrawGeometry(in HudFrame f) => bountyTracker.DrawGeometry(in f);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawText(spriteBatch, f.Font, f.ViewportWidth, 0, 0);
}
