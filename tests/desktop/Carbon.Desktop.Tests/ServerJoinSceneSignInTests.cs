// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Profiles;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a sign-in does to the remembered one, and what the card says after a refused "Continue as".</summary>
public sealed partial class ServerJoinSceneTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PasswordSignIn_WithoutRememberMe_ForgetsTheStoredSignInOnlyOnSuccess(bool succeeds)
    {
        Bytes32 token = this.Remember("magpie");
        _session.CheckProfileStatusAsync("127.0.0.1", 57207, "kestrel", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProfileStatusOutcome(true, ProfileAvailability.Registered)));
        _session.LoginAsync("127.0.0.1", 57207, "kestrel", "secret123", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new AuthenticationOutcome(
                succeeds ? AuthenticationStatus.SignedIn : AuthenticationStatus.Refused, Guid.NewGuid(), "answer")));
        _session.RevokeRememberTokenAsync("127.0.0.1", 57207, token, Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        using ServerJoinScene scene = await this.EnterJoinAsync().ConfigureAwait(true);
        for (int i = 0; i < 8 && scene.Focus != ServerJoinFocus.RememberMe; i++)
        {
            this.PressOn(scene, Key.Tab);
        }

        this.PressOn(scene, Key.Space);
        scene.PasswordField.Text = "secret123";
        this.Click(CenterOf(scene.PrimaryButtonBounds));
        scene.Update(_context, 0.016);
        this.ClearInput();
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);

        (_accounts.LoadForServer("127.0.0.1", 57207) is null).Should().Be(succeeds);
        await _session.Received(succeeds ? 1 : 0).RevokeRememberTokenAsync("127.0.0.1", 57207, token, Arg.Any<CancellationToken>()).ConfigureAwait(true);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task ContinueAs_Refused_ProbesThatNameAndShowsItsCard(bool rejected, bool threw)
    {
        Bytes32 token = this.Remember("magpie");
        _session.CheckProfileStatusAsync("127.0.0.1", 57207, "kestrel", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProfileStatusOutcome(true, ProfileAvailability.Available)));
        _session.CheckProfileStatusAsync("127.0.0.1", 57207, "magpie", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProfileStatusOutcome(true, ProfileAvailability.Registered)));
        _session.LoginWithTokenAsync("127.0.0.1", 57207, token, Arg.Any<CancellationToken>())
            .Returns(threw
                ? Task.FromException<AuthenticationOutcome>(new InvalidOperationException("link lost"))
                : Task.FromResult(new AuthenticationOutcome(
                    rejected ? AuthenticationStatus.InvalidCredentials : AuthenticationStatus.Refused, Reason: "no entry")));
        using ServerJoinScene scene = await this.EnterJoinAsync().ConfigureAwait(true);
        scene.Mode.Should().Be(ServerJoinMode.Register, "nobody has registered kestrel");
        for (int i = 0; i < 12 && scene.Focus != ServerJoinFocus.Continue; i++)
        {
            this.PressOn(scene, Key.Tab);
        }

        this.PressOn(scene, Key.Enter);
        for (int i = 0; i < 3; i++)
        {
            await Task.WhenAny(scene.PendingTask).ConfigureAwait(true);
            scene.Update(_context, 0.016);
        }

        await _session.Received(1).CheckProfileStatusAsync("127.0.0.1", 57207, "magpie", Arg.Any<CancellationToken>()).ConfigureAwait(true);
        scene.Mode.Should().Be(ServerJoinMode.Login, "magpie is registered");
        scene.Status.Message.Should().Be(
            threw ? GameText.Get("login.status.auth_error") : rejected ? GameText.Get("login.status.remembered_expired")
                : GameText.Format("auth.error_status", new TextArg("status", "no entry")));
    }

    private Bytes32 Remember(string name)
    {
        byte[] bytes = new byte[32];
        bytes[0] = 7;
        Bytes32 token = new(bytes);
        _accounts.Save(new RememberedAccount(name, "127.0.0.1", 57207, token, ManualClock.DefaultStart.AddDays(7)));
        return token;
    }

    private async Task<ServerJoinScene> EnterJoinAsync()
    {
        ServerJoinScene scene = new(_flow);
        scene.Enter(_context);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);
        scene.Update(_context, 0.016); // settle layout for the card
        return scene;
    }
}
