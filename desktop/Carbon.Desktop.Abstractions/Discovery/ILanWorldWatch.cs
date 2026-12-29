// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.Discovery;

/// <summary>Listens for the worlds that call on the local network, between <see cref="Listen"/> and <see cref="StopListening"/> only (ADR-203 D11).</summary>
public interface ILanWorldWatch : IDisposable
{
    /// <summary>Gets whether this machine could not be made to listen, so an address must be typed.</summary>
    bool IsDeaf { get; }

    /// <summary>Starts listening with an empty list.</summary>
    void Listen();

    /// <summary>Stops listening and forgets what was heard.</summary>
    void StopListening();

    /// <summary>
    /// Drops the worlds that stopped calling and gets the others, in the order they were first heard. The same list is
    /// returned until something in it changes, so it may be asked every frame.
    /// </summary>
    IReadOnlyList<LanWorld> Collect();
}
