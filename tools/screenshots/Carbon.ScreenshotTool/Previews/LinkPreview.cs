// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Connection;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>offline|reconnecting|signed-out</c>: the session stays connected, only the banner's state is replaced.</summary>
/// <param name="seed">What the preview is made from.</param>
/// <param name="state">The state the banner tells.</param>
internal sealed class LinkPreview(PreviewSeed seed, SessionLinkState state) : UiPreview
{
    public override Vector2? Apply(in PreviewFrame frame)
    {
        seed.Hud.State.LinkPreview = state;
        return null;
    }
}
