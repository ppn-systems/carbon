// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.Contracts.Entities.Attacks.C2S;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Building.C2S;
using Carbon.Contracts.Maps.Building.S2C;
using Carbon.Contracts.Maps.Chunks.C2S;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Nalix.SDK.Transport.Extensions;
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
            uint axe = live.Item("stone_axe");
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
                Bag = bag =>
                {
                    bag.SetSlot(0, new ItemSlot(hammer, 1, InstanceId: 2, Durability: 120f));
                    bag.SetSlot(1, new ItemSlot(axe, 1, InstanceId: 3, Durability: 120f));
                },
            }).ConfigureAwait(true);

            alice.Client.Building.TryPlaceStructure(wallX, wallY, StructureKind.WoodWall).Should().BeTrue();
            await live.UntilAsync(() => SeesWall(alice, wallX, wallY) && SeesWall(bob, wallX, wallY) && alice.Count(log) == 7, "both see the wall").ConfigureAwait(true);

            Vector2 aim = new((wallX + 0.5f) * LiveWorld.TileSize, (wallY + 0.5f) * LiveWorld.TileSize);
            bob.Client.Building.TryDemolishStructure(aim).Should().BeTrue();
            HudNotice notYours = HudNotice.Warning(GameText.Get("refusal.structure.forbidden"));
            await live.UntilAsync(() => bob.Notices.Contains(notYours), "bob is refused").ConfigureAwait(true);
            SeesWall(alice, wallX, wallY).Should().BeTrue();

            // ADR-136 D2: three blows at the wall are refused, and the message of it shows once.
            bob.Client.Bag.SelectHotbarSlot(1);
            HudNotice notYourBuilding = HudNotice.Warning(GameText.Get("build.result.permission_denied"));
            // The server answers each refused blow to the striker alone, with the piece as it was.
            int answers = 0;
            using IDisposable pushes = bob.Client.Connection.Tcp!.On<MapStructureChangedEvent>(news =>
            {
                if (news.TileX == wallX && news.TileY == wallY)
                {
                    _ = Interlocked.Increment(ref answers);
                }
            });
            for (int blow = 0; blow < 3; blow++)
            {
                _ = bob.Client.TryTriggerPrimaryAction(aim);
                await live.UntilAsync(
                    () => Volatile.Read(ref answers) > blow && bob.Client.Pose.SwingTimer <= 0f, "the blow is answered and the swing is over")
                    .ConfigureAwait(true);
            }

            await live.UntilAsync(() => bob.Notices.Contains(notYourBuilding), "bob is told").ConfigureAwait(true);
            bob.Notices.FindAll(notice => notice == notYourBuilding).Should().ContainSingle();
            SeesWall(alice, wallX, wallY).Should().BeTrue();

            live.ShouldHaveSent(typeof(PlaceStructure), typeof(DemolishStructure), typeof(FetchMapChunk), typeof(PerformAttack));
        }
    }

    [Fact]
    public async Task Build_AFloorLaidUnderAPot_ReachesTheClientWithoutANewWireFormat()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint hammer = live.Item("wood_hammer");
            uint log = live.Item("wood_log");
            uint stone = live.Item("stone_chunk");
            uint iron = live.Item("iron_ingot");
            (int x, int spawnY) = live.SpawnTile(LiveWorld.Overworld);
            (int potX, int potY) = (x + 2, spawnY + 14);
            LiveHeroClient cook = await live.JoinAsync("cook", new HeroSeed
            {
                WorldId = LiveWorld.Overworld,
                Tile = (x, potY),
                Bag = bag =>
                {
                    bag.SetSlot(0, new ItemSlot(hammer, 1, InstanceId: 1, Durability: 120f));
                    bag.SetSlot(1, new ItemSlot(log, 10));
                    bag.SetSlot(2, new ItemSlot(stone, 10));
                    bag.SetSlot(3, new ItemSlot(iron, 3));
                },
            }).ConfigureAwait(true);
            cook.Client.Building.TryPlaceStructure(potX, potY, StructureKind.CookingPot).Should().BeTrue();
            await live.UntilAsync(() => Stands(cook, potX, potY, StructureKind.CookingPot), "the pot stands").ConfigureAwait(true);

            cook.Client.Building.TryPlaceStructure(potX, potY, StructureKind.WoodFloor).Should().BeTrue();
            await live.UntilAsync(
                () => cook.Client.TryGetChunkWorld()?.Records.TryGetRecord(potX, potY, out StructureRecord record) == true &&
                    record.FloorBeneath == StructureKind.WoodFloor,
                "the client hears of the floor beneath").ConfigureAwait(true);

            Stands(cook, potX, potY, StructureKind.CookingPot).Should().BeTrue();
            live.ShouldHaveSent(typeof(PlaceStructure), typeof(FetchMapChunk));
        }
    }

    private static bool Stands(LiveHeroClient hero, int x, int y, StructureKind kind) =>
        hero.Client.TryGetChunkWorld()?.Buildings.TryGetStructure(x, y, out StructureTile structure) == true && structure.Type == kind;

    private static bool SeesWall(LiveHeroClient hero, int x, int y) =>
        hero.Client.TryGetChunkWorld()?.Buildings.TryGetStructure(x, y, out StructureTile structure) == true && structure.Type == StructureKind.WoodWall;
}
