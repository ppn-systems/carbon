// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Admin;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.C2S;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A death the server has already ended, answered from the death screen by a real client.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class DeathLiveTests
{
    [Fact]
    public async Task HealedByTheOperator_TheButtonEndsTheDeathAndTheHeroPlaysOn()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            (int x, int y) = live.SpawnTile(LiveWorld.Overworld);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed { WorldId = LiveWorld.Overworld, Tile = (x, y) }).ConfigureAwait(true);

            await OrderAsync(live, alice, WorldAdminActionKind.KillTarget).ConfigureAwait(true);
            await live.UntilAsync(() => alice.Client.Death.View is not null, "the death screen has come").ConfigureAwait(true);
            await OrderAsync(live, alice, WorldAdminActionKind.HealPlayer).ConfigureAwait(true);
            alice.Client.Death.View.Should().NotBeNull("a heal says nothing of the death to the client");

            alice.Client.Death.TryRequestRespawn().Should().BeTrue();
            await live.UntilAsync(() => alice.Client.Death.View is null, "the death screen has gone").ConfigureAwait(true);

            Vector2 from = alice.Position;
            await live.UntilAsync(
                () =>
                {
                    alice.Client.Update(1.0 / 30.0, Vector2.UnitY, sprint: false);
                    return Vector2.Distance(from, alice.Position) > LiveWorld.TileSize;
                },
                "the hero walks on").ConfigureAwait(true);

            live.ShouldHaveSent(typeof(RespawnRequest));
        }
    }

    private static async Task OrderAsync(LiveWorld live, LiveHeroClient hero, WorldAdminActionKind kind)
    {
        ulong connection = live.ConnectionOf(hero);
        Task<WorldAdminOutcome> order = live.Worlds.SubmitAdminActionAsync(new WorldAdminRequest(kind, connection, connection)).AsTask();
        await live.UntilAsync(() => order.IsCompleted, $"{kind} is carried out").ConfigureAwait(true);
        (await order.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }
}
