// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Takes a port first and starts the real host as a process: it says which one, saves and ends.</summary>
public sealed class HostBusyPortTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(60);

    [Theory]
    [InlineData("CARBON_TCP_PORT", SocketType.Stream)]
    [InlineData("CARBON_UDP_PORT", SocketType.Dgram)]
    [InlineData("CARBON_WS_PORT", SocketType.Stream)]
    public async Task Host_WhenAPortIsTaken_NamesItAndItsSettingSavesAndExitsSeven(string setting, SocketType type)
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-busy-port-");
        try
        {
            using Socket holder = new(AddressFamily.InterNetwork, type, type == SocketType.Stream ? ProtocolType.Tcp : ProtocolType.Udp);
            holder.Bind(new IPEndPoint(IPAddress.Any, 0));
            if (type == SocketType.Stream)
            {
                holder.Listen();
            }

            string port = ((IPEndPoint)holder.LocalEndPoint!).Port.ToString(CultureInfo.InvariantCulture);

            using Process host = new();
            HostSignalShutdownTests.Configure(host.StartInfo, directory.FullName, Path.Combine(directory.FullName, "carbon.db"), HostSignalShutdownTests.FreeTcpPort());
            host.StartInfo.Environment[setting] = port;
            host.Start().Should().BeTrue();
            Task<string> output = host.StandardOutput.ReadToEndAsync();
            Task<string> errors = host.StandardError.ReadToEndAsync();
            try
            {
                await host.WaitForExitAsync().WaitAsync(s_timeout).ConfigureAwait(true);
            }
            finally
            {
                if (!host.HasExited)
                {
                    host.Kill(entireProcessTree: true);
                }
            }

            string log = await output.ConfigureAwait(true) + await errors.ConfigureAwait(true);
            host.ExitCode.Should().Be(7, "the host's log:\n{0}", log);
            log.Should().Contain($"Port {port} is already in use").And.Contain(setting);
            log.Should().Contain("Final persistence flush completed");
            log.Should().NotContain("Carbon.Host ready", "a server that could not listen never says it is ready");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            directory.Delete(recursive: true);
        }
    }
}
