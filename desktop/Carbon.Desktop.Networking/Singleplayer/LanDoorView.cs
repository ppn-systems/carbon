// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Desktop.Abstractions.Singleplayer.Lan;

namespace Carbon.Desktop.Networking.Singleplayer;

/// <summary>
/// The door of the local world as the client knows it (ADR-203 D1): what the host last wrote, or what it was just asked.
/// </summary>
/// <param name="addresses">Reads where this machine is reached.</param>
internal sealed class LanDoorView(Func<IReadOnlyList<LanAddress>> addresses)
{
    private LanStatus _status = LanStatus.Closed;
    private ushort _port;

    public LanStatus Status => Volatile.Read(ref _status);

    /// <summary>A host started on <paramref name="port"/>, or none runs: the door is closed.</summary>
    public void Reset(ushort port)
    {
        _port = port;
        Volatile.Write(ref _status, LanStatus.Closed);
    }

    /// <summary>The host was asked to open or to close.</summary>
    public void Asked(bool open)
    {
        LanStatus now = this.Status;
        if (open ? now.State == LanDoorState.Open : now.State == LanDoorState.Closed)
        {
            return;
        }

        Volatile.Write(ref _status, now with { State = open ? LanDoorState.Opening : LanDoorState.Closing });
    }

    /// <summary>The question never reached the host.</summary>
    public void Restore(LanStatus before) => Volatile.Write(ref _status, before);

    /// <summary>Reads a line of the host's output.</summary>
    public void Read(string line)
    {
        if (!SidecarLanStatus.TryParse(line, out bool open, out IReadOnlyList<string> guests))
        {
            return;
        }

        if (!open)
        {
            Volatile.Write(ref _status, LanStatus.Closed);
            return;
        }

        LanStatus now = this.Status;
        IReadOnlyList<LanAddress> found = now.State == LanDoorState.Open ? now.Addresses : addresses();
        Volatile.Write(ref _status, new LanStatus(LanDoorState.Open, guests, found, _port));
    }
}
