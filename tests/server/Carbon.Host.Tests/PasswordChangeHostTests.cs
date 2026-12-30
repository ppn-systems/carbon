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
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Passwords;
using Carbon.Contracts.Identity.Passwords.C2S;
using Carbon.Contracts.Identity.Passwords.S2C;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Contracts.Identity.Tokens.C2S;
using Carbon.Contracts.Identity.Tokens.S2C;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Commands.C2S;
using Carbon.Contracts.Social.Commands.S2C;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Exceptions;
using Nalix.Abstractions.Primitives;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A password change over the wire of the real host: which connections stay signed in (ADR-127 D5 to D7).</summary>
public sealed class PasswordChangeHostTests
{
    private const string Name = "passwordowner";
    private const string Owner = "serverowner";
    private const string Old = "old-password";
    private const string New = "new-password";

    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(60);

    private static readonly RequestOptions s_request =
        RequestOptions.Default.WithTimeout(15_000).WithEncrypt(true).WithFailOnDirective(true);

    [Fact]
    public async Task PasswordChange_ClosesEveryOtherSessionAndLeavesNoWayBackIn()
    {
        string written = await OnRealHostAsync(PlayAsync).ConfigureAwait(true);

        written.Should().Contain("password_changed").And.NotContain(Old).And.NotContain(New);
    }

    [Fact]
    public async Task Resume_OfAnOpenConnection_TakesNothingOver() =>
        _ = await OnRealHostAsync(async port =>
        {
            using TcpSession first = await RegisterAsync(port, Name).ConfigureAwait(true);

            // A copy: the handshake of the second session must not rewrite the keys the first one talks with.
            SessionState copied = new() { SessionToken = first.State.SessionToken, Secret = first.State.Secret };
            using TcpSession second = new(Options(port), copied);
            bool wasResumed = await second.ConnectWithResumeAsync("127.0.0.1", port, CancellationToken.None).ConfigureAwait(true);

            wasResumed.Should().BeFalse("the server keeps no session to hand over");
            (await IsSignedInAsync(second).ConfigureAwait(true)).Should().BeFalse("the new connection signed in nowhere");
            (await IsSignedInAsync(first).ConfigureAwait(true)).Should().BeTrue("the open connection keeps its own sign-in");
        }).ConfigureAwait(true);

    [Fact]
    public async Task Owner_SignsInWithTheFileOfAnEmptyDatabaseAndStopEndsTheServerCleanly()
    {
        string password = string.Empty;

        string written = await OnRealHostAsync(async (port, directory, host) =>
        {
            password = OwnerPassword(directory);
            using TcpSession stranger = await ConnectAsync(port).ConfigureAwait(true);
            using (RegisterAccount taken = new() { Username = Owner, Password = Old, ClientProtocolVersion = WireProtocol.Version })
            {
                using SignInReply refused = await stranger.RequestAsync<SignInReply>(taken, s_request).ConfigureAwait(true);
                refused.Status.Should().Be(AuthStatus.AccountExists);
            }

            using TcpSession owner = await SignInAsOwnerAsync(port, directory).ConfigureAwait(true);
            using RunCommandLine stop = new() { Text = "/stop" };
            using CommandFeedbackEvent answer = await owner.RequestAsync<CommandFeedbackEvent>(stop, s_request).ConfigureAwait(true);
            answer.Code.Should().Be(CommandFeedbackCode.ServerStopping, "the answer comes before the connections close");

            await host.WaitForExitAsync().WaitAsync(s_timeout).ConfigureAwait(true);
            host.ExitCode.Should().Be(0);
            Directory.GetFiles(directory, "owner-*.txt", SearchOption.AllDirectories).Should().ContainSingle();
        }).ConfigureAwait(true);

        written.Should().Contain("Created owner account").And.Contain($"Owner accounts: {Owner}.").And.NotContain(password);
    }

    private static string OwnerPassword(string directory) =>
        File.ReadAllText(Directory.GetFiles(directory, $"owner-{Owner}.txt", SearchOption.AllDirectories).Should().ContainSingle().Which).Trim();

    private static async Task<TcpSession> SignInAsOwnerAsync(ushort port, string directory)
    {
        TcpSession tcp = await ConnectAsync(port).ConfigureAwait(true);
        using SignIn login = new() { Username = Owner, Password = OwnerPassword(directory), ClientProtocolVersion = WireProtocol.Version };
        using SignInReply account = await tcp.RequestAsync<SignInReply>(login, s_request).ConfigureAwait(true);
        account.Status.Should().Be(AuthStatus.Ok);
        return tcp;
    }

    private static async Task<TcpSession> RegisterAsync(ushort port, string name)
    {
        TcpSession tcp = await ConnectAsync(port).ConfigureAwait(true);
        using RegisterAccount register = new() { Username = name, Password = Old, ClientProtocolVersion = WireProtocol.Version };
        using SignInReply account = await tcp.RequestAsync<SignInReply>(register, s_request).ConfigureAwait(true);
        account.Status.Should().Be(AuthStatus.Ok);
        return tcp;
    }

    private static Task<string> OnRealHostAsync(Func<ushort, Task> play) => OnRealHostAsync((port, _, _) => play(port));

    private static async Task<string> OnRealHostAsync(Func<ushort, string, Process, Task> play)
    {
        using TestDatabase database = TestDatabase.Create();
        string directory = Directory.CreateTempSubdirectory("carbon-password-").FullName;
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

            await play(port, directory, host).ConfigureAwait(true);
            return string.Join('\n', log);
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

    private static async Task PlayAsync(ushort port)
    {
        using TcpSession changer = await ConnectAsync(port).ConfigureAwait(true);
        using (RegisterAccount register = new() { Username = Name, Password = Old, ClientProtocolVersion = WireProtocol.Version })
        {
            using SignInReply account = await changer.RequestAsync<SignInReply>(register, s_request).ConfigureAwait(true);
            account.Status.Should().Be(AuthStatus.Ok);
        }

        using TcpSession other = await ConnectAsync(port).ConfigureAwait(true);
        (await SignInAsync(other, Old).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
        Bytes32 otherToken = await RequestTokenAsync(other).ConfigureAwait(true);

        // A device whose connection dropped while signed in, holding all it would need to resume it.
        using TcpSession dropped = await ConnectAsync(port).ConfigureAwait(true);
        (await SignInAsync(dropped, Old).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
        SessionState kept = dropped.State;
        await dropped.DisconnectAsync().ConfigureAwait(true);

        (await ChangeAsync(changer, "not-the-password", New).ConfigureAwait(true)).Should().Be(PasswordChangeCode.WrongPassword);
        other.IsConnected.Should().BeTrue();
        (await ChangeAsync(changer, Old, New).ConfigureAwait(true)).Should().Be(PasswordChangeCode.Ok);

        await Eventually.UntilAsync(() => !other.IsConnected, "the other session is closed").ConfigureAwait(true);
        changer.IsConnected.Should().BeTrue();
        _ = (await RequestTokenAsync(changer).ConfigureAwait(true)).IsZero.Should().BeFalse("the device that made the change stays signed in");

        using TcpSession resumed = new(Options(port), kept);
        bool wasResumed = await resumed.ConnectWithResumeAsync("127.0.0.1", port, CancellationToken.None).ConfigureAwait(true);
        wasResumed.Should().BeFalse("the server resumes no transport");
        (await IsSignedInAsync(resumed).ConfigureAwait(true)).Should().BeFalse("the handshake that followed signed in nobody");

        using TcpSession after = await ConnectAsync(port).ConfigureAwait(true);
        using (SignInWithToken byToken = new() { Token = otherToken, ClientProtocolVersion = WireProtocol.Version })
        {
            using SignInReply refused = await after.RequestAsync<SignInReply>(byToken, s_request).ConfigureAwait(true);
            refused.Status.Should().Be(AuthStatus.InvalidCredentials);
        }

        (await SignInAsync(after, Old).ConfigureAwait(true)).Should().Be(AuthStatus.InvalidCredentials);
        (await SignInAsync(after, New).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
    }

    private static async Task<AuthStatus> SignInAsync(TcpSession tcp, string password)
    {
        using SignIn login = new() { Username = Name, Password = password, ClientProtocolVersion = WireProtocol.Version };
        using SignInReply result = await tcp.RequestAsync<SignInReply>(login, s_request).ConfigureAwait(true);
        return result.Status;
    }

    private static async Task<Bytes32> RequestTokenAsync(TcpSession tcp)
    {
        using IssueRememberToken request = new();
        using IssueRememberTokenReply result = await tcp.RequestAsync<IssueRememberTokenReply>(request, s_request).ConfigureAwait(true);
        return result.Token;
    }

    private static async Task<bool> IsSignedInAsync(TcpSession tcp)
    {
        using IssueRememberToken request = new();
        try
        {
            using IssueRememberTokenReply result = await tcp.RequestAsync<IssueRememberTokenReply>(request, s_request).ConfigureAwait(true);
            return !result.Token.IsZero;
        }
        catch (RequestRejectedException)
        {
            return false;
        }
    }

    private static async Task<PasswordChangeCode> ChangeAsync(TcpSession tcp, string current, string next)
    {
        using ChangePassword request = new() { CurrentPassword = current, NewPassword = next };
        using ChangePasswordReply result = await tcp.RequestAsync<ChangePasswordReply>(request, s_request).ConfigureAwait(true);
        return result.Code;
    }

    private static TransportOptions Options(ushort port) => new()
    {
        Address = "127.0.0.1",
        Port = port,
        AllowTofu = true,
        PersistTofuKey = false,
        EncryptRequestsByDefault = true,
        ResumeEnabled = true,
        ResumeFallbackToHandshake = true,
    };

    /// <summary>Connects, retrying while the listener starts: the host logs that it is ready just before it listens.</summary>
    private static async Task<TcpSession> ConnectAsync(ushort port)
    {
        using CancellationTokenSource deadline = new(s_timeout);
        while (true)
        {
            TcpSession tcp = new(Options(port), null);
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

    private static void Configure(ProcessStartInfo start, TestDatabase database, string directory, ushort tcpPort)
    {
        database.Close();
        start.FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Carbon.Host.dll"));
        start.WorkingDirectory = directory;
        start.UseShellExecute = false;
        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;

        // Nalix keeps server.ini and its keys under the user profile.
        start.Environment["NALIX_CONFIG_PATH"] = Path.Combine(directory, "server.ini");
        start.Environment["HOME"] = directory;
        start.Environment["USERPROFILE"] = directory;
        start.Environment["APPDATA"] = directory;
        start.Environment["LOCALAPPDATA"] = directory;
        start.Environment["XDG_CONFIG_HOME"] = directory;
        start.Environment["XDG_DATA_HOME"] = directory;
        start.Environment["CARBON_DB_DIR"] = database.Directory;
        start.Environment["CARBON_CONFIG_DIR"] = RepositoryPaths.ConfigDirectory;
        start.Environment["CARBON_TCP_PORT"] = tcpPort.ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_UDP_PORT"] = FreeUdpPort().ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_WS_PORT"] = "0";
        start.Environment["CARBON_OWNER_ACCOUNTS"] = Owner;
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
