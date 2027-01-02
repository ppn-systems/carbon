// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Ports;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Takes off in Creative Mode with the requests a player sends (<c>CARBON_CAPTURE_FLY=1</c>): <c>/gamemode creative</c>,
/// then flight. The account has to own the capture server. The shot waits until the flight has gone on for a while.
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class CreativeFlightCaptureDriver(CaptureSetup setup) : CaptureDriver
{
    // The world has settled, and a walk of the first moments is over.
    private const int ModeFrame = 60;
    private const int TakeOffFrame = 90;
    private const int FlownFrames = 60;

    private readonly IWorldSession _session = setup.Session;
    private readonly bool _asked = setup.Words.Fly;
    private int _flying;

    /// <inheritdoc/>
    public override bool IsCaptureWaiting(in CaptureFrame view) => _asked && _flying < FlownFrames;

    /// <inheritdoc/>
    public override void Update(int frame)
    {
        if (!_asked || frame < ModeFrame)
        {
            return;
        }

        if (frame == ModeFrame && _session is IGameplayController controller)
        {
            _ = controller.Chat.TrySendCommand("/gamemode creative");
        }

        if (_session.IsLocalPlayerFlying)
        {
            _flying++;
            return;
        }

        if (frame >= TakeOffFrame && (frame - TakeOffFrame) % 30 == 0 && _session.TrySetCreativeFlight(true))
        {
            Console.WriteLine($"[Flight] taking off at frame {frame}");
        }
    }
}
