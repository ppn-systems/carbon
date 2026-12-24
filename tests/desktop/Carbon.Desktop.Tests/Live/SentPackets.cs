// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions.Middleware;
using Nalix.Abstractions.Networking.Packets;

namespace Carbon.Desktop.Tests.Live;

/// <summary>Remembers the type of every packet the live host dispatches, so a scenario proves what it sent.</summary>
[MiddlewareOrder(0)]
internal sealed class SentPackets : IPacketMiddleware<IPacket>
{
    private readonly ConcurrentDictionary<Type, byte> _seen = new();

    public bool Contains(Type packet) => _seen.ContainsKey(packet);

    public ValueTask InvokeAsync(IPacketContext<IPacket> context, Func<CancellationToken, ValueTask> next)
    {
        _ = _seen.TryAdd(context.Packet.GetType(), 0);
        return next(context.CancellationToken);
    }
}
