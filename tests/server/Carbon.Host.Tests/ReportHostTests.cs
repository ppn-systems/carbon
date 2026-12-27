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
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Chat.C2S;
using Carbon.Contracts.Social.Chat.S2C;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Commands.C2S;
using Carbon.Contracts.Social.Commands.S2C;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Exceptions;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary><c>/report</c> over the wire of the real host: the composition hands chat, roles and accounts to the command.</summary>
public sealed class ReportHostTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(60);

    private static readonly RequestOptions s_request =
        RequestOptions.Default.WithTimeout(15_000).WithEncrypt(true).WithFailOnDirective(true);

    [Fact]
    public async Task Report_ByAPlayer_LogsTheTargetsLinesAndBothAccounts_AlsoAfterTheTargetLeft()
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        string directory = Directory.CreateTempSubdirectory("carbon-report-").FullName;
        ConcurrentQueue<string> log = new();
        TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using Process host = new();
        ushort port = FreeTcpPort();
        Configure(host.StartInfo, database, directory, port);
        host.OutputDataReceived += (_, e) => Record(e.Data);
        host.ErrorDataReceived += (_, e) => Record(e.Data);
        _ = host.Start();
        try
        {
            host.BeginOutputReadLine();
            host.BeginErrorReadLine();
            await Task.WhenAny(ready.Task, host.WaitForExitAsync()).WaitAsync(s_timeout).ConfigureAwait(true);
            ready.Task.IsCompleted.Should().BeTrue("the host must start; its log:\n{0}", string.Join('\n', log));

            (Guid reporterAccount, Guid targetAccount) = await PlayAsync(port).ConfigureAwait(true);

            _ = await Eventually.HoldsAsync(() => Reports().Length >= 2, pauseMilliseconds: 50).ConfigureAwait(true);
            Reports().Length.Should().BeGreaterThanOrEqualTo(2, "two reports are logged; the log:\n{0}", string.Join('\n', log));

            foreach (string report in Reports())
            {
                report.Should().Contain($"ReporterAccount={reporterAccount}").And.Contain($"TargetAccount={targetAccount}")
                    .And.Contain("Whisper] a private insult").And.Contain("Nearby] something said aloud");
            }
        }
        finally
        {
            if (!host.HasExited)
            {
                host.Kill(entireProcessTree: true);
                await host.WaitForExitAsync().ConfigureAwait(true);
            }

            Directory.Delete(directory, recursive: true);
        }

        string[] Reports() => [.. log.Where(line => line.Contains("[Report]", StringComparison.Ordinal))];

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

    private static async Task<(Guid Reporter, Guid Target)> PlayAsync(ushort port)
    {
        using TcpSession reporter = await ConnectAsync(port).ConfigureAwait(true);
        Guid reporterAccount = await EnterAsync(reporter, "reporter").ConfigureAwait(true);
        using TcpSession target = await ConnectAsync(port).ConfigureAwait(true);
        Guid targetAccount = await EnterAsync(target, "rudeone").ConfigureAwait(true);

        TaskCompletionSource echoed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using IDisposable subscription = target.On<ChatMessageEvent>(message =>
        {
            if (message.Channel == ChatChannel.Nearby)
            {
                _ = echoed.TrySetResult();
            }
        });
        using (SendChatLine whisper = new() { Channel = ChatChannel.Whisper, TargetName = "reporter", Text = "a private insult" })
        {
            await target.SendAsync(whisper, encrypt: true).ConfigureAwait(true);
        }

        using (SendChatLine aloud = new() { Channel = ChatChannel.Nearby, Text = "something said aloud" })
        {
            await target.SendAsync(aloud, encrypt: true).ConfigureAwait(true);
        }

        await echoed.Task.WaitAsync(s_timeout).ConfigureAwait(true);
        (await ReportAsync(reporter).ConfigureAwait(true)).Should().Be(CommandFeedbackCode.ReportSent);

        await target.DisconnectAsync().ConfigureAwait(true);
        (await ReportAsync(reporter).ConfigureAwait(true)).Should().Be(CommandFeedbackCode.ReportSent);
        return (reporterAccount, targetAccount);
    }

    private static async Task<CommandFeedbackCode> ReportAsync(TcpSession tcp)
    {
        using RunCommandLine command = new() { Text = "/report rudeone says rude things" };
        using CommandFeedbackEvent feedback = await tcp.RequestAsync<CommandFeedbackEvent>(command, s_request).ConfigureAwait(true);
        return feedback.Code;
    }

    private static async Task<Guid> EnterAsync(TcpSession tcp, string name)
    {
        Guid accountId;
        using (RegisterAccount register = new() { Username = name, Password = "password123", ClientProtocolVersion = WireProtocol.Version })
        {
            using SignInResultEvent account = await tcp.RequestAsync<SignInResultEvent>(register, s_request).ConfigureAwait(true);
            account.Status.Should().Be(AuthStatus.Ok);
            accountId = account.AccountId;
        }

        using (CreateCharacter create = new() { CharacterName = name, RaceId = 1, BodyType = 0, AppearanceOptions = [0, 0, 0, 0] })
        {
            using MutationResultEvent created = await tcp.RequestAsync<MutationResultEvent>(create, s_request).ConfigureAwait(true);
            created.Status.Should().Be(OpStatus.Ok);
        }

        Guid characterId = Guid.Empty;
        using (ListCharacters list = new())
        {
            await foreach (ListCharactersReply summary in tcp.StreamAsync<ListCharactersReply>(list, s_request).ConfigureAwait(true))
            {
                if (summary.IsTerminator || summary.CharacterId == Guid.Empty)
                {
                    break;
                }

                characterId = summary.CharacterId;
            }
        }

        using SelectCharacter select = new() { CharacterId = characterId, AppearanceOptions = [] };
        using SelectCharacterReply entered = await tcp.RequestAsync<SelectCharacterReply>(select, s_request).ConfigureAwait(true);
        entered.Status.Should().Be(OpStatus.Ok);
        return accountId;
    }

    private static async Task<TcpSession> ConnectAsync(ushort port)
    {
        TransportOptions options = new()
        {
            Address = "127.0.0.1",
            Port = port,
            AllowTofu = true,
            PersistTofuKey = false,
            EncryptRequestsByDefault = true,
        };
        using CancellationTokenSource deadline = new(s_timeout);
        while (true)
        {
            TcpSession tcp = new(options, null);
            try
            {
                _ = await tcp.ConnectWithResumeAsync("127.0.0.1", port, deadline.Token).ConfigureAwait(true);
                return tcp;
            }
            catch (NetworkException) when (!deadline.IsCancellationRequested)
            {
                // The host logs that it is ready just before it listens.
                await tcp.DisposeAsync().ConfigureAwait(true);
                await Task.Delay(100, deadline.Token).ConfigureAwait(true);
            }
        }
    }

    private static void Configure(ProcessStartInfo start, TestDatabase database, string directory, ushort tcpPort)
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
        start.Environment["CARBON_DB_CONNECTION"] = database.ConnectionString;
        start.Environment["CARBON_CONFIG_DIR"] = RepositoryPaths.ConfigDirectory;
        start.Environment["CARBON_TCP_PORT"] = tcpPort.ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_UDP_PORT"] = FreeUdpPort().ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_WS_PORT"] = "0";
    }

    private static ushort FreeTcpPort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static ushort FreeUdpPort()
    {
        using UdpClient socket = new(new IPEndPoint(IPAddress.Loopback, 0));
        return (ushort)((IPEndPoint)socket.Client.LocalEndPoint!).Port;
    }
}
