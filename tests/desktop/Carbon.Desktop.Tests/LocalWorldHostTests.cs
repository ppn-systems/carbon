// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Desktop.Networking.Singleplayer;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Port allocation and binary discovery tests for <see cref="LocalWorldHost"/> (ADR-064).</summary>
public sealed class LocalWorldHostTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-host-loc-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void AllocatePortPair_ReturnsAdjacentValidTcpAndUdpPorts()
    {
        (ushort tcp, ushort udp) = LocalWorldHost.AllocatePortPair();

        tcp.Should().BeGreaterThan(0);
        udp.Should().Be((ushort)(tcp + 1));
    }

    [Fact]
    public void ResolveHostBinary_PrefersConfiguredPathThenAppDirectoryAndNestedHostFolder()
    {
        _ = Directory.CreateDirectory(_dir);
        string exeName = OperatingSystem.IsWindows() ? "Carbon.Host.exe" : "Carbon.Host";

        LocalWorldHost.ResolveHostBinary(Path.Combine(_dir, "missing.exe"), _dir).Should().BeNull();

        string explicitExe = Path.Combine(_dir, "explicit.exe");
        File.WriteAllText(explicitExe, string.Empty);
        LocalWorldHost.ResolveHostBinary(explicitExe, _dir).Should().Be(explicitExe);

        string nestedDir = Path.Combine(_dir, "host");
        _ = Directory.CreateDirectory(nestedDir);
        string nestedExe = Path.Combine(nestedDir, exeName);
        File.WriteAllText(nestedExe, string.Empty);
        LocalWorldHost.ResolveHostBinary(null, _dir).Should().Be(nestedExe);

        string rootExe = Path.Combine(_dir, exeName);
        File.WriteAllText(rootExe, string.Empty);
        LocalWorldHost.ResolveHostBinary(null, _dir).Should().Be(rootExe, "binary next to executable wins over host/ subfolder");
    }
}
