// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Networking.Session;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>vitals-low</c>: health near its end.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class VitalsLowPreview(PreviewSeed seed) : SamplePreview(seed, shotFrame: 40)
{
    protected override void Push(MultiplayerSession client, int frame)
    {
        SampleStats.Push(client, health: 22f);
        this.Pushed = true;
    }
}
