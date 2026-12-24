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
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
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
[Collection(PacketRegistryTestGroup.Name)]
public sealed class PasswordChangeHostTests
{
    private const string Name = "passwordowner";
    private const string Old = "old-password";
    private const string New = "new-password";

    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(60);

    private static readonly RequestOptions s_request =
        RequestOptions.Default.WithTimeout(15_000).WithEncrypt(true).WithFailOnDirective(true);

    [Fact]
    public async Task PasswordChange_ClosesEveryOtherSessionAndLeavesNoWayBackIn()
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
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

            await PlayAsync(port).ConfigureAwait(true);

            string written = string.Join('\n', log);
            written.Should().Contain("password_changed").And.NotContain(Old).And.NotContain(New);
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
        using (AuthRegister register = new() { Username = Name, Password = Old, ClientProtocolVersion = WireProtocol.Version })
        {
            using AuthResult account = await changer.RequestAsync<AuthResult>(register, s_request).ConfigureAwait(true);
            account.Status.Should().Be(AuthStatus.Ok);
        }

        using TcpSession other = await ConnectAsync(port).ConfigureAwait(true);
        (await SignInAsync(other, Old).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
        Bytes32 otherToken = await RequestTokenAsync(other).ConfigureAwait(true);

        // A device whose connection dropped while signed in: the server keeps its session for a resume.
        using TcpSession dropped = await ConnectAsync(port).ConfigureAwait(true);
        (await SignInAsync(dropped, Old).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
        SessionState kept = dropped.State;
        await dropped.DisconnectAsync().ConfigureAwait(true);

        (await ChangeAsync(changer, "not-the-password", New).ConfigureAwait(true)).Should().Be(PasswordChangeCode.WrongPassword);
        other.IsConnected.Should().BeTrue();
        (await ChangeAsync(changer, Old, New).ConfigureAwait(true)).Should().Be(PasswordChangeCode.Ok);

        await UntilAsync(() => !other.IsConnected, "the other session is closed").ConfigureAwait(true);
        changer.IsConnected.Should().BeTrue();
        _ = (await RequestTokenAsync(changer).ConfigureAwait(true)).IsZero.Should().BeFalse("the device that made the change stays signed in");

        using TcpSession resumed = new(Options(port), kept);
        bool wasResumed = await resumed.ConnectWithResumeAsync("127.0.0.1", port, CancellationToken.None).ConfigureAwait(true);
        wasResumed.Should().BeTrue("the check below is about a resumed connection");
        (await IsSignedInAsync(resumed).ConfigureAwait(true)).Should().BeFalse("a resumed connection is not signed in");

        using TcpSession after = await ConnectAsync(port).ConfigureAwait(true);
        using (TokenSignInRequest byToken = new() { Token = otherToken, ClientProtocolVersion = WireProtocol.Version })
        {
            using AuthResult refused = await after.RequestAsync<AuthResult>(byToken, s_request).ConfigureAwait(true);
            refused.Status.Should().Be(AuthStatus.InvalidCredentials);
        }

        (await SignInAsync(after, Old).ConfigureAwait(true)).Should().Be(AuthStatus.InvalidCredentials);
        (await SignInAsync(after, New).ConfigureAwait(true)).Should().Be(AuthStatus.Ok);
    }

    private static async Task<AuthStatus> SignInAsync(TcpSession tcp, string password)
    {
        using AuthLogin login = new() { Username = Name, Password = password, ClientProtocolVersion = WireProtocol.Version };
        using AuthResult result = await tcp.RequestAsync<AuthResult>(login, s_request).ConfigureAwait(true);
        return result.Status;
    }

    private static async Task<Bytes32> RequestTokenAsync(TcpSession tcp)
    {
        using RememberTokenRequest request = new();
        using RememberTokenResult result = await tcp.RequestAsync<RememberTokenResult>(request, s_request).ConfigureAwait(true);
        return result.Token;
    }

    // Asks more than once: the first frames a resumed connection sends can fall in the replay window and go unanswered.
    private static async Task<bool> IsSignedInAsync(TcpSession tcp)
    {
        RequestOptions once = s_request.WithTimeout(2_000);
        for (int attempt = 0; attempt < 8; attempt++)
        {
            using RememberTokenRequest request = new();
            try
            {
                using RememberTokenResult result = await tcp.RequestAsync<RememberTokenResult>(request, once).ConfigureAwait(true);
                return !result.Token.IsZero;
            }
            catch (RequestRejectedException)
            {
                return false;
            }
            catch (TimeoutException)
            {
                // Ask again.
            }
        }

        throw new TimeoutException("The resumed connection answered nothing.");
    }

    private static async Task<PasswordChangeCode> ChangeAsync(TcpSession tcp, string current, string next)
    {
        using PasswordChangeRequest request = new() { CurrentPassword = current, NewPassword = next };
        using PasswordChangeResult result = await tcp.RequestAsync<PasswordChangeResult>(request, s_request).ConfigureAwait(true);
        return result.Code;
    }

    private static async Task UntilAsync(Func<bool> condition, string expected)
    {
        using CancellationTokenSource deadline = new(s_timeout);
        while (!condition())
        {
            deadline.IsCancellationRequested.Should().BeFalse(expected);
            await Task.Delay(50).ConfigureAwait(true);
        }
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
