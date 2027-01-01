// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Profiles;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a click reaches on the join screen (ADR-075): only what is drawn, and Retry whatever was sent before.</summary>
[Collection("GameText")]
public sealed class JoinClickTests : JoinTestsStage
{
    [Fact]
    public void Click_InTheFrameACardAppears_DoesNotReachItsButtons()
    {
        TaskCompletionSource<ProfileStatusOutcome> second = new();
        this.Session.CheckProfileStatusAsync(Host, Port, "kestrel", Arg.Any<CancellationToken>()).Returns(
            Task.FromResult(new ProfileStatusOutcome(true, ProfileAvailability.Registered, string.Empty)), second.Task);
        ServerJoinScene scene = this.Enter();
        this.Settle(scene);
        RectangleF password = scene.PasswordField.Bounds;
        RectangleF changeName = new(password.Right - 104f, password.Y - 66f, 104f, 34f);
        this.TabTo(scene, ServerJoinFocus.ChangeName);
        this.Press(scene, Key.Enter);
        this.Settle(scene);
        this.Press(scene, Key.Enter);
        scene.Mode.Should().Be(ServerJoinMode.Connecting, "the name was sent and the server has not answered");

        second.SetResult(new ProfileStatusOutcome(true, ProfileAvailability.Registered, string.Empty));
        this.Click(scene, changeName);

        scene.Mode.Should().Be(ServerJoinMode.Login, "the button was not drawn when it was clicked");
        this.Click(scene, changeName);
        scene.Mode.Should().Be(ServerJoinMode.ChangeName, "once drawn, it takes the click");
    }

    [Fact]
    public void Retry_AfterAPasswordSignInWhoseWorldEntryFails_TakesAClick()
    {
        Guid hero = Guid.NewGuid();
        this.Probe("kestrel", ProfileAvailability.Registered);
        this.Session.LoginAsync(Host, Port, "kestrel", "secret123", Arg.Any<CancellationToken>())
            .Returns(Answer(AuthenticationStatus.SignedIn));
        this.Session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([new CharacterRosterEntry(hero, "kestrel", 1, 1, 0f, 0f)]));
        this.Session.EnterWorldAsync(hero, Arg.Any<CharacterLook?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult((false, "world full")));
        ServerJoinScene scene = this.Enter();
        this.Settle(scene);
        Type(scene, "secret123");
        this.Click(scene, scene.PrimaryButtonBounds);
        this.Settle(scene);
        scene.Mode.Should().Be(ServerJoinMode.Error);

        this.Click(scene, scene.PrimaryButtonBounds);

        _ = this.Session.Received(2).CheckProfileStatusAsync(Host, Port, "kestrel", Arg.Any<CancellationToken>());
    }
}
