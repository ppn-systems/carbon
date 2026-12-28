// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Common.Wire;
using Carbon.Desktop.Abstractions.Discovery;

namespace Carbon.ScreenshotTool;

/// <summary>Stands for what is heard on the local network, so a picture shows no machine's own address (ADR-203).</summary>
/// <param name="worlds">What is heard, with documentation addresses.</param>
internal sealed class CaptureNearbyWorlds(IReadOnlyList<LanWorld> worlds) : ILanWorldWatch
{
    public bool IsDeaf => false;

    public static CaptureNearbyWorlds None() => new([]);

    public static CaptureNearbyWorlds One() => new([new LanWorld("Minh's Valley", "192.0.2.24", 57210, 2, 8, WireProtocol.Version)]);

    public static CaptureNearbyWorlds Several() => new(
    [
        new LanWorld("Minh's Valley", "192.0.2.24", 57210, 3, 8, WireProtocol.Version),
        new LanWorld("Đảo Sương Mù của Lan Anh", "198.51.100.7", 57210, 1, 8, WireProtocol.Version),
        new LanWorld("Old Harbour", "203.0.113.15", 57210, 2, 8, WireProtocol.Version + 1),
    ]);

    public void Listen()
    {
    }

    public void StopListening()
    {
    }

    public IReadOnlyList<LanWorld> Collect() => worlds;

    public void Dispose()
    {
    }
}
