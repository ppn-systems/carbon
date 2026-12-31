// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Fishing.C2S;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Networking.Player.Activities;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Simulation.Fishing;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>One real client casts, strikes, fights its fish and lands it on a real server (ADR-208).</summary>
[Collection(LiveHostGroup.Name)]
public sealed class FishingLiveTests
{
    [Fact]
    public async Task ACastStruckAndFought_PutsTheFishInTheBag()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            (int x, int y) = live.SpawnTile(LiveWorld.Overworld);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed
            {
                WorldId = LiveWorld.Overworld,
                Tile = (x, y),
                Bag = bag => bag.SetSlot(0, new ItemSlot(live.Item("wood_rod"), 1, InstanceId: 1, Durability: 60f)),
            }).ConfigureAwait(true);
            ChunkWorld2D seen = alice.Client.TryGetChunkWorld()!;

            // Open ground with a pool three tiles east, on both sides of the link.
            for (int row = y - 1; row <= y + 1; row++)
            {
                for (int column = x - 1; column <= x + 6; column++)
                {
                    bool water = column >= x + 3;
                    MapTile tile = new(
                        water ? BiomeKind.ShallowWater : BiomeKind.LushPlains, water ? WaterDepth.ToElevation(0.02f) : 0.5f, 0.5f, 0.5f, false, 0);
                    live.World(LiveWorld.Overworld).Chunks.LayTile(column, row, tile);
                    seen.LayTile(column, row, tile);
                }
            }

            FishingSession fishing = alice.Client.Feature<FishingSession>();
            Vector2 pool = new((x + 3.5f) * LiveWorld.TileSize, (y + 0.5f) * LiveWorld.TileSize);
            // Rubbish comes up without a contest (ADR-209 D7): cast until a fish takes the hook.
            while (!fishing.Fight.IsRunning)
            {
                fishing.TryAct(pool, seen).Should().BeTrue();
                await live.UntilAsync(() => fishing.View.Phase == FishingPhase.Bite, "a fish bites", limit: System.TimeSpan.FromSeconds(40)).ConfigureAwait(true);
                fishing.TryAct(pool, seen).Should().BeTrue();
                await live.UntilAsync(() => fishing.Fight.IsRunning || fishing.View.Phase == FishingPhase.Caught, "the strike tells").ConfigureAwait(true);
            }

            await live.UntilAsync(
                () =>
                {
                    FishFightView fight = fishing.Fight;
                    if (fight.Setup is { } setup)
                    {
                        FishFightState now = fight.Current;
                        fishing.Advance(1f / 30f, now.Mark > now.Zone + (setup.ZoneSize / 2) + (now.Speed * 4));
                    }

                    return fishing.View.Phase is FishingPhase.Caught or FishingPhase.Lost;
                },
                "the server ends the contest",
                limit: System.TimeSpan.FromSeconds(40)).ConfigureAwait(true);

            fishing.View.Phase.Should().Be(FishingPhase.Caught);
            await live.UntilAsync(() => alice.Count(fishing.View.ItemId) == FishSizes.Pieces(fishing.View.Size), "the fish is in the bag").ConfigureAwait(true);
            live.ShouldHaveSent(typeof(CastFishingRod), typeof(ReelFishingLine), typeof(PlayFishFight));
        }
    }
}
