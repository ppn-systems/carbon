// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Tests.Live;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client waits for a sign-in longer than the server works on it, so a busy server is not called unreachable.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class SlowSignInLiveTests
{
    // Longer than the 5 s the client once waited, shorter than what the server may take (10 s).
    private static readonly TimeSpan s_late = TimeSpan.FromSeconds(6);

    // Longer than the 10 s a silent link is given in a world, shorter than the 12 s a sign-in is waited for.
    private static readonly TimeSpan s_still = TimeSpan.FromSeconds(10.5);

    [Fact]
    public async Task ServerThatAnswersAfterSixSeconds_StillSignsInAndRegisters()
    {
        LiveServer server = await LiveServer.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = server.ConfigureAwait(true);
        LoopbackRelay relay = new("127.0.0.93", server.TcpPort);
        await using ConfiguredAsyncDisposable relaying = relay.ConfigureAwait(true);
        MultiplayerSession typed = Client(relay.Port);
        MultiplayerSession newcomer = Client(relay.Port);
        MultiplayerSession remembered = Client(relay.Port);
        MultiplayerSession keeper = Client(relay.Port);
        await using ConfiguredAsyncDisposable first = typed.ConfigureAwait(true);
        await using ConfiguredAsyncDisposable second = newcomer.ConfigureAwait(true);
        await using ConfiguredAsyncDisposable third = remembered.ConfigureAwait(true);
        await using ConfiguredAsyncDisposable fourth = keeper.ConfigureAwait(true);

        // Two accounts, one of them with a remembered sign-in, and every client connected, while the server is quick.
        // Each sign-in below is of its own account: of two for one account at once, only one is kept.
        (await typed.RegisterAsync("127.0.0.1", relay.Port, "patient", "password123").ConfigureAwait(true)).Succeeded.Should().BeTrue();
        (await keeper.RegisterAsync("127.0.0.1", relay.Port, "keeper", "password123").ConfigureAwait(true)).Succeeded.Should().BeTrue();
        RememberTokenGrant grant = (await keeper.RequestRememberTokenAsync().ConfigureAwait(true))!;
        _ = await newcomer.CheckProfileStatusAsync("127.0.0.1", relay.Port, "newcomer").ConfigureAwait(true);
        _ = await remembered.CheckProfileStatusAsync("127.0.0.1", relay.Port, "keeper").ConfigureAwait(true);
        relay.ServerDelay = s_late;

        Task<AuthenticationOutcome> signIn = typed.LoginAsync("127.0.0.1", relay.Port, "patient", "password123");
        Task<AuthenticationOutcome> registration = newcomer.RegisterAsync("127.0.0.1", relay.Port, "newcomer", "password123");
        Task<AuthenticationOutcome> byToken = remembered.LoginWithTokenAsync("127.0.0.1", relay.Port, grant.Token);

        (await signIn.ConfigureAwait(true)).Status.Should().Be(AuthenticationStatus.SignedIn);
        (await registration.ConfigureAwait(true)).Status.Should().Be(AuthenticationStatus.Registered);
        (await byToken.ConfigureAwait(true)).Status.Should().Be(AuthenticationStatus.SignedIn);
        relay.ServerDelay = TimeSpan.Zero;
    }

    [Fact]
    public async Task LinkThatIsStillDuringSignIn_StillSignsIn()
    {
        LiveServer server = await LiveServer.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = server.ConfigureAwait(true);
        LoopbackRelay relay = new("127.0.0.93", server.TcpPort);
        await using ConfiguredAsyncDisposable relaying = relay.ConfigureAwait(true);
        MultiplayerSession client = Client(relay.Port);
        await using ConfiguredAsyncDisposable closing = client.ConfigureAwait(true);
        _ = await client.CheckProfileStatusAsync("127.0.0.1", relay.Port, "stalled").ConfigureAwait(true);
        relay.HoldServer();

        Task<AuthenticationOutcome> registration = client.RegisterAsync("127.0.0.1", relay.Port, "stalled", "password123");
        await Task.Delay(s_still).ConfigureAwait(true);
        relay.ReleaseServer();

        (await registration.ConfigureAwait(true)).Status.Should().Be(AuthenticationStatus.Registered);
    }

    private static MultiplayerSession Client(ushort port) => new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = port }, new PathOptions());
}
