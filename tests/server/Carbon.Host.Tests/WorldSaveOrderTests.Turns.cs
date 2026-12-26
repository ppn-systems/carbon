// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed partial class WorldSaveOrderTests
{
    // Prompt 343 D9: the save and the flush of the hunts take the same turn, so a bag is never committed while its hunt is
    // still being written.
    [Fact]
    public async Task Save_WhileTheHuntsAreBeingWritten_CallsNoStoreUntilTheyAre()
    {
        Scene scene = await Scene.OverworldAsync().ConfigureAwait(true);
        scene.ChangeEverything(traded: false);
        TaskCompletionSource hold = new(TaskCreationOptions.RunContinuationsAsynchronously);
        scene.Stores.HuntGate = hold;
        Task hunts = WorldProbe.Parts(scene.World).HuntFlush.FlushAsync(CancellationToken.None);
        await Eventually.CompletesAsync(scene.Stores.HuntEntered.Task, "the flush of the hunts is in its store").ConfigureAwait(true);

        // These stores answer at once, so a save that did not wait for its turn would be done when the call returns.
        Task<List<Exception>?> save = WorldProbe.Parts(scene.World).Saves.SaveAsync(CancellationToken.None);

        scene.Stores.Calls.Should().BeEmpty("the save waits for the turn");
        hold.SetResult();
        await hunts.ConfigureAwait(true);
        (await save.ConfigureAwait(true)).Should().BeNull();
        scene.Stores.Calls.Should().StartWith(["hunt.upsert Alda", "hunt.delete Bren", "trader 7"]);
        scene.Stores.Calls.Should().Contain(call => call.StartsWith("rows ", StringComparison.Ordinal));
    }
}
