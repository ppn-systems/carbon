// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;

namespace Carbon.Desktop.Networking.Connection.Auth;

/// <summary>A held gate, released when disposed. Whoever took it releases it, on any thread.</summary>
/// <param name="gate">The gate that was taken.</param>
internal readonly struct GateLease(SemaphoreSlim gate) : IDisposable
{
    public void Dispose() => _ = gate.Release();
}
