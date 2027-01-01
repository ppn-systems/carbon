// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Servers;
using Carbon.App.Abstractions.Identity;
using Carbon.App.VectorArt;
using Carbon.Configuration.Modding.Assets;
using Carbon.App.Menu;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

[Collection(GameTextGroup.Name)]
public sealed class SharedVectorArtFlowTests
{
    [Fact]
    public async Task PollModAssetRefresh_CompilesAgainOnlyWhenAnArtOverlayIsInvolved()
    {
        RecordingWorldSession session = new();
        await using ConfiguredAsyncDisposable scope = session.ConfigureAwait(true);
        using MenuFlow flow = new MenuFlowBuilder
        {
            Session = session,
            Options = new DesktopOptions(TestMachine.Paths(), TestMachine.Resources),
            Camera = new Camera2D(1280f, 720f),
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = ServerDirectory.FromIni(null, "127.0.0.1", 7777),
        }.Build();
        IVectorArtLibrary? first = flow.Stage.Mods.VectorArt.Value;

        // What signing in to a server without art mods does.
        session.RaiseServerModAssets(SyncedServerModAssets.Empty);
        flow.Stage.Mods.PollModAssetRefresh().Should().BeTrue();

        flow.Stage.Mods.VectorArt.Value.Should().BeSameAs(first);

        session.RaiseServerModAssets(new SyncedServerModAssets(1, [], null, ["no-such-art-directory"], [], [], []));
        flow.Stage.Mods.PollModAssetRefresh().Should().BeTrue();

        IVectorArtLibrary? modded = flow.Stage.Mods.VectorArt.Value;
        modded.Should().NotBeSameAs(first);

        // Leaving that server takes the overlay away again, which is also a new version.
        session.RaiseServerModAssets(SyncedServerModAssets.Empty);
        flow.Stage.Mods.PollModAssetRefresh().Should().BeTrue();

        flow.Stage.Mods.VectorArt.Value.Should().NotBeSameAs(modded);
    }
}
