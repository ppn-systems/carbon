// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Networking.Session;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>sheet-potential</c>: points in two attributes and Potential enough for the cheap prices, not the dear ones.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class SheetPotentialPreview(PreviewSeed seed) : SamplePreview(seed, shotFrame: 40)
{
    private const ulong SamplePotential = 1_250UL;

    protected override void Push(MultiplayerSession client, int frame)
    {
        SampleStats.Push(client, health: 100f, potential: SamplePotential);
        this.Pushed = true;
    }
}
