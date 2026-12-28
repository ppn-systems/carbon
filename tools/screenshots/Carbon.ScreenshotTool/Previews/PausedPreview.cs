// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>paused</c> (ADR-199): the screen of a paused local world; the server the client is on runs on.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class PausedPreview(PreviewSeed seed) : MomentPreview(seed)
{
    private readonly PreviewSeed _seed = seed;

    protected override bool TryStart()
    {
        _seed.Hud.State.IsSingleplayer = true;
        _seed.Hud.State.IsWorldHeld = true;
        return true;
    }
}
