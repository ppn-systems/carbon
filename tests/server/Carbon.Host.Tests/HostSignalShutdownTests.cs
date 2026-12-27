// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Contracts.Maps.Building.C2S;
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
    public Task Host_Sigterm_SavesUnflushedStateAndExitsZero() => WithUnsavedGrantAsync(static async running =>
    {
        // Twice: a repeated signal must not end the process before the flush.
        await SendSigtermAsync(running.ProcessId).ConfigureAwait(true);
        await SendSigtermAsync(running.ProcessId).ConfigureAwait(true);
    });

    [LinuxAndMacFact]
    public Task Host_SigtermDuringTheFinalSave_FinishesTheSaveAndExitsZero() => WithUnsavedGrantAsync(static async running =>
    {
        await SendSigtermAsync(running.ProcessId).ConfigureAwait(true);
        await FinalSaveBegunAsync(running).ConfigureAwait(true);
        await SendSigtermAsync(running.ProcessId).ConfigureAwait(true);
    });

    // A real host with one grant saved and a second one that only its final flush can save, ended by <paramref name="end"/>.
    // Saves of a grant fail while the test's trigger stands, so no periodic flush can write the second one, even one that
    // is still going through the other worlds; the trigger goes once the final save is under way.
    private static async Task WithUnsavedGrantAsync(Func<RunningHost, Task> end)
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-sigterm-");
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            RunningHost running = await RunningHost.StartAsync(directory.FullName).ConfigureAwait(true);
            await using (running.ConfigureAwait(true))
            {
                TcpSession owner = running.Owner;
                TcpSession guest = await EnterWorldAsync(running.Port, "sigtermguest").ConfigureAwait(true);
                await using (guest.ConfigureAwait(true))
                {
                    // The first grant reaching the database marks a periodic flush, so the next one is ten seconds away.
                    await GrantAsync(owner, "sigtermguest").ConfigureAwait(true);
                    await Eventually.UntilAsync(() => CountGrants(running.Database) >= 1, "the first grant reaches the database", pauseMilliseconds: 100).ConfigureAwait(true);

                    await ExecuteAsync(running.Database, "CREATE TRIGGER held BEFORE INSERT ON build_permissions BEGIN SELECT RAISE(ABORT, 'held by the test'); END;").ConfigureAwait(true);
                    await GrantAsync(guest, "sigtermowner").ConfigureAwait(true);
                    CountGrants(running.Database).Should().Be(1, "the second grant must still be unsaved when the signal arrives");

                    await end(running).ConfigureAwait(true);
                    await FinalSaveBegunAsync(running).ConfigureAwait(true);
                    await ExecuteAsync(running.Database, "DROP TRIGGER held;").ConfigureAwait(true);
                    await running.WaitForExitAsync().ConfigureAwait(true);
                }

                // Both, so a failure shows whether the state was lost and how the process ended.
                using AssertionScope outcome = new();
                CountGrants(running.Database).Should().Be(2, "the final flush saves what no periodic flush had");
                running.ExitCode.Should().Be(0, "SIGTERM is an orderly stop; the host's log:\n{0}", running.Log);
            }
        }
        finally
        {
            PacketRegistry.Configure(null);
            SqliteConnection.ClearAllPools();
            directory.Delete(recursive: true);
        }
    }

    private static Task FinalSaveBegunAsync(RunningHost running) =>
        Eventually.UntilAsync(() => running.Logged("Final persistence flush failed"), "the final save begins");

    private static async Task ExecuteAsync(string database, string sql)
    {
        using SqliteConnection connection = new("Data Source=" + database + ";Pooling=False");
        await connection.OpenAsync().ConfigureAwait(true);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(true);
    }

    // The host process, its log and the session of the first player in it.
    private sealed class RunningHost : IAsyncDisposable
    {
        private const int StartAttempts = 3;

        private readonly Process _process = new();
        private readonly ConcurrentQueue<string> _log = new();
        private bool _started;

        private RunningHost(string directory)
        {
            this.Database = Path.Combine(directory, "carbon.db");
            this.Port = FreeTcpPort();
            Configure(_process.StartInfo, directory, this.Database, this.Port);
            _process.OutputDataReceived += (_, e) => this.Record(e.Data);
            _process.ErrorDataReceived += (_, e) => this.Record(e.Data);
        }

        public string Database { get; }

        public ushort Port { get; }

        public TcpSession Owner { get; private set; } = null!;

        public int ProcessId => _process.Id;

        public int ExitCode => _process.ExitCode;

        public string Log => string.Join('\n', _log);

        public bool Logged(string text) => _log.Any(line => line.Contains(text, StringComparison.Ordinal));

        /// <summary>
        /// Starts the host and signs the first player in. A free port can be taken before the host binds it, so a host
        /// that says so is started again with new ones.
        /// </summary>
        public static async Task<RunningHost> StartAsync(string directory)
        {
            for (int attempt = 1; ; attempt++)
            {
                RunningHost running = new(directory);
                try
                {
                    await running.LaunchAsync().ConfigureAwait(true);
                    return running;
                }
                catch (Exception failure) when (failure is not OutOfMemoryException)
                {
                    // A host that lost the port is on its way out; its whole log is read once it is gone.
                    await running.DisposeAsync().ConfigureAwait(true);
                    bool portTaken = running.Logged("Address already in use");
                    if (!portTaken || attempt == StartAttempts)
                    {
                        throw new InvalidOperationException($"the host did not start; its log:\n{running.Log}", failure);
                    }
                }
            }
        }

        public Task WaitForExitAsync() => _process.WaitForExitAsync().WaitAsync(s_timeout);

        public async ValueTask DisposeAsync()
        {
            if (this.Owner is not null)
            {
                await this.Owner.DisposeAsync().ConfigureAwait(true);
            }

            if (_started)
            {
                if (!_process.HasExited)
                {
                    _process.Kill(entireProcessTree: true);
                }

                // Also for one that left by itself: this is what reads the rest of its output.
                await _process.WaitForExitAsync().ConfigureAwait(true);
            }

            _process.Dispose();
        }

        private async Task LaunchAsync()
        {
            _started = _process.Start();
            _process.BeginOutputReadLine();
            _process.BeginErrorReadLine();
            (await Eventually.HoldsAsync(() => this.Logged("Carbon.Host ready") || _process.HasExited, pauseMilliseconds: 50, limit: s_timeout).ConfigureAwait(true))
                .Should().BeTrue("the host starts, within {0} seconds", s_timeout.TotalSeconds);
            this.Owner = await EnterWorldAsync(this.Port, "sigtermowner").ConfigureAwait(true);
        }

        private void Record(string? line)
        {
            if (line is not null)
            {
                _log.Enqueue(line);
            }
        }
    }

    internal static void Configure(ProcessStartInfo start, string directory, string database, ushort tcpPort)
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

    /// <summary>Connects, retrying while the listener starts: the process takes a while to get there.</summary>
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

        using RegisterAccount register = new() { Username = name, Password = "sigterm-test-password", ClientProtocolVersion = WireProtocol.Version };
        using SignInResultEvent account = await tcp.RequestAsync<SignInResultEvent>(register, options).ConfigureAwait(true);
        account.Status.Should().Be(AuthStatus.Ok);

        CharacterLook look = TestLooks.Human;
        using CreateCharacter create = new()
        {
            CharacterName = name,
            RaceId = look.RaceId,
            BodyType = look.BodyType,
            AppearanceOptions = look.ToOptionArray(),
        };
        using MutationResultEvent created = await tcp.RequestAsync<MutationResultEvent>(create, options).ConfigureAwait(true);
        created.Status.Should().Be(OpStatus.Ok);

        Guid characterId = Guid.Empty;
        using ListCharacters list = new();
        await foreach (ListCharactersReply item in tcp.StreamAsync<ListCharactersReply>(list, options).ConfigureAwait(true))
        {
            if (!item.IsTerminator && item.CharacterId != Guid.Empty)
            {
                characterId = item.CharacterId;
            }
        }

        using SelectCharacter select = new() { CharacterId = characterId, AppearanceOptions = [] };
        using SelectCharacterReply entered = await tcp.RequestAsync<SelectCharacterReply>(select, options).ConfigureAwait(true);
        return tcp;
    }

    private static async Task GrantAsync(TcpSession owner, string guest)
    {
        RequestOptions options = RequestOptions.Default.WithTimeout(15_000).WithEncrypt(true).WithFailOnDirective(true);
        using SetBuildAccess grant = new() { TargetCharacterName = guest, Allow = true };
        using MutationResultEvent reply = await owner.RequestAsync<MutationResultEvent>(grant, options).ConfigureAwait(true);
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

    internal static ushort FreeTcpPort()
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

    internal static async Task SendSigtermAsync(int processId)
    {
        using Process kill = Process.Start("kill", ["-TERM", processId.ToString(CultureInfo.InvariantCulture)]);
        await kill.WaitForExitAsync().WaitAsync(s_timeout).ConfigureAwait(true);
    }
}
