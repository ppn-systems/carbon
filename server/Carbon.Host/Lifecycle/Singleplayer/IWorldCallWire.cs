// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Host.Lifecycle.Singleplayer;

/// <summary>Where the calls of an open world go out (ADR-203 D10).</summary>
internal interface IWorldCallWire : IDisposable
{
    /// <summary>Sends <paramref name="datagram"/> to the near networks. What cannot be sent is said once and dropped.</summary>
    void Send(ReadOnlySpan<byte> datagram);
}
