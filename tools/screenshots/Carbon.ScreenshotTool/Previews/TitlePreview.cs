// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>title:&lt;id&gt;</c> (ADR-108): chooses an earned title, which others see.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class TitlePreview(PreviewSeed seed) : OncePreview
{
    protected override bool TryShow()
    {
        if (seed.Session.Achievements.View.Earned.Count == 0)
        {
            return false;
        }

        seed.Session.Achievements.SelectTitle(seed.Argument);
        return true;
    }
}
