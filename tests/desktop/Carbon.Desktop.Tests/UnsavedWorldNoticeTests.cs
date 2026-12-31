// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes.Menus;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The notice of a local world that was not saved.</summary>
public sealed class UnsavedWorldNoticeTests
{
    [Theory]
    [InlineData(LocalWorldSave.NotSaved, "login.world_unsaved_failed")]
    [InlineData(LocalWorldSave.Killed, "login.world_unsaved_killed")]
    public void Notice_SaysWhy_AndWhereTheHostOutputIs(LocalWorldSave save, string reason)
    {
        UnsavedWorldDialog dialog = new(new LocalWorldStop(save, System.IO.Path.Combine("worlds", "one", "host-shutdown.log")));

        dialog.Lines.ToArray().Should().Equal(
            GameText.Get(reason),
            GameText.Get("login.world_unsaved_risk"),
            GameText.Get("login.world_unsaved_file"),
            System.IO.Path.Combine("worlds", "one"),
            "host-shutdown.log");
    }

    [Fact]
    public async Task Flow_HandsOverAnUnsavedWorld_Once()
    {
        LocalWorldStop stop = new(LocalWorldSave.NotSaved, "host-shutdown.log");
        ILocalWorld localWorld = Substitute.For<ILocalWorld>();
        localWorld.IsRunning.Returns(true);
        localWorld.StopAsync().Returns(Task.FromResult(stop));
        using MenuFlow flow = new MenuFlowBuilder
        {
            Session = QuietWorld.For<IWorldSession>(),
            Options = new DesktopOptions(),
            Camera = new Camera2D(1280f, 720f),
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = ServerDirectory.FromIni(null, "127.0.0.1", 7777),
            LocalWorld = localWorld,
        }.Build();

        await flow.Entrance.ReturnToTitleAsync().ConfigureAwait(true);

        flow.Worlds.TakeUnsavedWorld().Should().Be(stop);
        flow.Worlds.TakeUnsavedWorld().Should().BeNull();
    }
}
