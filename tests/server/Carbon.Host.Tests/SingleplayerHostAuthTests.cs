// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.Identity;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Handlers.Identity;
using Carbon.Host.Composition;
using Carbon.Host.Lifecycle;
using Carbon.Infrastructure.Configuration;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Memory.Objects;
using NSubstitute;
using Xunit;
using Carbon.Abstractions.Session;

namespace Carbon.Host.Tests;

/// <summary>
/// Singleplayer integrated local host security, auto-provisioning, loopback isolation, and parent watchdog tests (ADR-064).
/// </summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class SingleplayerHostAuthTests
{
    private const string EphemeralSecret = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";

    [Fact]
    public async Task Singleplayer_AutoProvisionsLocalAccountOnFirstLoginAndReusesOnSecond()
    {
        AccountRecord? stored = null;
        IAccountStore accounts = Substitute.For<IAccountStore>();
        accounts.FindByUsernameAsync("LOCAL", Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(stored));
        accounts.FindStoredByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(stored));
        accounts.TryCreateAsync(Arg.Any<AccountRecord>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                stored = call.Arg<AccountRecord>();
                return Task.FromResult(true);
            });

        using TestAccounts auth = new(
            accounts,
            Substitute.For<ICharacterStore>(),
            Substitute.For<IPasswordHasher>(),
            singleplayer: new SingleplayerAuthOptions(true, EphemeralSecret));

        AuthOutcome first = await auth.SignIn.LoginAsync("local", EphemeralSecret, WireProtocol.Version, "127.0.0.1").ConfigureAwait(true);
        AuthOutcome second = await auth.SignIn.LoginAsync("local", EphemeralSecret, WireProtocol.Version, "127.0.0.1").ConfigureAwait(true);

        first.Status.Should().Be(AuthStatus.Ok);
        first.AccountId.Should().NotBeEmpty();
        second.Status.Should().Be(AuthStatus.Ok);
        second.AccountId.Should().Be(first.AccountId);
        stored.Should().NotBeNull();
        stored!.Username.Should().Be("local");
    }

    [Theory]
    [InlineData("local", "WRONG_SECRET")]
    [InlineData("otheruser", EphemeralSecret)]
    [InlineData("", EphemeralSecret)]
    public async Task Singleplayer_RejectsWrongSecretOrUsername(string username, string secret)
    {
        IAccountStore accounts = Substitute.For<IAccountStore>();
        using TestAccounts auth = new(
            accounts,
            Substitute.For<ICharacterStore>(),
            Substitute.For<IPasswordHasher>(),
            singleplayer: new SingleplayerAuthOptions(true, EphemeralSecret));

        AuthOutcome outcome = await auth.SignIn.LoginAsync(username, secret, WireProtocol.Version, "127.0.0.1").ConfigureAwait(true);

        outcome.Status.Should().Be(AuthStatus.InvalidCredentials);
        await accounts.DidNotReceiveWithAnyArgs().TryCreateAsync(default!, default).ConfigureAwait(true);
    }

    [Fact]
    public async Task Singleplayer_DisablesPublicRegisterAndTokenSignIn()
    {
        using TestAccounts auth = new(
            Substitute.For<IAccountStore>(),
            Substitute.For<ICharacterStore>(),
            Substitute.For<IPasswordHasher>(),
            singleplayer: new SingleplayerAuthOptions(true, EphemeralSecret));

        AuthOutcome reg = await auth.Registration.RegisterAsync("adventurer", "SecretPass123", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
        AuthOutcome token = await auth.SignIn.LoginWithRememberTokenAsync(new Bytes32(new byte[32]), WireProtocol.Version).ConfigureAwait(true);

        reg.Status.Should().Be(AuthStatus.InvalidCredentials);
        token.Status.Should().Be(AuthStatus.InvalidCredentials);
    }

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("::1", true)]
    [InlineData("[::1]", true)]
    [InlineData("localhost", true)]
    [InlineData("203.0.113.5", false)]
    [InlineData("192.168.1.10", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void LoopbackRule_IsLoopbackAddress_RecognizesLoopbackOnly(string? address, bool expected) =>
        LoopbackRule.IsLoopbackAddress(address).Should().Be(expected);

    [Fact]
    public async Task SignInHandlers_SingleplayerLoopbackOnly_RejectsExternalAddressBeforeSigningIn()
    {
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            IAccountSignIn signIn = Substitute.For<IAccountSignIn>();
            ISessionTransportRegistry transports = Substitute.For<ISessionTransportRegistry>();
            TestIdentityHandlers handlers = new(
                new AccountServices(signIn, Substitute.For<IRememberTokens>(), Substitute.For<IAccountRegistration>(), Substitute.For<IAccountCharacters>()),
                Substitute.For<IWorldSessionGateway>(),
                transports,
                Substitute.For<IGameConfigStore>(),
                static () => null,
                loopbackOnly: true);

            INetworkEndpoint remoteEndpoint = Substitute.For<INetworkEndpoint>();
            remoteEndpoint.Address.Returns("203.0.113.5");

            IConnection connection = Substitute.For<IConnection>();
            connection.NetworkEndpoint.Returns(remoteEndpoint);

            IPacketSender sender = Substitute.For<IPacketSender>();
            AuthStatus? lastStatus = null;
#pragma warning disable CA2012 // NSubstitute setup returns a fresh ValueTask inside lambda per invocation
            _ = sender.ReplyAsync(Arg.Any<IPacket>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    if (call.ArgAt<IPacket>(0) is AuthResult authResult)
                    {
                        lastStatus = authResult.Status;
                    }

                    return ValueTask.CompletedTask;
                });
#pragma warning restore CA2012

            IPacketContext<AuthLogin> ctx = Substitute.For<IPacketContext<AuthLogin>>();
            using AuthLogin loginPacket = new()
            {
                Username = "local",
                Password = EphemeralSecret,
                ClientProtocolVersion = WireProtocol.Version,
            };
            ctx.Packet.Returns(loginPacket);
            ctx.Connection.Returns(connection);
            ctx.Sender.Returns(sender);
            ctx.CancellationToken.Returns(CancellationToken.None);

            await handlers.SignIn.HandleLoginAsync(ctx).ConfigureAwait(true);

            lastStatus.Should().Be(AuthStatus.InvalidCredentials);
            await signIn.DidNotReceiveWithAnyArgs().LoginAsync(default!, default!, default, default, default).ConfigureAwait(true);
        }
        finally
        {
            PacketRegistry.Configure(null);
        }
    }

    [Fact]
    public void Launch_SingleplayerArgsAndEnv_DisableWebSocketsAndHotReload()
    {
        ServerLaunch launch = LaunchReader.Read(new HostRuntimeOptions(), name => name switch
        {
            "CARBON_SINGLEPLAYER_SECRET" => EphemeralSecret,
            _ => null,
        }, ["--singleplayer", "--parent-pid", "4242"]);

        launch.Singleplayer.Should().NotBeNull();
        launch.Singleplayer!.Secret.Should().Be(EphemeralSecret);
        launch.ParentPid.Should().Be(4242);
        launch.Listeners.WebSocketEnabled.Should().BeFalse();
        launch.Listeners.WebSocketPort.Should().Be(0);
        launch.Content.HotReload.Should().BeFalse();
    }

    [Theory]
    [InlineData("1", "creative", true, GameMode.Creative)]
    [InlineData("0", "survival", false, GameMode.Survival)]
    public void Launch_SingleplayerFlagAlone_KeepsTheVariablesThatDependOnIt(string cheats, string mode, bool allowed, GameMode expected)
    {
        ServerLaunch launch = LaunchReader.Read(new HostRuntimeOptions(), name => name switch
        {
            "CARBON_SINGLEPLAYER_ALLOW_CHEATS" => cheats,
            "CARBON_SINGLEPLAYER_DEFAULT_GAMEMODE" => mode,
            _ => null,
        }, ["--singleplayer"]);

        launch.Singleplayer!.AllowCheats.Should().Be(allowed);
        launch.Singleplayer.GameMode.Should().Be(expected);
    }

    [Fact]
    public void Launch_AFlag_WinsOverTheVariable()
    {
        ServerLaunch launch = LaunchReader.Read(
            new HostRuntimeOptions(),
            name => name == "CARBON_SINGLEPLAYER_ALLOW_CHEATS" ? "0" : null,
            ["--singleplayer", "--allow-cheats"]);

        launch.Singleplayer!.AllowCheats.Should().BeTrue();
    }

    [Fact]
    public async Task ParentProcessWatchdog_CancelsShutdownWhenParentExitsOrStdinCloses()
    {
        using CancellationTokenSource ctsPid = new();
        {
            using ParentProcessWatchdog pidWatchdog = new(12345, stdinReader: null, isProcessAlive: _ => false, ctsPid);
            await Eventually.UntilAsync(() => ctsPid.IsCancellationRequested, "exited parent PID must trigger host shutdown").ConfigureAwait(true);
        }

        using CancellationTokenSource ctsStdin = new();
        using StringReader emptyStdin = new(string.Empty);
        {
            using ParentProcessWatchdog stdinWatchdog = new(parentPid: null, emptyStdin, isProcessAlive: null, ctsStdin);
            await Eventually.UntilAsync(() => ctsStdin.IsCancellationRequested, "EOF on redirected stdin must trigger host shutdown").ConfigureAwait(true);
        }
    }

    [Fact]
    public void ParentProcessWatchdog_WithSynchronizedBlockingStdin_DoesNotBlockConstructor()
    {
        using BlockingEofReader inner = new();
        using TextReader syncStdin = TextReader.Synchronized(inner);
        using CancellationTokenSource cts = new();

        // The constructor runs on a thread of its own, so the check does not wait for a free pool thread.
        ParentProcessWatchdog? created = null;
        Thread constructor = new(() => created = new ParentProcessWatchdog(parentPid: null, syncStdin, isProcessAlive: null, cts))
        {
            IsBackground = true,
        };
        constructor.Start();
        bool returned = constructor.Join(TimeSpan.FromSeconds(30));
        if (!returned)
        {
            inner.ReleaseEof(); // let the blocked thread go before the readers are disposed
        }

        returned.Should().BeTrue("the constructor must not read stdin on the caller's thread");
        using ParentProcessWatchdog watchdog = created!;
        cts.IsCancellationRequested.Should().BeFalse("open stdin must not cancel host shutdown");

        inner.ReleaseEof();
        cts.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(30)).Should().BeTrue("EOF on synchronized stdin must trigger host shutdown");
    }

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("localhost", true)]
    [InlineData(" [::1] ", true)]
    [InlineData("::1%1", true)]
    [InlineData("fe80::1%eth0", false)]
    [InlineData("203.0.113.10", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void LoopbackRule_IsLoopbackAddress_HandlesIpv4Ipv6ZonesAndInvalidInputs(string raw, bool expected) =>
        LoopbackRule.IsLoopbackAddress(raw).Should().Be(expected);

    [Fact]
    public async Task Singleplayer_SupportsSecretsOver256Bytes()
    {
        string longSecret = new('K', 320);
        AccountRecord? stored = null;
        IAccountStore accounts = Substitute.For<IAccountStore>();
        accounts.FindByUsernameAsync("LOCAL", Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(stored));
        accounts.FindStoredByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(stored));
        accounts.TryCreateAsync(Arg.Any<AccountRecord>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            stored = call.Arg<AccountRecord>();
            return Task.FromResult(true);
        });

        using TestAccounts auth = new(
            accounts,
            Substitute.For<ICharacterStore>(),
            Substitute.For<IPasswordHasher>(),
            singleplayer: new SingleplayerAuthOptions(true, longSecret));

        AuthOutcome ok = await auth.SignIn.LoginAsync("local", longSecret, WireProtocol.Version, "::1").ConfigureAwait(true);
        AuthOutcome wrong = await auth.SignIn.LoginAsync("local", longSecret + "!", WireProtocol.Version, "::1").ConfigureAwait(true);

        ok.Status.Should().Be(AuthStatus.Ok);
        wrong.Status.Should().Be(AuthStatus.InvalidCredentials);
    }

    [Fact]
    public async Task Singleplayer_DeniesRememberTokenIssueAndParentWatchdogDisposeIsIdempotent()
    {
        InMemoryRememberTokenStore tokens = new();
        using TestAccounts auth = new(
            Substitute.For<IAccountStore>(),
            Substitute.For<ICharacterStore>(),
            Substitute.For<IPasswordHasher>(),
            rememberTokens: tokens,
            singleplayer: new SingleplayerAuthOptions(true, EphemeralSecret));

        RememberTokenIssue issued = await auth.RememberTokens.IssueAsync(Guid.NewGuid()).ConfigureAwait(true);
        issued.Token.IsZero.Should().BeTrue();
        tokens.Count.Should().Be(0, "a singleplayer host keeps no token");

        using CancellationTokenSource cts = new();
        using ParentProcessWatchdog watchdog = new(Environment.ProcessId, stdinReader: null, isProcessAlive: _ => true, cts);
        watchdog.Dispose();
        watchdog.Dispose();
        cts.IsCancellationRequested.Should().BeFalse();
    }

    [Fact]
    public void Launch_Singleplayer_KeepsItsFieldsAndNeverPrintsTheSecrets()
    {
        ServerLaunch launch = LaunchReader.Read(
            new HostRuntimeOptions(),
            name => name switch
            {
                "CARBON_SINGLEPLAYER_SECRET" => EphemeralSecret,
                "CARBON_DB_CONNECTION" => "Data Source=a.db;Password=hidden-word",
                _ => null,
            },
            ["--singleplayer", "--parent-pid=4321"]);

        launch.Singleplayer!.Secret.Should().Be(EphemeralSecret);
        launch.ParentPid.Should().Be(4321);
        launch.Listeners.WebSocketEnabled.Should().BeFalse();
        launch.Listeners.WebSocketPort.Should().Be(0);
        launch.ToString().Should().NotContain(EphemeralSecret).And.NotContain("hidden-word");
    }

    private sealed class BlockingEofReader : TextReader
    {
        private readonly ManualResetEventSlim _eof = new(false);

        public void ReleaseEof() => _eof.Set();

        public override string? ReadLine()
        {
            _eof.Wait();
            return null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _eof.Set();
                _eof.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
