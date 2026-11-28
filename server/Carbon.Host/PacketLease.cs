// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Abstractions;

namespace Carbon.Host;

/// <summary>A rented outbound packet (see <see cref="PacketPool"/>); disposing it returns the packet.</summary>
/// <typeparam name="TPacket">The packet type.</typeparam>
internal readonly struct PacketLease<TPacket> : IDisposable
    where TPacket : class, IPoolable, new()
{
    private readonly PacketPool _pool;

    internal PacketLease(PacketPool pool, TPacket value)
    {
        _pool = pool;
        this.Value = value;
    }

    /// <summary>Gets the rented packet. Do not keep it past the lease.</summary>
    public TPacket Value { get; }

    /// <summary>Returns the packet to the pool.</summary>
    public void Dispose() => _pool.Return(this.Value);
}
