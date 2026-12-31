// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Configuration.Modding.Assets;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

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
        _flow.Entrance.Target.SelectedServer = _servers.Servers[0];
        using WorldLoadingScene loading = new(_flow, world);

        loading.Enter(_context);
        await Eventually.CompletesAsync(loading.LaunchTask, "the loading screen ends its work").ConfigureAwait(true);
        loading.Update(_context, 0.5);

        _flow.Entrance.Target.IsOwnWorld.Should().BeTrue();
        _flow.Entrance.Target.SelectedServer.Should().Be(_servers.Servers[0]);
    }

    [Fact]
    public void PollModAssetRefresh_TwoChangesBeforeOnePoll_AreOneRefresh()
    {
#pragma warning disable CA2000 // The flow only listens to the session; GameAudio owns the engine and its backend.
        RecordingWorldSession session = new();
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
        }.Build();
        int before = flow.Stage.Mods.ModAssetsVersion;

        session.RaiseServerModAssets(SyncedServerModAssets.Empty);
        session.RaiseServerModAssets(SyncedServerModAssets.Empty);

        flow.Stage.Mods.PollModAssetRefresh().Should().BeTrue();
        flow.Stage.Mods.PollModAssetRefresh().Should().BeFalse("there is nothing new");
        flow.Stage.Mods.ModAssetsVersion.Should().Be(before + 1);
    }

    [Fact]
    public async Task EnterWorldFromProfile_ATakenName_IsKnownWhateverTheLanguageIsByThen()
    {
        _session.ListCharactersAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([]));
        _session.CreateCharacterAsync(Arg.Any<string>(), Arg.Any<CharacterLook>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new CharacterCreationOutcome(CharacterCreationStatus.NameTaken)));

        WorldEntryOutcome outcome = await _flow.Entrance.Hero.EnterAsync(_flow.Files.Heroes.Profile.Name).ConfigureAwait(true);

        outcome.NameTaken.Should().BeTrue();
        outcome.Message.Should().Be(GameText.Get("auth.name_taken"));
    }
}
