// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed partial class WorldSaveOrderTests
{
    // A stop cancels the periodic save: its store ends with the token, and the save then waits for its turn behind another
    // world's write of the build rights, which ends it with that token too.
    [Fact]
    public async Task Save_CancelledBehindAnotherWorldsRights_LeavesEverythingForTheNextSave()
    {
        Scene scene = await Scene.OverworldAsync().ConfigureAwait(true);
        AuthoritativeWorld other = Scene.NewWorld("rift", scene.Stores, scene.Shared);
        scene.ChangeEverything(traded: false);
        TaskCompletionSource right = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource commit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        scene.Stores.RightGate = right;
        Task elsewhere = other.FlushDirtyPersistenceAsync();
        await Eventually.CompletesAsync(scene.Stores.RightEntered.Task, "the other world writes the rights").ConfigureAwait(true);

        using CancellationTokenSource stop = new();
        scene.Stores.CommitGate = commit;
        Task cancelled = scene.World.FlushDirtyPersistenceAsync(stop.Token);
        await Eventually.CompletesAsync(scene.Stores.CommitEntered.Task, "the save writes its rows").ConfigureAwait(true);
        await stop.CancelAsync().ConfigureAwait(true);
        commit.SetResult();
        Func<Task> ends = () => cancelled;
        await ends.Should().ThrowAsync<OperationCanceledException>().ConfigureAwait(true);
        right.SetResult();
        await elsewhere.ConfigureAwait(true);
        scene.Stores.Committed.Clear();

        await scene.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        WorldRowsCommit saved = scene.Stores.Committed.Should().ContainSingle("the next save writes what the cancelled one did not").Subject;
        saved.Chunks.Should().ContainSingle();
        saved.Plots.Should().ContainSingle();
        saved.Characters.Select(c => scene.Stores.Names[c.Id]).Should().BeEquivalentTo("Alda", "Bren", "Cade");
    }
}
