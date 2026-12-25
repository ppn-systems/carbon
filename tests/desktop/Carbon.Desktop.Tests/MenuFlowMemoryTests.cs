// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Configuration.Modding.Assets;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Tests;

/// <summary>What the menu remembers: the server the player chose, the latest mods and the settings loader it was given.</summary>
public sealed partial class SingleplayerAndMultiplayerScenesTests
{
    [Fact]
    public async Task WorldLoadingScene_ALocalWorld_NeverBecomesTheSelectedServer()
    {
        LocalWorldEntry world = _worlds.Create("Realm", 7UL);
        _localWorld.StartAsync(world, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new LocalWorldEndpoint("127.0.0.1", 59001, 59002, "local", "SECRET")));
        _session.LoginAsync("127.0.0.1", 59001, "local", "SECRET", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new AuthenticationOutcome(AuthenticationStatus.SignedIn)));
        _flow.Target.SelectedServer = _servers.Servers[0];
        using WorldLoadingScene loading = new(_flow, world);

        loading.Enter(_context);
        await loading.LaunchTask.WaitAsync(System.TimeSpan.FromSeconds(5)).ConfigureAwait(true);
        loading.Update(_context, 0.5);

        _flow.Target.IsSingleplayer.Should().BeTrue();
        _flow.Target.SelectedServer.Should().Be(_servers.Servers[0]);
    }

    [Fact]
    public void PollModAssetRefresh_TwoChangesBeforeOnePoll_AreOneRefreshThroughTheGivenLoader()
    {
#pragma warning disable CA2000 // The flow only listens to the session; GameAudio owns the engine and its backend.
        RecordingWorldSession session = new();
        int loads = 0;
        using GameAudio audio = NamedAudio.Create().Audio;
#pragma warning restore CA2000
        using MenuFlow flow = new MenuFlowBuilder
        {
            Session = session,
            Options = new DesktopOptionsForWorlds(_dir).Value,
            Camera = _context.Camera,
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = _servers,
            Probe = _probe,
            Audio = audio,
            LoadProfileSettings = () =>
            {
                loads++;
                return new UiSettings();
            },
        }.Build();
        loads = 0;

        session.RaiseServerModAssets(SyncedServerModAssets.Empty);
        session.RaiseServerModAssets(SyncedServerModAssets.Empty);

        flow.Mods.PollModAssetRefresh().Should().BeTrue();
        flow.Mods.PollModAssetRefresh().Should().BeFalse("there is nothing new");
        loads.Should().Be(1);
    }

    [Fact]
    public async Task EnterWorldFromProfile_ATakenName_IsKnownWhateverTheLanguageIsByThen()
    {
        _session.ListCharactersAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([]));
        _session.CreateCharacterAsync(Arg.Any<string>(), Arg.Any<CharacterLook>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new CharacterCreationOutcome(CharacterCreationStatus.NameTaken)));

        WorldEntryOutcome outcome = await _flow.Hero.EnterAsync().ConfigureAwait(true);

        outcome.NameTaken.Should().BeTrue();
        outcome.Message.Should().Be(GameText.Get("auth.name_taken"));
    }
}
