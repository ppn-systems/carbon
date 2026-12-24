// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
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
        using MenuFlow flow = new(
            session,
            new DesktopOptions(),
            new Camera2D(1280f, 720f),
            Substitute.For<IRememberedAccountStore>(),
            ServerDirectory.FromIni(null, "127.0.0.1", 7777));
        IVectorArtLibrary? first = flow.GetOrLoadVectorArt();

        // What signing in to a server without art mods does.
        session.RaiseServerModAssets(SyncedServerModAssets.Empty);
        flow.PollModAssetRefresh().Should().BeTrue();

        flow.GetOrLoadVectorArt().Should().BeSameAs(first);

        session.RaiseServerModAssets(new SyncedServerModAssets(1, [], null, ["no-such-art-directory"], [], [], []));
        flow.PollModAssetRefresh().Should().BeTrue();

        IVectorArtLibrary? modded = flow.GetOrLoadVectorArt();
        modded.Should().NotBeSameAs(first);

        // Leaving that server takes the overlay away again, which is also a new version.
        session.RaiseServerModAssets(SyncedServerModAssets.Empty);
        flow.PollModAssetRefresh().Should().BeTrue();

        flow.GetOrLoadVectorArt().Should().NotBeSameAs(modded);
    }
}
