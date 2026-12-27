// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Networking.Session;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Screenshot driver for arrivals (<c>CARBON_CAPTURE_SUMMON=id:dx:dy:count,...</c>): asks the server for monsters beside
/// the player with real <c>/summon</c> commands, so their births are seen. The account has to own the capture server.
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class ArrivalCaptureDriver(CaptureSetup setup) : CaptureDriver
{
    /// <summary>The frame the command is sent: the world has settled and the camera stands.</summary>
    private const int SummonFrame = 90;

    private readonly string _summons = setup.Words.Summon;
    private readonly IWorldSession _session = setup.Session;
    private bool _sent;

    /// <summary>Gets whether the capture should wait for the command to be sent.</summary>
    public override bool IsCaptureWaiting(in CaptureFrame view) => _summons.Length > 0 && !_sent;

    /// <summary>Advances the driver one frame.</summary>
    public override void Update(int frame)
    {
        // The server runs in real time and a captured frame takes longer than the 1/15 s it stands for, so the
        // picture's clock is held to the frames: each arrival moves by one of them a frame.
        (_session as MultiplayerSession)?.Feature<Carbon.Desktop.Networking.Replication.RemoteFrameSession>().HoldArrivals(1f / 15f);

        // A climber is beside nothing until the floor is open.
        if (_summons.Length == 0 || _sent || frame < SummonFrame ||
            (setup.Words.Tower is not null && _session.Tower.View.MonstersLeft == 0))
        {
            return;
        }

        foreach (string summon in _summons.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] parts = summon.Split(':');
            string command = string.Create(CultureInfo.InvariantCulture, $"/summon {parts[0]} ~{parts[1]} ~{parts[2]} {parts[3]}");
            _ = _session.Chat.TrySendCommand(command);
        }

        _sent = true;
        Console.WriteLine($"[Summon] {_summons} at frame {frame}");
    }
}
