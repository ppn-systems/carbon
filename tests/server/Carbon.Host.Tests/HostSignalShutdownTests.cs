// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
using Carbon.Contracts.Maps.C2S;
using Carbon.Testing;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Data.Sqlite;
using Nalix.Abstractions.Exceptions;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Memory.Objects;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Starts the real host as a process and ends it with SIGTERM, as <c>docker stop</c> does. The dirty state is a build
/// permission: only the persistence flush writes it, never a disconnect.
/// </summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class HostSignalShutdownTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(60);

    [LinuxAndMacFact]
    public async Task Host_Sigterm_SavesUnflushedStateAndExitsZero()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-sigterm-");
        string database = Path.Combine(directory.FullName, "carbon.db");
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        ConcurrentQueue<string> log = new();
        using Process host = new();
        bool started = false;
        try
        {
            ushort tcpPort = FreeTcpPort();
            TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Configure(host.StartInfo, directory.FullName, database, tcpPort);
            host.OutputDataReceived += (_, e) => Record(e.Data);
            host.ErrorDataReceived += (_, e) => Record(e.Data);
            started = host.Start();
            host.BeginOutputReadLine();
            host.BeginErrorReadLine();
            await Task.WhenAny(ready.Task, host.WaitForExitAsync()).WaitAsync(s_timeout).ConfigureAwait(true);
            ready.Task.IsCompleted.Should().BeTrue("the host must start; its log:\n{0}", string.Join('\n', log));

            TcpSession owner = await EnterWorldAsync(tcpPort, "sigtermowner").ConfigureAwait(true);
            await using (owner.ConfigureAwait(true))
            {
                TcpSession guest = await EnterWorldAsync(tcpPort, "sigtermguest").ConfigureAwait(true);
                await using (guest.ConfigureAwait(true))
                {
                    // The first grant reaching the database marks a periodic flush, so the next one is ten seconds away.
                    await GrantAsync(owner, "sigtermguest").ConfigureAwait(true);
                    using CancellationTokenSource flushDeadline = new(s_timeout);
                    while (CountGrants(database) < 1)
                    {
                        await Task.Delay(100, flushDeadline.Token).ConfigureAwait(true);
                    }

                    await GrantAsync(guest, "sigtermowner").ConfigureAwait(true);
                    CountGrants(database).Should().Be(1, "the second grant must still be unsaved when the signal arrives");

                    // Twice: a repeated signal must not end the process before the flush.
                    await SendSigtermAsync(host.Id).ConfigureAwait(true);
                    await SendSigtermAsync(host.Id).ConfigureAwait(true);
                    await host.WaitForExitAsync().WaitAsync(s_timeout).ConfigureAwait(true);
                }
            }

            // Both, so a failure shows whether the state was lost and how the process ended.
            using AssertionScope outcome = new();
            CountGrants(database).Should().Be(2, "the final flush saves what no periodic flush had");
            host.ExitCode.Should().Be(0, "SIGTERM is an orderly stop; the host's log:\n{0}", string.Join('\n', log));

            void Record(string? line)
            {
                if (line is null)
                {
                    return;
                }

                log.Enqueue(line);
                if (line.Contains("Carbon.Host ready", StringComparison.Ordinal))
                {
                    _ = ready.TrySetResult();
                }
            }
        }
        finally
        {
            if (started && !host.HasExited)
            {
                host.Kill(entireProcessTree: true);
                await host.WaitForExitAsync().ConfigureAwait(true);
            }

            PacketRegistry.Configure(null);
            SqliteConnection.ClearAllPools();
            directory.Delete(recursive: true);
        }
    }

    private static void Configure(ProcessStartInfo start, string directory, string database, ushort tcpPort)
    {
        start.FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Carbon.Host.dll"));
        start.WorkingDirectory = directory;
        start.UseShellExecute = false;
        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;

        // Nalix keeps server.ini and its keys under the user profile.
        start.Environment["HOME"] = directory;
        start.Environment["XDG_CONFIG_HOME"] = directory;
        start.Environment["XDG_DATA_HOME"] = directory;
        start.Environment["CARBON_DB_PROVIDER"] = "sqlite";
        start.Environment["CARBON_DB_CONNECTION"] = "Data Source=" + database;
        start.Environment["CARBON_CONFIG_DIR"] = RepositoryPaths.ConfigDirectory;
        start.Environment["CARBON_TCP_PORT"] = tcpPort.ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_UDP_PORT"] = FreeUdpPort().ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_WS_PORT"] = "0";
    }

    /// <summary>Connects, retrying while the listener starts: the host logs that it is ready just before it listens.</summary>
    private static async Task<TcpSession> ConnectAsync(ushort port)
    {
        using CancellationTokenSource deadline = new(s_timeout);
        while (true)
        {
            TcpSession tcp = new(
                new TransportOptions { Address = "127.0.0.1", Port = port, AllowTofu = true, PersistTofuKey = false, EncryptRequestsByDefault = true },
                null);
            try
            {
                _ = await tcp.ConnectWithResumeAsync("127.0.0.1", port, deadline.Token).ConfigureAwait(true);
                return tcp;
            }
            catch (NetworkException) when (!deadline.IsCancellationRequested)
            {
                await tcp.DisposeAsync().ConfigureAwait(true);
                await Task.Delay(100, deadline.Token).ConfigureAwait(true);
            }
        }
    }

    private static async Task<TcpSession> EnterWorldAsync(ushort port, string name)
    {
        TcpSession tcp = await ConnectAsync(port).ConfigureAwait(true);
        RequestOptions options = RequestOptions.Default.WithTimeout(15_000).WithEncrypt(true).WithFailOnDirective(true);

        using AuthRegister register = new() { Username = name, Password = "sigterm-test-password", ClientProtocolVersion = WireProtocol.Version };
        using AuthResult account = await tcp.RequestAsync<AuthResult>(register, options).ConfigureAwait(true);
        account.Status.Should().Be(AuthStatus.Ok);

        CharacterLook look = TestLooks.Human;
        using CharacterCreate create = new()
        {
            CharacterName = name,
            RaceId = look.RaceId,
            BodyType = look.BodyType,
            AppearanceOptions = look.ToOptionArray(),
        };
        using MutationResult created = await tcp.RequestAsync<MutationResult>(create, options).ConfigureAwait(true);
        created.Status.Should().Be(OpStatus.Ok);

        Guid characterId = Guid.Empty;
        using CharacterListRequest list = new();
        await foreach (CharacterSummary item in tcp.StreamAsync<CharacterSummary>(list, options).ConfigureAwait(true))
        {
            if (!item.IsTerminator && item.CharacterId != Guid.Empty)
            {
                characterId = item.CharacterId;
            }
        }

        using CharacterSelect select = new() { CharacterId = characterId, AppearanceOptions = [] };
        using CharacterEnterWorld entered = await tcp.RequestAsync<CharacterEnterWorld>(select, options).ConfigureAwait(true);
        return tcp;
    }

    private static async Task GrantAsync(TcpSession owner, string guest)
    {
        RequestOptions options = RequestOptions.Default.WithTimeout(15_000).WithEncrypt(true).WithFailOnDirective(true);
        using MapBuildPermissionUpdate grant = new() { TargetCharacterName = guest, Allow = true };
        using MutationResult reply = await owner.RequestAsync<MutationResult>(grant, options).ConfigureAwait(true);
        reply.Status.Should().Be(OpStatus.Ok);
    }

    private static long CountGrants(string database)
    {
        using SqliteConnection connection = new("Data Source=" + database + ";Pooling=False");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM build_permissions;";
        return (long)command.ExecuteScalar()!;
    }

    private static ushort FreeTcpPort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static ushort FreeUdpPort()
    {
        using UdpClient udp = new(new IPEndPoint(IPAddress.Loopback, 0));
        return (ushort)((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }

    private static async Task SendSigtermAsync(int processId)
    {
        using Process kill = Process.Start("kill", ["-TERM", processId.ToString(CultureInfo.InvariantCulture)]);
        await kill.WaitForExitAsync().WaitAsync(s_timeout).ConfigureAwait(true);
    }

    private sealed class LinuxAndMacFactAttribute : FactAttribute
    {
        public LinuxAndMacFactAttribute()
        {
            if (OperatingSystem.IsWindows())
            {
                this.Skip = "Windows has no SIGTERM to send to another process.";
            }
        }
    }
}
