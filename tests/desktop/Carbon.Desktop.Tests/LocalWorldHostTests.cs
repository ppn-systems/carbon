// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Networking.Singleplayer;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Port allocation, binary discovery, and local sidecar startup tests for <see cref="LocalWorldHost"/> (ADR-064).</summary>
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
    public void AllocatePortPair_ReturnsDualStackBindableTcpAndUdpPorts()
    {
        (ushort tcp, ushort udp) = LocalWorldHost.AllocatePortPair();

        bool useIPv6 = Socket.OSSupportsIPv6;
        AddressFamily family = useIPv6 ? AddressFamily.InterNetworkV6 : AddressFamily.InterNetwork;
        IPAddress bindAddress = useIPv6 ? IPAddress.IPv6Any : IPAddress.Any;

        using Socket tcpProbe = new(family, SocketType.Stream, ProtocolType.Tcp);
        if (useIPv6)
        {
            tcpProbe.DualMode = true;
        }

        tcpProbe.Bind(new IPEndPoint(bindAddress, tcp));

        using Socket udpProbe = new(family, SocketType.Dgram, ProtocolType.Udp);
        if (useIPv6)
        {
            udpProbe.DualMode = true;
        }

        udpProbe.Bind(new IPEndPoint(bindAddress, udp));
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

    [Fact]
    public async Task StartAsync_RealStagedHost_StartsStopsAndRestartsCleanly()
    {
        string? hostBinary = LocalWorldHost.ResolveHostBinary(null, AppContext.BaseDirectory);
        hostBinary.Should().NotBeNull("Carbon.Host binary should be present next to Carbon.Desktop.Tests output");

        FileLocalWorldStore store = new(_dir);
        LocalWorldEntry world = store.Create("Skyhaven Restart Test", 1337UL);
        using LocalWorldHost host = new(new DesktopOptions { HostBinaryPath = hostBinary });

        LocalWorldEndpoint firstEndpoint = await host.StartAsync(world);
        host.IsRunning.Should().BeTrue();
        firstEndpoint.Host.Should().Be("127.0.0.1");
        firstEndpoint.TcpPort.Should().BeGreaterThan(0);
        firstEndpoint.UdpPort.Should().Be((ushort)(firstEndpoint.TcpPort + 1));

        await host.StopAsync();
        host.IsRunning.Should().BeFalse();

        LocalWorldEndpoint secondEndpoint = await host.StartAsync(world);
        host.IsRunning.Should().BeTrue();
        secondEndpoint.Host.Should().Be("127.0.0.1");
        secondEndpoint.TcpPort.Should().BeGreaterThan(0);

        await host.StopAsync();
        host.IsRunning.Should().BeFalse();
    }
}
