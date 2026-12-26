// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Application.World.Hosting;

namespace Carbon.Application.World;

/// <summary>A feature's port in the world of a connection: the one way a request reaches the right world.</summary>
/// <param name="sessions">Who plays in which world.</param>
/// <param name="select">Takes the port out of a world's parts.</param>
internal sealed class ConnectionPort<TPort>(WorldSessions sessions, Func<WorldFeatures, TPort> select) : IConnectionPort<TPort>
    where TPort : class
{
    /// <inheritdoc/>
    public TPort Resolve(ulong connectionId) => select(sessions.WorldOf(connectionId).Features);
}
