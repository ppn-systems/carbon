// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>achievement-banner</c>: the banner of the real session (ADR-108).</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class AchievementBannerPreview(PreviewSeed seed) : UiPreview
{
    public override Vector2? Apply(in PreviewFrame frame)
    {
        seed.Hud.Elements.Achievement.Show("kill_100", hold: true);
        return null;
    }
}
