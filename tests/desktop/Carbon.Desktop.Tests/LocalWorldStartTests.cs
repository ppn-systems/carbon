// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Launching;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The start of a local world, without a screen.</summary>
public sealed class LocalWorldStartTests
{
    private static readonly LocalWorldEntry s_world = new("w", "World", 7UL, default, default, "w", "w.db");

    private readonly ILocalWorld _host = Substitute.For<ILocalWorld>();
    private readonly ILocalWorldStore _worlds = Substitute.For<ILocalWorldStore>();
    private readonly IWorldSession _session = QuietWorld.For<IWorldSession>();
    private readonly MenuNotice _notice = new();
    private Task _leaving = Task.CompletedTask;

    public LocalWorldStartTests()
    {
        _host.StartAsync(Arg.Any<LocalWorldEntry>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new LocalWorldEndpoint("127.0.0.1", 59001, 59002, "local", "SECRET")));
        _worlds.TouchLastPlayed(Arg.Any<string>()).Returns(s_world with { Name = "Marked" });
        _session.Races.Returns(TestRaces.Synced());
        _session.LoginAsync(default!, default, default!, default!, default)
            .ReturnsForAnyArgs(Task.FromResult(new AuthenticationOutcome(AuthenticationStatus.SignedIn)));
        _session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([new(Guid.NewGuid(), "adventurer", 1, 1, 0f, 0f)]));
        _session.EnterWorldAsync(default, default, default).ReturnsForAnyArgs(Task.FromResult((true, string.Empty)));
    }

    [Fact]
    public async Task Start_ThatGoesThrough_EntersTheMarkedWorldAndLeavesTheHostRunning()
    {
        using LocalWorldStart start = this.Start();
        start.Phase.Should().Be(LocalStartPhase.StartingHost);

        start.Begin(s_world);
        await Eventually.CompletesAsync(start.Running, "the start of the local world ends").ConfigureAwait(true);
        start.Phase.Should().Be(LocalStartPhase.EnteringWorld, "the outcome is not taken yet");

        start.Take().Should().BeTrue();
        start.Take().Should().BeFalse("an outcome is taken once");
        start.Phase.Should().Be(LocalStartPhase.Entered);
        start.World!.Name.Should().Be("Marked");
        _ = await _host.DidNotReceive().StopAsync().ConfigureAwait(true);
        await _session.DidNotReceiveWithAnyArgs().LogoutAsync(default).ConfigureAwait(true);
    }

    [Fact]
    public async Task Start_WhoseHeroIsRefused_FailsWithTheReasonAndStopsTheHostOnce()
    {
        _session.EnterWorldAsync(default, default, default).ReturnsForAnyArgs(Task.FromResult((false, "The realm is closed.")));

        LocalWorldStart start = await this.EndedAsync().ConfigureAwait(true);

        start.Phase.Should().Be(LocalStartPhase.Failed);
        start.ErrorMessage.Should().Be("The realm is closed.");
        start.World.Should().BeNull();
        _ = await _host.Received(1).StopAsync().ConfigureAwait(true);
        start.Dispose();
    }

    [Fact]
    public async Task Start_WhoseHeroIsRefused_SignsOutBeforeTheHostStops()
    {
        _session.EnterWorldAsync(default, default, default).ReturnsForAnyArgs(Task.FromResult((false, "The realm is closed.")));

        using LocalWorldStart start = await this.EndedAsync().ConfigureAwait(true);

        Received.InOrder(() =>
        {
            _ = _session.LogoutAsync(Arg.Any<CancellationToken>());
            _ = _host.StopAsync();
        });
        await _session.Received(1).LogoutAsync(Arg.Any<CancellationToken>()).ConfigureAwait(true);
    }

    [Fact]
    public async Task Start_WhoseSignOutFails_StopsTheHostAllTheSame()
    {
        _session.EnterWorldAsync(default, default, default).ReturnsForAnyArgs(Task.FromResult((false, "The realm is closed.")));
        _session.LogoutAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new IOException("gone"));

        using LocalWorldStart start = await this.EndedAsync().ConfigureAwait(true);

        start.ErrorMessage.Should().Be("The realm is closed.");
        _ = await _host.Received(1).StopAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task Start_CutOffBeforeTheSignInIsAnswered_SignsOut()
    {
        TaskCompletionSource<AuthenticationOutcome> answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource asked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _session.LoginAsync(default!, default, default!, default!, default).ReturnsForAnyArgs(call =>
        {
            asked.SetResult();
            return answer.Task.WaitAsync(call.Arg<CancellationToken>());
        });
        using LocalWorldStart start = this.Start();
        start.Begin(s_world);
        await Eventually.CompletesAsync(asked.Task, "the question is asked").ConfigureAwait(true);

        start.Cancel();
        await Eventually.CompletesAsync(start.Running, "the start of the local world ends").ConfigureAwait(true);

        await _session.Received(1).LogoutAsync(Arg.Any<CancellationToken>()).ConfigureAwait(true);
        _ = await _host.Received(1).StopAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task Start_WhoseSignInIsRefused_HasNothingToSignOutOf()
    {
        _session.LoginAsync(default!, default, default!, default!, default)
            .ReturnsForAnyArgs(Task.FromResult(new AuthenticationOutcome(AuthenticationStatus.InvalidCredentials)));

        using LocalWorldStart start = await this.EndedAsync().ConfigureAwait(true);

        await _session.DidNotReceiveWithAnyArgs().LogoutAsync(default).ConfigureAwait(true);
        _ = await _host.Received(1).StopAsync().ConfigureAwait(true);
    }

    [Theory]
    [InlineData(typeof(LocalWorldInUseException), "singleplayer.error.world_open")]
    [InlineData(typeof(LocalWorldOutdatedException), "singleplayer.error.world_outdated")]
    [InlineData(typeof(FileNotFoundException), "singleplayer.error.host_missing")]
    [InlineData(typeof(InvalidOperationException), "singleplayer.error.start_failed")]
    public async Task Start_WhoseHostThrows_NamesTheFailureAndStopsTheHostOnce(Type fault, string key)
    {
        _host.StartAsync(Arg.Any<LocalWorldEntry>(), Arg.Any<CancellationToken>())
            .ThrowsAsync((Exception)Activator.CreateInstance(fault)!);

        using LocalWorldStart start = await this.EndedAsync().ConfigureAwait(true);

        start.Phase.Should().Be(LocalStartPhase.Failed);
        start.ErrorMessage.Should().Be(GameText.Get(key));
        _ = await _host.Received(1).StopAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task Start_CancelledWhileItWaitsForTheSignOut_NeverSignsInAndStopsTheHostOnce()
    {
        TaskCompletionSource signingOut = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _leaving = signingOut.Task;
        using LocalWorldStart start = this.Start();
        start.Begin(s_world);

        start.Cancel();
        await Eventually.CompletesAsync(start.Running, "the start of the local world ends").ConfigureAwait(true);

        start.Take().Should().BeFalse("a cancelled start has no outcome");
        start.Phase.Should().Be(LocalStartPhase.StartingHost);
        _ = await _session.DidNotReceiveWithAnyArgs().LoginAsync(default!, default, default!, default!, default).ConfigureAwait(true);
        _ = await _host.Received(1).StopAsync().ConfigureAwait(true);
        signingOut.SetResult();
    }

    [Fact]
    public async Task Start_OfAWorldThatCannotBeMarked_TellsThePlayerAndGoesOn()
    {
        _worlds.TouchLastPlayed(Arg.Any<string>()).Throws(new IOException("full"));

        using LocalWorldStart start = await this.EndedAsync().ConfigureAwait(true);

        start.World.Should().Be(s_world);
        _notice.Take().Should().Be(GameText.Get("singleplayer.status.save_failed"));
    }

    [Fact]
    public void LoadingBar_IsPulledTowardsItsPhaseAndFillsOnceTheWorldIsEntered()
    {
        LoadingBar bar = new();
        for (int i = 0; i < 600; i++)
        {
            bar.Advance(LocalStartPhase.StartingHost, 0.016f);
        }

        bar.Value.Should().Be(0.45f, "it does not pass the target of the phase");
        bar.Advance(LocalStartPhase.Failed, 0.5f);
        bar.Value.Should().Be(0.45f);
        bar.Advance(LocalStartPhase.Entered, 0.1f);
        bar.Value.Should().BeApproximately(0.71f, 0.0001f, "the last phase has a steady step alone");
        bar.Advance(LocalStartPhase.Entered, 1f);

        bar.IsFull.Should().BeTrue();
    }

    private LocalWorldStart Start() => new(
        _host,
        new LastPlayedMark(_worlds, _notice),
        _session,
        new HeroWorldEntry(_session, PlayerFiles.InMemory().Heroes),
        PlayerFiles.InMemory().Heroes,
        () => _leaving,
        static () => null);

    private async Task<LocalWorldStart> EndedAsync()
    {
        LocalWorldStart? start = this.Start();
        try
        {
            start.Begin(s_world);
            await Eventually.CompletesAsync(start.Running, "the start of the local world ends").ConfigureAwait(true);
            _ = start.Take();
            LocalWorldStart ended = start;
            start = null;
            return ended;
        }
        finally
        {
            start?.Dispose();
        }
    }
}
