// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Admin;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Death.C2S;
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

            live.ShouldHaveSent(typeof(RespawnCharacter));
        }
    }

    [Fact]
    public async Task RevivedWhereTheyFell_TheOtherPlayerSeesThemStandAgain()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            (int x, int y) = live.SpawnTile(LiveWorld.Overworld);
            // All but gone, so that the first pulse of a wound ends it: an admin's kill sends no hit to those who look on.
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed { WorldId = LiveWorld.Overworld, Tile = (x, y), Health = 1f }).ConfigureAwait(true);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed { WorldId = LiveWorld.Overworld, Tile = (x + 1, y) }).ConfigureAwait(true);
            await live.UntilAsync(() => bob.See(alice) is { CurrentHealth: > 0f }, "bob sees alice stand").ConfigureAwait(true);

            // Five wounds of the highest level: more in a second than a body closes by itself.
            for (int i = 0; i < 5; i++)
            {
                await OrderAsync(live, alice, WorldAdminActionKind.ApplyStatusEffect, "bleeding", level: 5).ConfigureAwait(true);
            }

            await live.UntilAsync(() => alice.Client.Death.View is not null, "the death screen has come").ConfigureAwait(true);
            await live.UntilAsync(() => bob.See(alice) is { CurrentHealth: <= 0f }, "bob sees alice lie").ConfigureAwait(true);
            await OrderAsync(live, alice, WorldAdminActionKind.HealPlayer).ConfigureAwait(true);
            alice.Client.Death.TryRequestRespawn().Should().BeTrue();
            await live.UntilAsync(() => alice.Client.Death.View is null, "the death screen has gone").ConfigureAwait(true);

            await live.UntilAsync(() => bob.See(alice) is { CurrentHealth: > 0f }, "bob sees alice stand again").ConfigureAwait(true);
        }
    }

    private static async Task OrderAsync(LiveWorld live, LiveHeroClient hero, WorldAdminActionKind kind, string argument = "", long level = 0)
    {
        ulong connection = live.ConnectionOf(hero);
        Task<WorldAdminOutcome> order = live.Worlds.Operator.SubmitAdminActionAsync(new WorldAdminRequest(kind, connection, connection, StringArg0: argument, IntArg0: level)).AsTask();
        await live.UntilAsync(() => order.IsCompleted, $"{kind} is carried out").ConfigureAwait(true);
        (await order.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }
}
