// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A hero whose one life ended, over the wire (ADR-202 D10, D11): told of it, unseen, flying, touching nothing.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class OneLifeLiveTests
{
    private const int TickRate = 30;

    [Fact]
    public async Task EndedHero_Returns_LooksOnUnseenAndTheHostRefusesWhatTheyDo()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint log = live.Item("wood_log");
            (int x, int y) = live.SpawnTile(LiveWorld.Overworld);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed { WorldId = LiveWorld.Overworld, Tile = (x + 1, y) }).ConfigureAwait(true);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed
            {
                WorldId = LiveWorld.Overworld,
                Tile = (x, y),
                LifeEndedOnDay = 5,
                Bag = bag => bag.SetSlot(0, new ItemSlot(log, 3)),
            }).ConfigureAwait(true);

            await live.UntilAsync(() => alice.Client.Death.View is { IsFinal: true }, "alice is told the life has ended").ConfigureAwait(true);
            alice.Client.Death.LookOn().Should().BeTrue();

            Vector2 from = alice.Position;
            await live.UntilAsync(
                () =>
                {
                    alice.Client.Update(1.0 / 30.0, Vector2.UnitY, sprint: false);
                    return Vector2.Distance(from, alice.Position) > 3f * LiveWorld.TileSize;
                },
                "alice flies").ConfigureAwait(true);

            alice.Client.Bag.TryDropInventoryItem(0, 1).Should().BeTrue("the server alone says no");
            ulong asked = live.Worlds.CurrentTick;
            await live.UntilAsync(() => live.Worlds.CurrentTick > asked + (2UL * TickRate), "an answer would have come").ConfigureAwait(true);

            alice.Count(log).Should().Be(3);
            bob.See(alice).Should().BeNull("who looks on is seen by nobody");
            bob.Client.RemoteEntities.Any(e => e.Kind == EntityKind.LootDrop && e.ArchetypeId == log).Should().BeFalse();
        }
    }
}
