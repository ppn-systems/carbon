// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Networking.Session;
using Carbon.ScreenshotTool.Drivers;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// Sample state that play reaches only by luck or hours, handed to the client's session as if the server had pushed it. The
/// server is told nothing, except the one cast of <c>skill-cast</c>, which it refuses.
/// </summary>
/// <param name="seed">What the preview is made from.</param>
/// <param name="shotFrame">The first frame the shot may be taken on.</param>
internal abstract class SamplePreview(PreviewSeed seed, int shotFrame) : UiPreview
{
    private const int PushFrame = 10;

    /// <summary>Gets or sets whether the sample reached the session.</summary>
    protected bool Pushed { get; set; }

    public override string? Failure => this.Pushed ? null : $"the '{seed.Name}' sample was not shown";

    public override bool IsCaptureWaiting(in CaptureFrame view) => view.Frame < shotFrame;

    public override void Update(int frame)
    {
        if (frame >= PushFrame && seed.Session is MultiplayerSession client)
        {
            this.Push(client, frame);
        }
    }

    /// <summary>Hands the sample to the session before the frame updates.</summary>
    protected abstract void Push(MultiplayerSession client, int frame);
}
