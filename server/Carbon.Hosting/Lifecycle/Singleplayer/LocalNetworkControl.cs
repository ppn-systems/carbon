// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.Identity;
using Carbon.Application.Identity.Guests;
using Carbon.Contracts.Social.Notices;
using Carbon.Hosting.Networking;
using Microsoft.Extensions.Logging;

namespace Carbon.Hosting.Lifecycle.Singleplayer;

/// <summary>
/// What the owner of a local world asks about its door (ADR-203 D1, D7): open it, shut it, send a guest out. Every change
/// of the door or of who is in is told to the launcher, and the world is called to its networks only while it is open.
/// </summary>
internal sealed class LocalNetworkControl
{
    private readonly GuestSeats _seats;
    private readonly IWorldDoor _door;
    private readonly GuestFarewell _farewell;
    private readonly LanWorldBeacon _caller;
    private readonly Action<bool, IReadOnlyList<string>> _write;
    private readonly ILogger _logger;
    private readonly Lock _report = new();

    public LocalNetworkControl(
        GuestSeats seats, IWorldDoor door, GuestFarewell farewell, LanWorldBeacon caller, Action<bool, IReadOnlyList<string>> write, ILogger logger)
    {
        _seats = seats ?? throw new ArgumentNullException(nameof(seats));
        _door = door ?? throw new ArgumentNullException(nameof(door));
        _farewell = farewell ?? throw new ArgumentNullException(nameof(farewell));
        _caller = caller ?? throw new ArgumentNullException(nameof(caller));
        _write = write ?? throw new ArgumentNullException(nameof(write));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _seats.Changed += this.Report;
    }

    public void Open()
    {
        _seats.Open();
        _caller.Start();
        _logger.LogInformation("The world is open to the local network.");
    }

    /// <summary>Shuts the door and lets every guest go. A door that is shut already has nobody to let go.</summary>
    public void Close()
    {
        if (!_door.IsOpen)
        {
            this.Report();
            return;
        }

        _caller.Stop();
        _farewell.LetAllGo(_seats.Shut());
        _logger.LogInformation("The world is closed to the local network.");
    }

    /// <summary>The host is ending: the calls stop for good.</summary>
    public void End() => _caller.Dispose();

    public void SendOut(string guest)
    {
        if (_seats.SendOut(guest) is { } seat)
        {
            _farewell.LetGo(seat, SystemNoticeKind.SentOutByHost);
        }
    }

    // One at a time, and each tells what holds when it is told.
    private void Report()
    {
        lock (_report)
        {
            _write(_door.IsOpen, _seats.Names());
        }
    }
}
