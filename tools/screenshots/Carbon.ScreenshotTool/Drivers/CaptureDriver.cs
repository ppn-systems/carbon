// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Input;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// One entry of the capture's drivers: something that plays the player or waits for the picture. A driver answers only
/// what it has; everything else is left to these answers.
/// </summary>
internal abstract class CaptureDriver
{
    /// <summary>Takes its step before the frame updates.</summary>
    public virtual void Update(int frame)
    {
    }

    /// <summary>Takes its step after the frame is drawn, before the capture asks whether to wait.</summary>
    public virtual void AfterRender(in CaptureFrame view)
    {
    }

    /// <summary>Returns whether the shot must still wait.</summary>
    public virtual bool IsCaptureWaiting(in CaptureFrame view) => false;

    /// <summary>Returns the move of this frame, given <paramref name="move"/> of the entries before.</summary>
    public virtual Vector2 Steer(Vector2 move, IReadOnlyList<RemoteEntityView> remotes, Vector2 player) => move;

    /// <summary>Returns the input of this frame with what the driver holds down.</summary>
    public virtual DesktopInputFrame PinInput(in DesktopInputFrame input) => input;

    /// <summary>Returns where the pointer is pinned, or <see langword="null"/>.</summary>
    public virtual Vector2? Mouse(int frame, int width, int height) => null;

    /// <summary>Gets what was asked for and is not shown, or <see langword="null"/>.</summary>
    public virtual string? Failure => null;

    /// <summary>Gets whether the driver brings the scenario's window up itself.</summary>
    public virtual bool OpensItsOwnWindow => false;

    /// <summary>Gets whether <see cref="Failure"/> speaks for the asked window, so the scene check leaves it alone.</summary>
    public virtual bool ReportsItsWindow => false;
}
