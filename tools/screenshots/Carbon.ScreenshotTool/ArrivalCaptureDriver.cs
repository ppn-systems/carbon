// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Networking.Session;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Screenshot driver for arrivals (<c>CARBON_CAPTURE_SUMMON=id:dx:dy:count,...</c>): asks the server for monsters beside
/// the player with real <c>/summon</c> commands, so their births are seen. The account has to own the capture server.
/// </summary>
/// <param name="session">World session.</param>
internal sealed class ArrivalCaptureDriver(IWorldSession session)
{
    /// <summary>The frame the command is sent: the world has settled and the camera stands.</summary>
    private const int SummonFrame = 90;

    private readonly string _summons = Environment.GetEnvironmentVariable("CARBON_CAPTURE_SUMMON") ?? string.Empty;
    private bool _sent;

    /// <summary>Gets whether the capture should wait for the command to be sent.</summary>
    public bool IsCaptureWaiting => _summons.Length > 0 && !_sent;

    /// <summary>Advances the driver one frame.</summary>
    /// <param name="frame">Rendered frame count.</param>
    public void Update(int frame)
    {
        // The server runs in real time and a captured frame takes longer than the 1/15 s it stands for, so the
        // picture's clock is held to the frames: each arrival moves by one of them a frame.
        (session as MultiplayerSession)?.Feature<Carbon.Desktop.Networking.Replication.RemoteEntitySession>().HoldArrivals(1f / 15f);

        if (_summons.Length == 0 || _sent || frame < SummonFrame)
        {
            return;
        }

        foreach (string summon in _summons.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] parts = summon.Split(':');
            string command = string.Create(CultureInfo.InvariantCulture, $"/summon {parts[0]} ~{parts[1]} ~{parts[2]} {parts[3]}");
            _ = session.Chat.TrySendCommand(command);
        }

        _sent = true;
        Console.WriteLine($"[Summon] {_summons} at frame {frame}");
    }
}
