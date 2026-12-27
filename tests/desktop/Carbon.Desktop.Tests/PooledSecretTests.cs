// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Passwords.C2S;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Identity.Tokens.C2S;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Identity;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Nalix.Codec.DataFrames;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The client wipes the password or token of a pooled request before the request goes back, whether it was answered, refused or
/// never sent. The pool is the process's, so this runs alone.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class PooledSecretTests
{
    [Fact]
    public async Task RequestsThatCarriedASecret_AreWipedByTheClientBeforeTheyGoBack()
    {
        LiveHero hero = await LiveHero.EnterAsync(_ => { }).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable lifetime = hero.ConfigureAwait(true);
        ushort port = hero.Client.Connection.SignIn.Port;
        MultiplayerSession stranger = new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = port }, new PathOptions());
        await using ConfiguredAsyncDisposable scope = stranger.ConfigureAwait(true);
        MultiplayerSession remembered = new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = port }, new PathOptions());
        await using ConfiguredAsyncDisposable other = remembered.ConfigureAwait(true);
        SecretWatchingPool pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            pool.Watch();
            (await stranger.LoginAsync("127.0.0.1", port, "player", "wrong-password").ConfigureAwait(true)).Succeeded.Should().BeFalse();
            (await stranger.RegisterAsync("127.0.0.1", port, "newcomer", "password123").ConfigureAwait(true)).Succeeded.Should().BeTrue();
            RememberTokenGrant grant = (await hero.Client.RequestRememberTokenAsync().ConfigureAwait(true))!;
            (await remembered.LoginWithTokenAsync("127.0.0.1", port, grant.Token).ConfigureAwait(true)).Succeeded.Should().BeTrue();
            await remembered.RevokeRememberTokenAsync("127.0.0.1", port, grant.Token).ConfigureAwait(true);
            (await hero.Client.ChangePasswordAsync("not-it-at-all", "password456", "player").ConfigureAwait(true)).Code.Should().NotBeNull();
            (await hero.Client.ChangePasswordAsync("password123", "password456", "player").ConfigureAwait(true)).Code.Should().NotBeNull();

            // A link that is not open: the requests are built and then fail to go out.
            using TcpSession closed = new(new TransportOptions { Address = "127.0.0.1", Port = port });
            Func<Task> login = () => SignInRequests.WithPasswordAsync(closed, RequestOptions.Default, "player", "password123", CancellationToken.None);
            Func<Task> register = () => new NewAccountSignIn("latecomer", "password123").AskAsync(closed, RequestOptions.Default, CancellationToken.None);
            Func<Task> token = () => SignInRequests.WithTokenAsync(closed, RequestOptions.Default, grant.Token, CancellationToken.None);
            _ = await login.Should().ThrowAsync<Exception>().ConfigureAwait(true);
            _ = await register.Should().ThrowAsync<Exception>().ConfigureAwait(true);
            _ = await token.Should().ThrowAsync<Exception>().ConfigureAwait(true);
            using CancellationTokenSource gone = new();
            await gone.CancelAsync().ConfigureAwait(true);
            Func<Task> change = () => hero.Client.ChangePasswordAsync("password456", "password789", "player", gone.Token);
            _ = await change.Should().ThrowAsync<OperationCanceledException>().ConfigureAwait(true);
        }
        finally
        {
            PacketRegistry.Configure(null);
        }

        pool.Returned.Should().Equal(
            (typeof(AuthLogin), string.Empty),
            (typeof(AuthRegister), string.Empty),
            (typeof(TokenSignInRequest), string.Empty),
            (typeof(RememberTokenRevoke), string.Empty),
            (typeof(PasswordChangeRequest), string.Empty),
            (typeof(PasswordChangeRequest), string.Empty),
            (typeof(AuthLogin), string.Empty),
            (typeof(AuthRegister), string.Empty),
            (typeof(TokenSignInRequest), string.Empty),
            (typeof(PasswordChangeRequest), string.Empty));
    }
}
