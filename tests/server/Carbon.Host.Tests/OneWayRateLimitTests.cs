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
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Contracts.Social.Parties.C2S;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Nalix.Abstractions.Exceptions;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Codec.DataFrames;
using Nalix.Codec.ProtocolFrames;
using Nalix.Framework.Memory.Objects;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// What the real host tells a client whose one-way request (no reply is waited for) is refused by the rate limit: the
/// client's "too fast" line rests on this.
/// </summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class OneWayRateLimitTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(60);

    [Fact]
    public async Task VerbsOfOneFeature_ShareOneBudget_AndTheRefusalIsADirective()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-ratelimit-");
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        ConcurrentQueue<string> log = new();
        using Process host = new();
        bool started = false;
        try
        {
            ushort tcpPort = FreeTcpPort();
            TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Configure(host.StartInfo, directory.FullName, Path.Combine(directory.FullName, "carbon.db"), tcpPort);
            host.OutputDataReceived += (_, e) => Record(e.Data);
            host.ErrorDataReceived += (_, e) => Record(e.Data);
            started = host.Start();
            host.BeginOutputReadLine();
            host.BeginErrorReadLine();
            await Task.WhenAny(ready.Task, host.WaitForExitAsync()).WaitAsync(s_timeout).ConfigureAwait(true);
            ready.Task.IsCompleted.Should().BeTrue("the host must start; its log:\n{0}", string.Join('\n', log));

            TcpSession tcp = await EnterWorldAsync(tcpPort, "toofast").ConfigureAwait(true);
            await using (tcp.ConfigureAwait(true))
            {
                TaskCompletionSource<(ProtocolReason Reason, uint OpCode)> refused = new(TaskCreationOptions.RunContinuationsAsynchronously);
                using IDisposable directives = tcp.On<Directive>(d => refused.TrySetResult((d.Reason, d.Arg0)));

                // Four of each of five party verbs: each alone is within the burst of 5, together they are far over it.
                for (int i = 0; i < 4; i++)
                {
                    using InviteToParty invite = new() { TargetName = "Nobody" };
                    using LeaveParty leave = new();
                    using KickPartyMember kick = new() { TargetName = "Nobody" };
                    using PromotePartyMember promote = new() { TargetName = "Nobody" };
                    using DisbandParty disband = new();
                    await tcp.SendAsync(invite, encrypt: true, CancellationToken.None).ConfigureAwait(true);
                    await tcp.SendAsync(leave, encrypt: true, CancellationToken.None).ConfigureAwait(true);
                    await tcp.SendAsync(kick, encrypt: true, CancellationToken.None).ConfigureAwait(true);
                    await tcp.SendAsync(promote, encrypt: true, CancellationToken.None).ConfigureAwait(true);
                    await tcp.SendAsync(disband, encrypt: true, CancellationToken.None).ConfigureAwait(true);
                }

                (ProtocolReason reason, uint opCode) = await Eventually.CompletesAsync(refused.Task, "the refusal reaches the client").ConfigureAwait(true);
                reason.Should().BeOneOf(ProtocolReason.RATE_LIMITED, ProtocolReason.THROTTLED);
                opCode.Should().BeOneOf(
                    [InviteToParty.StaticOpCode, LeaveParty.StaticOpCode, KickPartyMember.StaticOpCode, PromotePartyMember.StaticOpCode,
                        DisbandParty.StaticOpCode],
                    "the client tells one-way requests apart by the opcode");
            }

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

        using RegisterAccount register = new() { Username = name, Password = "ratelimit-test-password", ClientProtocolVersion = WireProtocol.Version };
        using SignInReply account = await tcp.RequestAsync<SignInReply>(register, options).ConfigureAwait(true);
        account.Status.Should().Be(AuthStatus.Ok);

        CharacterLook look = TestLooks.Human;
        using CreateCharacter create = new()
        {
            CharacterName = name,
            RaceId = look.RaceId,
            BodyType = look.BodyType,
            AppearanceOptions = look.ToOptionArray(),
        };
        using MutationResult created = await tcp.RequestAsync<MutationResult>(create, options).ConfigureAwait(true);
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
}
