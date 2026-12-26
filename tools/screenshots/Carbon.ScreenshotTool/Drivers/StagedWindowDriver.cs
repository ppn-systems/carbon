// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// A window that needs the server's state before a headless capture (<c>CARBON_CAPTURE_MODAL</c>): staged step by step
/// with the ordinary requests, so the server decides everything shown.
/// </summary>
/// <param name="asked">Whether the scenario asks for this window.</param>
internal abstract class StagedWindowDriver(bool asked) : CaptureDriver
{
    private const int LastFrame = 400;
    private const int Step = 20;

    private int _nextFrame = 20;

    /// <summary>Gets or sets whether the window shows what it has to.</summary>
    protected bool Ready { get; set; }

    public override bool OpensItsOwnWindow => asked;

    public override bool ReportsItsWindow => asked;

    private bool IsUnfinished => asked && !this.Ready;

    public override string? Failure => this.IsUnfinished ? "the chest, auction or sale window" : null;

    public override bool IsCaptureWaiting(in CaptureFrame view) => this.IsUnfinished && view.Frame < LastFrame;

    public override void AfterRender(in CaptureFrame view)
    {
        if (this.IsUnfinished && view.Frame >= _nextFrame)
        {
            _nextFrame = view.Frame + Step;
            this.TakeStep(view);
        }
    }

    /// <summary>Takes the next step.</summary>
    protected abstract void TakeStep(in CaptureFrame view);
}
