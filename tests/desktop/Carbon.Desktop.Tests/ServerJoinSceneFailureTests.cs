// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A failed or abandoned sign-in on the join screen.</summary>
public sealed partial class ServerJoinSceneTests
{
    [Fact]
    public async Task RememberedToken_FailingForAnotherReason_OffersRetryAndBack()
    {
        Bytes32 token = this.RememberKestrel();
        _session.LoginWithTokenAsync("127.0.0.1", 57207, token, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new AuthenticationOutcome(AuthenticationStatus.ServerClosing)));

        using ServerJoinScene scene = new(_flow);
        scene.Enter(_context);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);

        scene.Mode.Should().Be(ServerJoinMode.Error);
        scene.Status.Message.Should().Be(GameText.Get("auth.server_closing"));
        _accounts.LoadForServer("127.0.0.1", 57207).Should().NotBeNull("the server did not refuse the token");
    }

    [Fact]
    public async Task Back_WhileTheWorldIsBeingEntered_SignsOut()
    {
        Bytes32 token = this.RememberKestrel();
        Guid heroId = Guid.NewGuid();
        TaskCompletionSource<(bool, string)> entering = new();
        _session.LoginWithTokenAsync("127.0.0.1", 57207, token, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new AuthenticationOutcome(AuthenticationStatus.SignedIn, Guid.NewGuid())));
        _session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([new CharacterRosterEntry(heroId, "kestrel", 4, 1, 0f, 0f)]));
        _session.EnterWorldAsync(heroId, Arg.Any<CharacterLook?>(), Arg.Any<CancellationToken>()).Returns(entering.Task);

        using ServerJoinScene scene = new(_flow);
        scene.Enter(_context);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);
        scene.Mode.Should().Be(ServerJoinMode.EnteringWorld);

        bool[] down = new bool[512];
        down[(int)Key.Escape] = true;
        _keyboard = new KeyboardSnapshot(down, new bool[512]);
        scene.Update(_context, 0.016);
        await _session.DidNotReceive().LogoutAsync(Arg.Any<CancellationToken>()).ConfigureAwait(true);
        entering.SetResult((true, "entered"));
        await Eventually.CompletesAsync(_flow.Entrance.Leaving, "the sign-out behind the screen that was left ends").ConfigureAwait(true);

        await _session.Received(1).LogoutAsync(Arg.Any<CancellationToken>()).ConfigureAwait(true);
        _changes.Should().ContainSingle().Which.Should().BeOfType<ServerSelectScene>();
    }

    private Bytes32 RememberKestrel()
    {
        byte[] bytes = new byte[32];
        bytes[0] = 1;
        Bytes32 token = new(bytes);
        _accounts.Save(new RememberedAccount("kestrel", "127.0.0.1", 57207, token, ManualClock.DefaultStart.AddDays(7)));
        return token;
    }
}
