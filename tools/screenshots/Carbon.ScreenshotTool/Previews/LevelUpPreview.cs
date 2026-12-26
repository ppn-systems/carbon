// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>level-up</c>: the banner held on screen for the character's current level.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class LevelUpPreview(PreviewSeed seed) : UiPreview
{
    public override Vector2? Apply(in PreviewFrame frame)
    {
        seed.Hud.Elements.LevelUp.Preview(seed.Session);
        return null;
    }
}
