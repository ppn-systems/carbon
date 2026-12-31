// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Contracts.Common.Wire;
using Carbon.Desktop.Abstractions.Discovery;
using Carbon.Desktop.Networking.Singleplayer.Discovery;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>
/// Two processes over the loopback interface (ADR-203 D10, D11): the real host calls its open world, and this process
/// hears it with the client's listener, until the door closes.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class LanCallLiveTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("carbon-call-").FullName;

    private bool _shut;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task OpenWorld_IsHeard_AndNotAfterItCloses()
    {
        ManualClock clock = new();
        using LanWorldListener listener = new(new IPEndPoint(IPAddress.Loopback, 0), clock);
        listener.Listen();
        ushort port = LiveServer.FreeTcpPort();
        using Process host = RealLocalHost.Start(
            _directory, port, "lan-call-secret-0123456789abcdef", "--singleplayer", "Minh's Valley", listener.Local!.Port);
        try
        {
            // The host reads its line once it serves; asking before is kept in the pipe.
            host.OutputDataReceived += (_, line) =>
            {
                if (SidecarLanStatus.TryParse(line.Data, out bool open, out IReadOnlyList<string> _) && !open)
                {
                    Volatile.Write(ref _shut, true);
                }
            };
            host.BeginOutputReadLine();
            listener.Collect().Should().BeEmpty("the door is shut at the start");
            await host.StandardInput.WriteLineAsync(SidecarControlCommand.FormatLan(open: true)).ConfigureAwait(true);
            await Eventually.UntilAsync(() => listener.Collect().Count > 0, "the open world is heard").ConfigureAwait(true);

            listener.Collect().Should().Equal(new LanWorld("Minh's Valley", "127.0.0.1", port, 1, 8, WireProtocol.Version));

            await host.StandardInput.WriteLineAsync(SidecarControlCommand.FormatLan(open: false)).ConfigureAwait(true);
            await Eventually.UntilAsync(() => Volatile.Read(ref _shut), "the host says that the door is shut").ConfigureAwait(true);
            clock.Advance(LanWorldList.Silence);

            listener.Collect().Should().BeEmpty("a world that stops calling leaves the list");
        }
        finally
        {
            host.Kill(entireProcessTree: true);
            await host.WaitForExitAsync().ConfigureAwait(true);
        }
    }
}
