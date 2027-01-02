// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Admin;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Progression.Actors;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A fall in a rift, as the fallen member's own client goes through it.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class RiftFallLiveTests
{
    // Two inputs that reach the server in one step move it once, so a walker is put right by a step of six pixels now and
    // then. Steps predicted while lying would be many times that.
    private const float Slack = LiveWorld.TileSize / 2f;

    [Fact]
    public async Task AMemberWhoFallsWithTheWalkKeyHeld_LiesStill_AndWalksOnOnceTheyStand()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed { Tile = (8, -5) }).ConfigureAwait(true);
            ulong keeper = 0UL;
            await live.UntilAsync(
                () => (keeper = alice.Client.RemoteEntities.FirstOrDefault(
                    e => e.Kind == EntityKind.Npc && e.ArchetypeId == WorldActorCatalog.RiftKeeper).NetworkId) != 0UL,
                "the Rift Keeper is in sight").ConfigureAwait(true);
            alice.Client.Rift.TryOpen(keeper, 1).Should().BeTrue();
            await live.UntilAsync(() => alice.Client.Rift.View.Phase != default, "the offer has come").ConfigureAwait(true);
            alice.Client.Rift.TryAnswer(true).Should().BeTrue();
            await live.UntilAsync(() => alice.Client.Rift.View.IsRunning && alice.Client.WorldId == "rift" && alice.Client.IsReady, "the run is on").ConfigureAwait(true);

            Vector2 entry = alice.Position;
            alice.Walk = Vector2.UnitX;
            await live.UntilAsync(() => Vector2.Distance(entry, alice.Position) > LiveWorld.TileSize, "the hero walks in the rift").ConfigureAwait(true);

            Task<WorldAdminOutcome> kill = live.Worlds.Operator.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.KillTarget, live.ConnectionOf(alice), live.ConnectionOf(alice))).AsTask();
            await live.UntilAsync(() => alice.Client.Rift.View.IsSelfDown, "the client hears of the fall").ConfigureAwait(true);
            (await kill.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
            alice.Client.Death.View.Should().BeNull("a fall in a rift is no death");

            // The first word from the server after the fall may still move them to where they fell.
            await FramesAsync(live, 10).ConfigureAwait(true);
            Vector2 lying = alice.Position;
            await live.UntilAsync(
                () =>
                {
                    if (alice.Client.Rift.View.IsSelfDown)
                    {
                        alice.Position.Should().Be(lying, "one who lies takes no step");
                    }

                    return !alice.Client.Rift.View.IsSelfDown;
                },
                "the hero stands up",
                limit: TimeSpan.FromSeconds(60)).ConfigureAwait(true);

            await live.UntilAsync(
                () =>
                {
                    Corrected(alice).Length().Should().BeLessThan(Slack, "the client stands where the server has them");
                    return Vector2.Distance(lying, alice.Position) > LiveWorld.TileSize;
                },
                "the hero walks on").ConfigureAwait(true);

            alice.Walk = Vector2.Zero;
            for (int frame = 0; frame < 45; frame++)
            {
                await FramesAsync(live, 1).ConfigureAwait(true);
                Corrected(alice).Length().Should().BeLessThan(Slack, "no correction follows");
            }
        }
    }

    private static Vector2 Corrected(LiveHeroClient hero) => hero.Client.Parts.Core.Avatar.VisualOffset;

    private static async Task FramesAsync(LiveWorld live, int count)
    {
        for (int frame = 0; frame < count; frame++)
        {
            await live.UntilAsync(static () => true, "a frame").ConfigureAwait(true);
        }
    }
}
