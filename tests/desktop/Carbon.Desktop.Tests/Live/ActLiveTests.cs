// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Networking.Player.Combat;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Props;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>What one real client does, another sees it do (ADR-135).</summary>
[Collection(LiveHostGroup.Name)]
public sealed class ActLiveTests
{
    [Fact]
    public async Task Chop_TheOtherClientSeesTheSwing()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint axe = live.Item("wood_axe");
            (int treeX, int treeY) = FindTreeWithRoomToTheWest(live);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed
            {
                WorldId = LiveWorld.Overworld,
                Tile = (treeX - 1, treeY),
                Bag = bag => bag.SetSlot(0, new ItemSlot(axe, 1, InstanceId: 1, Durability: 80f)),
            }).ConfigureAwait(true);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed { WorldId = LiveWorld.Overworld, Tile = (treeX - 2, treeY) }).ConfigureAwait(true);
            await live.UntilAsync(() => bob.See(alice) is not null, "bob sees alice").ConfigureAwait(true);
            live.Economy.ItemRules.Items.TryGet(axe, out ItemArchetype? held).Should().BeTrue();

            await live.UntilAsync(
                () => bob.See(alice)?.ActiveActionKind == ActionAnimationRules.KindOf(PlayerAct.Swing, held),
                "bob sees alice swing",
                ask: () => alice.Client.TryHarvestNearbyProp()).ConfigureAwait(true);
        }
    }

    private static (int X, int Y) FindTreeWithRoomToTheWest(LiveWorld live)
    {
        AuthoritativeWorld world = live.World(LiveWorld.Overworld);
        (int sx, int sy) = live.SpawnTile(LiveWorld.Overworld);
        for (int radius = 1; radius <= 80; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int x = sx + dx;
                    int y = sy + dy;
                    if (world.Chunks.Props.TryGetPropAt(x, y, out MapProp tree) && tree.Type == MapPropKind.OakTree &&
                        !world.Chunks.Props.TryGetPropAt(x - 1, y, out _) && !world.Chunks.Props.TryGetPropAt(x - 2, y, out _))
                    {
                        return (x, y);
                    }
                }
            }
        }

        throw new InvalidOperationException("the world has no oak with room beside it near spawn");
    }
}
