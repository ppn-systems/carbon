// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Contracts.Adventures.WorldBosses.S2C;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Building.C2S;
using Carbon.Contracts.Maps.Chunks.C2S;
using Carbon.Desktop.Networking.Activities;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>
/// The eight requests of building, each accepted and held back for each reason the client has, with what the server got
/// and what the hero was told (prompt 315). A packet that was held back would show up before the next accepted one.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class BuildRequestsLiveTests
{
    private readonly List<string> _asked = [];
    private readonly ConcurrentQueue<string> _got = new();

    [Fact]
    public async Task EveryRequestOfBuilding_IsSentOrHeldBackAsBefore()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint hammer = live.Item("wood_hammer");
            uint log = live.Item("wood_log");
            (int x, int spawnY) = live.SpawnTile(LiveWorld.Overworld);
            int y = spawnY + 14;
            live.Place(LiveWorld.Overworld, x + 2, y, StructureKind.WoodDoor);
            LiveHeroClient hero = await live.JoinAsync("alice", new HeroSeed
            {
                WorldId = LiveWorld.Overworld,
                Tile = (x, y),
                Bag = bag =>
                {
                    bag.SetSlot(0, new ItemSlot(hammer, 1, InstanceId: 1, Durability: 120f));
                    bag.SetSlot(1, new ItemSlot(log, 40));
                },
            }).ConfigureAwait(true);
            LiveHeroClient bare = await live.JoinAsync("bea", new HeroSeed { WorldId = LiveWorld.Overworld, Tile = (x, y + 1) })
                .ConfigureAwait(true);
            await live.UntilAsync(
                () => hero.Count(log) == 40 && Stands(hero, x + 2, y) && Stands(bare, x + 2, y), "the bag and the door arrived")
                .ConfigureAwait(true);
            this.Listen(live);
            MultiplayerSession client = hero.Client;

            await this.AskAsync(live, hero, "place", () => client.Building.TryPlaceStructure(x - 2, y, StructureKind.WoodWall)).ConfigureAwait(true);
            await this.AskAsync(live, hero, "batch", () => client.Building.TryPlaceStructureBatch([(x - 2, y + 2), (x - 1, y + 2)], StructureKind.WoodWall))
                .ConfigureAwait(true);
            this.Held(hero, "place of nothing", () => client.Building.TryPlaceStructure(x - 2, y, StructureKind.None));
            this.Held(hero, "batch of nothing", () => client.Building.TryPlaceStructureBatch([], StructureKind.WoodWall));
            this.Held(bare, "place without a tool", () => bare.Client.Building.TryPlaceStructure(x - 2, y, StructureKind.WoodWall));
            this.Held(bare, "batch without a tool", () => bare.Client.Building.TryPlaceStructureBatch([(x - 2, y)], StructureKind.WoodWall));
            await this.AskAsync(live, hero, "door", () => client.Building.TryToggleDoor(x + 2, y)).ConfigureAwait(true);
            this.Held(hero, "door on bare ground", () => client.Building.TryToggleDoor(x - 4, y));
            await this.AskAsync(live, hero, "repair", () => client.Building.TryRepairStructure(x + 2, y)).ConfigureAwait(true);
            this.Held(hero, "repair of bare ground", () => client.Building.TryRepairStructure(x - 4, y));
            await this.AskAsync(live, hero, "uninstall", () => client.Building.TryUninstallStructure(x + 2, y)).ConfigureAwait(true);
            this.Held(hero, "uninstall of bare ground", () => client.Building.TryUninstallStructure(x - 4, y));
            await this.AskAsync(live, hero, "roof", () => client.Building.TryToggleNoRoof(x + 2, y, noRoof: true)).ConfigureAwait(true);
            await this.AskAsync(live, hero, "trust", () => client.Building.TryUpdateBuildPermission("bea", allow: true)).ConfigureAwait(true);
            this.Held(hero, "trust of nobody", () => client.Building.TryUpdateBuildPermission(" ", allow: true));
            await this.AskAsync(live, hero, "demolish", () => client.Building.TryDemolishStructure(Centre(x + 2, y))).ConfigureAwait(true);
            this.Held(hero, "demolish of bare ground", () => client.Building.TryDemolishStructure(Centre(x - 4, y)));

            // The boss's ground: the tile x + 6 and two around it.
            using (WorldBossChangedEvent boss = new()
            {
                Phase = WorldBossPhase.Active,
                X = (x + 6.5f) * LiveWorld.TileSize,
                Y = (y + 0.5f) * LiveWorld.TileSize,
                NoBuildTiles = 2,
                TimeLeftMs = 60_000,
            })
            {
                client.Feature<WorldBossSession>().OnStatus(boss);
            }

            this.Held(hero, "place on the boss's ground", () => client.Building.TryPlaceStructure(x + 6, y, StructureKind.WoodWall));
            this.Held(hero, "batch on the boss's ground", () => client.Building.TryPlaceStructureBatch([(x + 6, y), (x + 7, y)], StructureKind.WoodWall));
            await this.AskAsync(
                live, hero, "batch partly on the boss's ground", () => client.Building.TryPlaceStructureBatch([(x + 3, y), (x + 6, y)], StructureKind.WoodWall))
                .ConfigureAwait(true);

            MultiplayerSession device = await live.SignInAgainAsync(0).ConfigureAwait(true);
            this.Held(hero, "place outside the world", () => device.Building.TryPlaceStructure(x, y, StructureKind.WoodWall));
            this.Held(hero, "batch outside the world", () => device.Building.TryPlaceStructureBatch([(x, y)], StructureKind.WoodWall));
            this.Held(hero, "door outside the world", () => device.Building.TryToggleDoor(x, y));
            this.Held(hero, "repair outside the world", () => device.Building.TryRepairStructure(x, y));
            this.Held(hero, "uninstall outside the world", () => device.Building.TryUninstallStructure(x, y));
            this.Held(hero, "roof outside the world", () => device.Building.TryToggleNoRoof(x, y, noRoof: true));
            this.Held(hero, "trust outside the world", () => device.Building.TryUpdateBuildPermission("bea", allow: true));
            this.Held(hero, "demolish outside the world", () => device.Building.TryDemolishStructure(Centre(x, y)));

            _asked.Should().Equal(
                "place: sent",
                "batch: sent",
                "place of nothing: held",
                "batch of nothing: held",
                "place without a tool: held, told You need a better builder's hammer for this",
                "batch without a tool: held, told You need a better builder's hammer for this",
                "door: sent",
                "door on bare ground: held",
                "repair: sent",
                "repair of bare ground: held",
                "uninstall: sent",
                "uninstall of bare ground: held",
                "roof: sent",
                "trust: sent",
                "trust of nobody: held",
                "demolish: sent",
                "demolish of bare ground: held",
                "place on the boss's ground: held, told Nothing can be built near the world boss",
                "batch on the boss's ground: held, told Nothing can be built near the world boss",
                "batch partly on the boss's ground: sent, told Nothing can be built near the world boss",
                "place outside the world: held",
                "batch outside the world: held",
                "door outside the world: held",
                "repair outside the world: held",
                "uninstall outside the world: held",
                "roof outside the world: held",
                "trust outside the world: held",
                "demolish outside the world: held");
            _got.Should().Equal(
                $"PlaceStructure TileX={x - 2} TileY={y} StructureType=WoodWall Rotation=North",
                $"PlaceStructureBatch Tiles={x - 2}/{y + 2},{x - 1}/{y + 2} StructureType=WoodWall Rotation=North",
                $"ToggleDoor TileX={x + 2} TileY={y}",
                $"RepairStructure TileX={x + 2} TileY={y}",
                $"UninstallStructure TileX={x + 2} TileY={y}",
                $"SetNoRoofZone TileX={x + 2} TileY={y} NoRoof=True",
                "SetBuildAccess TargetCharacterName=bea Allow=True",
                $"DemolishStructure TileX={x + 2} TileY={y}",
                $"PlaceStructureBatch Tiles={x + 3}/{y},{x + 6}/{y} StructureType=WoodWall Rotation=North");
        }
    }

    private static Vector2 Centre(int x, int y) => new((x + 0.5f) * LiveWorld.TileSize, (y + 0.5f) * LiveWorld.TileSize);

    private static bool Stands(LiveHeroClient hero, int x, int y) =>
        hero.Client.TryGetChunkWorld()?.Buildings.TryGetStructure(x, y, out StructureTile tile) == true && tile.IsOccupied;

    private void Listen(LiveWorld live) =>
        live.Server.Sent.Arrives = context =>
        {
            object packet = context.Packet;
            Type type = packet.GetType();
            if (type.Assembly == typeof(PlaceStructure).Assembly && type.Namespace!.EndsWith(".C2S", StringComparison.Ordinal) &&
                type != typeof(FetchMapChunk))
            {
                IEnumerable<string> members = type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                    .Where(static p => p.Name is not ("StaticOpCode" or "Header" or "Length"))
                    .OrderBy(static p => p.MetadataToken)
                    .Select(p => string.Create(
                        CultureInfo.InvariantCulture,
                        $"{p.Name}={(p.GetValue(packet) is StructureTileWire[] tiles ? string.Join(',', tiles.Select(static t => $"{t.TileX}/{t.TileY}")) : p.GetValue(packet))}"));
                _got.Enqueue(string.Join(' ', members.Prepend(type.Name)));
            }

            return ValueTask.CompletedTask;
        };

    private void Held(LiveHeroClient hero, string what, Func<bool> ask)
    {
        int told = hero.Notices.Count;
        bool sent = ask();
        hero.Drain();
        string notices = string.Join(" / ", hero.Notices.Skip(told).Select(static n => n.Text));
        _asked.Add(what + (sent ? ": sent" : ": held") + (notices.Length > 0 ? ", told " + notices : string.Empty));
    }

    private async Task AskAsync(LiveWorld live, LiveHeroClient hero, string what, Func<bool> ask)
    {
        int before = _got.Count;
        this.Held(hero, what, ask);
        await live.UntilAsync(() => _got.Count > before, $"the server got {what}").ConfigureAwait(true);
    }
}
