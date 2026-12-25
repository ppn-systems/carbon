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

    /// <summary>Gets or sets which packets never reach their handler, so the client gets no answer.</summary>
    public Func<Type, bool>? Swallows { get; set; }

    public ValueTask InvokeAsync(IPacketContext<IPacket> context, Func<CancellationToken, ValueTask> next)
    {
        Type type = context.Packet.GetType();
        _ = _seen.TryAdd(type, 0);
        if (this.Swallows?.Invoke(type) == true)
        {
            return ValueTask.CompletedTask;
        }

        return next(context.CancellationToken);
    }
}
