// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.C2S;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Tests.Live;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using Nalix.Runtime.Options;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What each of the three ways to sign in comes to, what phase it leaves the connection in and what it keeps for a
/// reconnect, against a live server behind a relay of its own.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class SignInRecordTests
{
    private const string Password = "password123";

    private const string Expected = """
        password, no host: InvalidEndpoint account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        new account, no host: InvalidEndpoint account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        token, no host: InvalidEndpoint account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        password, no port: InvalidEndpoint account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        new account, no port: InvalidEndpoint account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        token, no port: InvalidEndpoint account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        password, no name: CredentialsRequired account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        password, no password: CredentialsRequired account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        new account, name too short: UsernameLength account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        new account, name too long: UsernameLength account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        new account, password too short: PasswordLength account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        new account, password too long: PasswordLength account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        token, empty: InvalidCredentials account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        password, right: SignedIn account=yes reason= wait=no | SignedIn up=True | host='127.0.0.1' port=relay user='keeper' password='password123' token=- again=True
        new account, free name: Registered account=yes reason= wait=no | SignedIn up=True | host='127.0.0.1' port=relay user='fresh' password='password123' token=- again=True
        token, right: SignedIn account=yes reason= wait=no | SignedIn up=True | host='127.0.0.1' port=relay user='' password='' token=given again=True
        password, wrong: InvalidCredentials account=no reason= wait=no | Linked up=True | host='' port=0 user='' password='' token=- again=False
        new account, taken name: AccountExists account=no reason= wait=no | Linked up=True | host='' port=0 user='' password='' token=- again=False
        token, unknown: InvalidCredentials account=no reason= wait=no | Linked up=True | host='' port=0 user='' password='' token=- again=False
        password, unreachable: Unreachable account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        new account, unreachable: Unreachable account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        token, unreachable: Unreachable account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        password, cancelled before: cancelled | Offline up=False | host='' port=0 user='' password='' token=- again=False
        new account, cancelled before: cancelled | Offline up=False | host='' port=0 user='' password='' token=- again=False
        token, cancelled before: cancelled | Offline up=False | host='' port=0 user='' password='' token=- again=False
        password, cancelled while waiting: cancelled | Linked up=True | host='' port=0 user='' password='' token=- again=False
        new account, cancelled while waiting: cancelled | Linked up=True | host='' port=0 user='' password='' token=- again=False
        token, cancelled while waiting: cancelled | Linked up=True | host='' port=0 user='' password='' token=- again=False
        password, late answer: Unreachable account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        new account, late answer: Unreachable account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False
        token, late answer: Unreachable account=no reason= wait=no | Offline up=False | host='' port=0 user='' password='' token=- again=False

        """;

    private const string ExpectedBusy = """
        password, busy: ServerBusy account=no reason= wait=yes | Offline up=False | host='' port=0 user='' password='' token=- again=False
        new account, busy: ServerBusy account=no reason= wait=yes | Offline up=False | host='' port=0 user='' password='' token=- again=False
        token, busy: ServerBusy account=no reason= wait=yes | Offline up=False | host='' port=0 user='' password='' token=- again=False

        """;

    private static readonly Bytes32 s_unknown = new([.. new byte[31], 9]);

    [Fact]
    public async Task SigningIn_ComesToWhatItCameTo()
    {
        LiveServer server = await LiveServer.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = server.ConfigureAwait(true);
        LoopbackRelay relay = new("127.0.0.94", server.TcpPort);
        await using ConfiguredAsyncDisposable relaying = relay.ConfigureAwait(true);
        using Recorder record = new(server, relay.Port);

        Bytes32 token = await record.AccountAsync("keeper").ConfigureAwait(true);

        foreach ((string name, string host, ushort port) in new[] { ("no host", " ", relay.Port), ("no port", "127.0.0.1", (ushort)0) })
        {
            await record.CaseAsync($"password, {name}", c => c.LoginAsync(host, port, "keeper", Password)).ConfigureAwait(true);
            await record.CaseAsync($"new account, {name}", c => c.RegisterAsync(host, port, "fresh", Password)).ConfigureAwait(true);
            await record.CaseAsync($"token, {name}", c => c.LoginWithTokenAsync(host, port, token)).ConfigureAwait(true);
        }

        await record.CaseAsync("password, no name", c => c.LoginAsync("127.0.0.1", relay.Port, "  ", Password)).ConfigureAwait(true);
        await record.CaseAsync("password, no password", c => c.LoginAsync("127.0.0.1", relay.Port, "keeper", string.Empty)).ConfigureAwait(true);
        await record.CaseAsync("new account, name too short", c => c.RegisterAsync("127.0.0.1", relay.Port, " a ", Password)).ConfigureAwait(true);
        await record.CaseAsync("new account, name too long", c => c.RegisterAsync("127.0.0.1", relay.Port, new string('a', 25), Password)).ConfigureAwait(true);
        await record.CaseAsync("new account, password too short", c => c.RegisterAsync("127.0.0.1", relay.Port, "fresh", "12345")).ConfigureAwait(true);
        await record.CaseAsync("new account, password too long", c => c.RegisterAsync("127.0.0.1", relay.Port, "fresh", new string('p', 129))).ConfigureAwait(true);
        await record.CaseAsync("token, empty", c => c.LoginWithTokenAsync("127.0.0.1", relay.Port, Bytes32.Zero)).ConfigureAwait(true);

        await record.CaseAsync("password, right", c => c.LoginAsync(" 127.0.0.1 ", relay.Port, " keeper ", Password)).ConfigureAwait(true);
        await record.CaseAsync("new account, free name", c => c.RegisterAsync("127.0.0.1", relay.Port, " fresh ", Password)).ConfigureAwait(true);
        await record.CaseAsync("token, right", c => c.LoginWithTokenAsync("127.0.0.1", relay.Port, token), token).ConfigureAwait(true);
        await record.CaseAsync("password, wrong", c => c.LoginAsync("127.0.0.1", relay.Port, "keeper", "wrong-password")).ConfigureAwait(true);
        await record.CaseAsync("new account, taken name", c => c.RegisterAsync("127.0.0.1", relay.Port, "keeper", Password)).ConfigureAwait(true);
        await record.CaseAsync("token, unknown", c => c.LoginWithTokenAsync("127.0.0.1", relay.Port, s_unknown)).ConfigureAwait(true);

        ushort dead = LiveServer.FreeTcpPort();
        await record.CaseAsync("password, unreachable", c => c.LoginAsync("127.0.0.1", dead, "keeper", Password)).ConfigureAwait(true);
        await record.CaseAsync("new account, unreachable", c => c.RegisterAsync("127.0.0.1", dead, "nobody", Password)).ConfigureAwait(true);
        await record.CaseAsync("token, unreachable", c => c.LoginWithTokenAsync("127.0.0.1", dead, token), token).ConfigureAwait(true);

        using CancellationTokenSource before = new();
        await before.CancelAsync().ConfigureAwait(true);
        await record.CaseAsync("password, cancelled before", c => c.LoginAsync("127.0.0.1", relay.Port, "keeper", Password, before.Token)).ConfigureAwait(true);
        await record.CaseAsync("new account, cancelled before", c => c.RegisterAsync("127.0.0.1", relay.Port, "nobody", Password, before.Token)).ConfigureAwait(true);
        await record.CaseAsync("token, cancelled before", c => c.LoginWithTokenAsync("127.0.0.1", relay.Port, token, before.Token), token).ConfigureAwait(true);

        // The server takes the request and never answers: the caller gives up while it waits.
        server.Sent.Swallows = static type => type == typeof(AuthLogin) || type == typeof(AuthRegister) || type == typeof(TokenSignInRequest);
        await record.CancelledWhileWaitingAsync("password, cancelled while waiting", (c, ct) => c.LoginAsync("127.0.0.1", relay.Port, "keeper", Password, ct)).ConfigureAwait(true);
        await record.CancelledWhileWaitingAsync("new account, cancelled while waiting", (c, ct) => c.RegisterAsync("127.0.0.1", relay.Port, "nobody", Password, ct)).ConfigureAwait(true);
        await record.CancelledWhileWaitingAsync("token, cancelled while waiting", (c, ct) => c.LoginWithTokenAsync("127.0.0.1", relay.Port, token, ct)).ConfigureAwait(true);
        server.Sent.Swallows = null;

        // Answered past the client's deadline; the three wait at once.
        MultiplayerSession[] late = [record.Client(), record.Client(), record.Client()];
        foreach (MultiplayerSession client in late)
        {
            _ = await client.CheckProfileStatusAsync("127.0.0.1", relay.Port, "keeper").ConfigureAwait(true);
        }

        relay.ServerDelay = TimeSpan.FromSeconds(14);
        Task<AuthenticationOutcome> byPassword = late[0].LoginAsync("127.0.0.1", relay.Port, "keeper", Password);
        Task<AuthenticationOutcome> byName = late[1].RegisterAsync("127.0.0.1", relay.Port, "tardy", Password);
        Task<AuthenticationOutcome> byToken = late[2].LoginWithTokenAsync("127.0.0.1", relay.Port, token);
        _ = await Task.WhenAll(byPassword, byName, byToken).ConfigureAwait(true);
        relay.ServerDelay = TimeSpan.Zero;
        record.Line("password, late answer", Recorder.Of(await byPassword.ConfigureAwait(true)), late[0], default);
        record.Line("new account, late answer", Recorder.Of(await byName.ConfigureAwait(true)), late[1], default);
        record.Line("token, late answer", Recorder.Of(await byToken.ConfigureAwait(true)), late[2], token);

        record.Text.Should().Be(Expected);
    }

    [Fact]
    public async Task SigningInAtABusyServer_ComesToWhatItCameTo()
    {
        Action restore = RequestLimits.Apply(new TokenBucketOptions { CapacityTokens = 1, RefillTokensPerSecond = 0.001 });
        try
        {
            LiveServer server = await LiveServer.StartAsync().ConfigureAwait(true);
            await using ConfiguredAsyncDisposable serving = server.ConfigureAwait(true);
            LoopbackRelay relay = new("127.0.0.95", server.TcpPort);
            await using ConfiguredAsyncDisposable relaying = relay.ConfigureAwait(true);
            using Recorder record = new(server, relay.Port);
            _ = await record.Client().CheckProfileStatusAsync("127.0.0.1", relay.Port, "first").ConfigureAwait(true);

            await record.CaseAsync("password, busy", c => c.LoginAsync("127.0.0.1", relay.Port, "keeper", Password)).ConfigureAwait(true);
            await record.CaseAsync("new account, busy", c => c.RegisterAsync("127.0.0.1", relay.Port, "fresh", Password)).ConfigureAwait(true);
            await record.CaseAsync("token, busy", c => c.LoginWithTokenAsync("127.0.0.1", relay.Port, s_unknown)).ConfigureAwait(true);

            record.Text.Should().Be(ExpectedBusy);
        }
        finally
        {
            restore();
        }
    }

    /// <summary>Runs a case on a client of its own and writes down where it left that client.</summary>
    private sealed class Recorder(LiveServer server, ushort relayPort) : IDisposable
    {
        private static readonly FieldInfo s_connection =
            typeof(MultiplayerSession).GetField("_connection", BindingFlags.Instance | BindingFlags.NonPublic)!;

        private readonly List<MultiplayerSession> _clients = [];
        private readonly StringBuilder _text = new();

        public string Text => _text.ToString();

        public MultiplayerSession Client()
        {
            MultiplayerSession client = new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = relayPort }, new PathOptions());
            _clients.Add(client);
            return client;
        }

        public async Task<Bytes32> AccountAsync(string name)
        {
            MultiplayerSession client = this.Client();
            (await client.RegisterAsync("127.0.0.1", relayPort, name, Password).ConfigureAwait(true)).Succeeded.Should().BeTrue();
            return (await client.RequestRememberTokenAsync().ConfigureAwait(true))!.Token;
        }

        public async Task CaseAsync(string name, Func<MultiplayerSession, Task<AuthenticationOutcome>> act, Bytes32 token = default)
        {
            MultiplayerSession client = this.Client();
            string outcome;
            try
            {
                outcome = Of(await act(client).ConfigureAwait(true));
            }
            catch (OperationCanceledException)
            {
                outcome = "cancelled";
            }

            this.Line(name, outcome, client, token);
        }

        public async Task CancelledWhileWaitingAsync(string name, Func<MultiplayerSession, CancellationToken, Task<AuthenticationOutcome>> act)
        {
            using CancellationTokenSource caller = new();
            server.Sent.Arrives = async context =>
            {
                if (context.Packet is AuthLogin or AuthRegister or TokenSignInRequest)
                {
                    await caller.CancelAsync().ConfigureAwait(false);
                }
            };
            await this.CaseAsync(name, c => act(c, caller.Token)).ConfigureAwait(true);
            server.Sent.Arrives = null;
        }

        public static string Of(AuthenticationOutcome outcome) => string.Create(
            CultureInfo.InvariantCulture,
            $"{outcome.Status} account={(outcome.AccountId == Guid.Empty ? "no" : "yes")} reason={outcome.Reason ?? "-"} wait={(outcome.RetryAfter > TimeSpan.Zero ? "yes" : "no")}");

        public void Line(string name, string outcome, MultiplayerSession client, Bytes32 token)
        {
            ServerConnection connection = (ServerConnection)s_connection.GetValue(client)!;
            RememberedSignIn kept = connection.SignIn;
            string port = kept.Port == 0 ? "0" : kept.Port == relayPort ? "relay" : "other";
            string remembered = kept.Token.IsZero ? "-" : kept.Token == token ? "given" : "other";
            _ = _text.Append(CultureInfo.InvariantCulture, $"{name}: {outcome} | {connection.State.Phase} up={connection.IsConnected}")
                .Append(CultureInfo.InvariantCulture, $" | host='{kept.Host}' port={port} user='{kept.Username}' password='{kept.Password}' token={remembered}")
                .Append(CultureInfo.InvariantCulture, $" again={kept.CanReconnect}\n");
        }

        public void Dispose()
        {
            foreach (MultiplayerSession client in _clients)
            {
                client.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }
    }
}
