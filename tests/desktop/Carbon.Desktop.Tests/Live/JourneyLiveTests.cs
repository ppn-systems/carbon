// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A journey whose save goes wrong after the move (ADR-138): the client is told all the same.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class JourneyLiveTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Journey_WhoseSaveFailsOrOutlastsTheRequest_StillArrives(bool fails)
    {
        CharacterStoreSpy? store = null;
        LiveWorld live = await LiveWorld.StartAsync(inner => store = new CharacterStoreSpy(inner)).ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            (int x, int y) = Balloon(live.World(LiveWorld.Overworld));
            LiveHeroClient hero = await live.JoinAsync(
                "alice", new HeroSeed { WorldId = LiveWorld.Overworld, Tile = (x, y) }).ConfigureAwait(true);
            TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);
            store!.Fails = fails;
            store.Gate = fails ? Task.CompletedTask : held.Task;

            await hero.Client.RequestPortalInteractAsync(LiveWorld.Skyhaven, x, y).ConfigureAwait(true);
            if (!fails)
            {
                // Past the five seconds the server gives the request.
                Stopwatch waited = Stopwatch.StartNew();
                await live.UntilAsync(() => waited.Elapsed > TimeSpan.FromSeconds(6), "the request ran out of time").ConfigureAwait(true);
                held.SetResult();
            }

            await live.UntilAsync(() => hero.Client.WorldId == LiveWorld.Skyhaven, "the client is told it arrived").ConfigureAwait(true);
            store.Fails = false;
            await live.Worlds.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            store.LastSaved!.WorldId.Should().Be(LiveWorld.Skyhaven);
        }
    }

    private static (int X, int Y) Balloon(AuthoritativeWorld overworld)
    {
        (int sx, int sy) = overworld.Chunks.SpawnTile;
        for (int dy = -13; dy <= 13; dy++)
        {
            for (int dx = -13; dx <= 13; dx++)
            {
                if (overworld.Chunks.Buildings.TryGetStructure(sx + dx, sy + dy, out StructureTile tile) && tile.Type == StructureKind.AirshipBalloon)
                {
                    return (sx + dx, sy + dy);
                }
            }
        }

        throw new InvalidOperationException("The overworld has no balloon beside its spawn.");
    }
}
