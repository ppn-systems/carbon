// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Desktop.Scenes;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Drawing the loading screen changes nothing: the outcome of the start is taken in an update.</summary>
[Collection("GameText")]
public sealed class LoadingScreenDrawingTests
{
    [Fact]
    public async Task Drawing_AfterTheStartHasEnded_ChangesNothing()
    {
        _ = GameText.Initialize("en");
        using MenuRecordStage stage = new(1280, 720, servers: 1, worlds: 1);
        TaskCompletionSource<LocalWorldEndpoint> host = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _ = stage.Host.StartAsync(Arg.Any<LocalWorldEntry>(), Arg.Any<CancellationToken>()).Returns(host.Task);
        WorldLoadingScene scene = (WorldLoadingScene)stage.Load();
        host.SetException(new FileNotFoundException("no host"));
        await Eventually.CompletesAsync(MenuRecordStage.Ended(scene), "the loading screen ends its work").ConfigureAwait(true);

        _ = stage.Picture(scene);

        scene.HasFailed.Should().BeFalse("no frame has updated since the start ended");
        stage.Frame(scene);
        scene.HasFailed.Should().BeTrue();
    }
}
