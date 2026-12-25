// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Maps.C2S;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>What one real client builds, another sees and may not remove.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class BuildLiveTests
{
    [Fact]
    public async Task Build_TheOtherClientSeesTheWall_AndMayNotDemolishIt()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint hammer = live.Item("wood_hammer");
            uint log = live.Item("wood_log");
            // Past the ground around the spawn, which is closed to building.
            (int x, int spawnY) = live.SpawnTile(LiveWorld.Overworld);
            int y = spawnY + 14;
            (int wallX, int wallY) = (x + 2, y);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed
            {
                WorldId = LiveWorld.Overworld,
                Tile = (x, y),
                Bag = bag =>
                {
                    bag.SetSlot(0, new ItemSlot(hammer, 1, InstanceId: 1, Durability: 120f));
                    bag.SetSlot(1, new ItemSlot(log, 10));
                },
            }).ConfigureAwait(true);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed
            {
                WorldId = LiveWorld.Overworld,
                Tile = (x + 1, y + 1),
                Bag = bag => bag.SetSlot(0, new ItemSlot(hammer, 1, InstanceId: 2, Durability: 120f)),
            }).ConfigureAwait(true);

            alice.Client.TryPlaceStructure(wallX, wallY, StructureKind.WoodWall).Should().BeTrue();
            await live.UntilAsync(() => SeesWall(alice, wallX, wallY) && SeesWall(bob, wallX, wallY) && alice.Count(log) == 7, "both see the wall").ConfigureAwait(true);

            Vector2 aim = new((wallX + 0.5f) * LiveWorld.TileSize, (wallY + 0.5f) * LiveWorld.TileSize);
            bob.Client.TryDemolishStructure(aim, out _).Should().BeTrue();
            HudNotice notYours = HudNotice.Warning(GameText.Get("refusal.structure.forbidden"));
            await live.UntilAsync(() => bob.Notices.Contains(notYours), "bob is refused").ConfigureAwait(true);
            SeesWall(alice, wallX, wallY).Should().BeTrue();

            live.ShouldHaveSent(typeof(MapStructurePlace), typeof(MapStructureDemolish), typeof(MapChunkRequest));
        }
    }

    private static bool SeesWall(LiveHeroClient hero, int x, int y) =>
        hero.Client.TryGetChunkWorld()?.Buildings.TryGetStructure(x, y, out StructureTile structure) == true && structure.Type == StructureKind.WoodWall;
}
