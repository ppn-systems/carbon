// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Passwords;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A real client changes its password on a live server and keeps what it needs to reconnect (ADR-127).</summary>
[Collection(LiveHostGroup.Name)]
public sealed class PasswordChangeLiveTests
{
    [Fact]
    public async Task ChangePasswordAsync_ATypedSignIn_ReconnectsWithTheNewPasswordAndGetsANewToken()
    {
        LiveHero hero = await LiveHero.EnterAsync(_ => { }).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable lifetime = hero.ConfigureAwait(true);
        MultiplayerSession client = hero.Client;

        PasswordChangeOutcome outcome = await client.ChangePasswordAsync("password123", "password456", "PLAYER").ConfigureAwait(true);

        outcome.Code.Should().Be(PasswordChangeCode.Ok);
        outcome.Grant.Should().NotBeNull();
        client.Connection.SignIn.Password.Should().Be("password456");
        ushort port = client.Connection.SignIn.Port;
        MultiplayerSession other = Client(port);
        await using ConfiguredAsyncDisposable scope = other.ConfigureAwait(true);
        (await other.LoginAsync("127.0.0.1", port, "player", "password123").ConfigureAwait(true)).Succeeded.Should().BeFalse();
        (await other.LoginWithTokenAsync("127.0.0.1", port, outcome.Grant!.Token).ConfigureAwait(true)).Succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task ChangePasswordAsync_ATokenSignIn_ReconnectsWithTheTokenThatReplacedTheRevokedOne()
    {
        LiveHero hero = await LiveHero.EnterAsync(_ => { }).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable lifetime = hero.ConfigureAwait(true);
        RememberTokenGrant? first = await hero.Client.RequestRememberTokenAsync().ConfigureAwait(true);
        ushort port = hero.Client.Connection.SignIn.Port;
        await hero.Client.LogoutAsync().ConfigureAwait(true);
        MultiplayerSession client = Client(port);
        await using ConfiguredAsyncDisposable scope = client.ConfigureAwait(true);
        (await client.LoginWithTokenAsync("127.0.0.1", port, first!.Token).ConfigureAwait(true)).Succeeded.Should().BeTrue();

        PasswordChangeOutcome outcome = await client.ChangePasswordAsync("password123", string.Empty, rememberedUsername: null).ConfigureAwait(true);

        outcome.Code.Should().Be(PasswordChangeCode.Ok);
        outcome.Grant.Should().NotBeNull();
        client.Connection.SignIn.Token.Should().Be(outcome.Grant!.Token).And.NotBe(first.Token);
        client.Connection.SignIn.Password.Should().BeEmpty();
    }

    [Fact]
    public async Task ChangePasswordAsync_AWrongPassword_ChangesNothingTheClientKeeps()
    {
        LiveHero hero = await LiveHero.EnterAsync(_ => { }).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable lifetime = hero.ConfigureAwait(true);

        PasswordChangeOutcome outcome = await hero.Client.ChangePasswordAsync("not-it-at-all", "password456", "player").ConfigureAwait(true);

        outcome.Should().Be(new PasswordChangeOutcome(PasswordChangeCode.WrongPassword));
        hero.Client.Connection.SignIn.Password.Should().Be("password123");
    }

    private static MultiplayerSession Client(ushort port) =>
        new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = port }, new PathOptions());
}
