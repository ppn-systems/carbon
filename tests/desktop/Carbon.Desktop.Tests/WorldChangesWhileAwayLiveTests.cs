// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Contracts.Maps.Building;
using Carbon.Host.Tests;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Maps.Farming;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// A real client keeps the present state of the chunks it holds: changes made while it is far off, or out of sight but
/// near, are what it sees afterwards, and a chunk nothing happened to is not sent or rebuilt again.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class WorldChangesWhileAwayLiveTests
{
    private const ulong Builder = 9_001UL;
    private const ulong Settler = 9_002UL;

    // 100 tiles is at the edge of how far live changes reach; 200 is past it, so only asking again can tell.
    [Theory]
    [InlineData(100)]
    [InlineData(200)]
    public async Task ChangesMadeWhileAway_AreSeenOnReturn_AlsoWhenEverythingWasDemolished(int tiles)
    {
        Scene built = await Scene.BuildAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable scope = built.ConfigureAwait(true);
        Scene scene = built;

        await scene.WalkAsync(tiles).ConfigureAwait(true);
        await scene.ChangeEverythingAsync().ConfigureAwait(true);
        await scene.WalkAsync(0).ConfigureAwait(true);
        await scene.AssertClientSeesServerAsync().ConfigureAwait(true);

        await scene.WalkAsync(tiles).ConfigureAwait(true);
        await scene.DemolishEverythingAsync().ConfigureAwait(true);
        await scene.WalkAsync(0).ConfigureAwait(true);
        await scene.AssertClientSeesServerAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task AChunkWithNothingLeftOfItsChanges_IsSeenEmptyOnReturn()
    {
        // Only walls and a door: a farm plot would need its ground changed, which stays in the delta.
        Scene built = await Scene.BuildAsync(farm: false).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable scope = built.ConfigureAwait(true);
        Scene scene = built;

        await scene.WalkAsync(200).ConfigureAwait(true);
        await scene.DemolishAllBuiltAsync().ConfigureAwait(true);
        ChunkDelta left = scene.ServerDelta();
        left.IsEmpty.Should().BeTrue("that is the case under test");
        await scene.WalkAsync(0).ConfigureAwait(true);
        await scene.AssertClientSeesServerAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task ChangesMadeOutOfSightInTheSameRing_ArriveLive()
    {
        Scene built = await Scene.BuildAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable scope = built.ConfigureAwait(true);
        Scene scene = built;

        await scene.WalkAsync(40).ConfigureAwait(true);
        await scene.ChangeEverythingAsync().ConfigureAwait(true);
        await scene.AssertClientSeesServerAsync().ConfigureAwait(true);

        await scene.DemolishEverythingAsync().ConfigureAwait(true);
        await scene.AssertClientSeesServerAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task AChunkNothingHappenedTo_IsNeitherSentNorRebuiltOnReturn()
    {
        Scene built = await Scene.BuildAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable scope = built.ConfigureAwait(true);
        Scene scene = built;
        // A door opens and closes by itself as the hero passes, which is a change, so the chunk has to be without one.
        await scene.DemolishDoorAsync().ConfigureAwait(true);

        // The first return brings the delta, whose revision the client then knows.
        await scene.WalkAsync(100).ConfigureAwait(true);
        await scene.WalkAsync(0).ConfigureAwait(true);
        (ChunkDelta held, Chunk2D built2) = scene.HeldChunk();

        await scene.WalkAsync(100).ConfigureAwait(true);
        await scene.WalkAsync(0).ConfigureAwait(true);

        (ChunkDelta after, Chunk2D rebuilt) = scene.HeldChunk();
        after.Should().BeSameAs(held, "no delta was sent");
        rebuilt.Should().BeSameAs(built2, "so nothing was rebuilt");
    }

    [Fact]
    public async Task AFarStrangersChop_UpdatesTheTreeWithoutAWarningAboutTheHerosSword()
    {
        Scene built = await Scene.BuildAsync(heroItem: "iron_sword").ConfigureAwait(true);
        await using ConfiguredAsyncDisposable scope = built.ConfigureAwait(true);
        Scene scene = built;

        await scene.WalkAsync(40).ConfigureAwait(true);
        (await scene.ChopOnceAsync().ConfigureAwait(true)).Should().BeEmpty("the hero cannot reach that tree");

        await scene.StandByTreeAsync().ConfigureAwait(true);
        (await scene.ChopOnceAsync().ConfigureAwait(true)).Should().NotBeEmpty("beside the tree the sword warning is the hero's");

        // The harvest key strikes from farther than a swing reaches.
        (await scene.HarvestFromTwoTilesAsync().ConfigureAwait(true)).Should().NotBeEmpty("that strike is the hero's own");
    }

    /// <summary>A wall, a door, a tree, a plot with its crop and a building site, all in one chunk the hero holds.</summary>
    private sealed class Scene : IAsyncDisposable
    {
        private readonly LiveHero _hero;
        private readonly int _x;
        private readonly int _y;
        private (int X, int Y) _tree;

        private Scene(LiveHero hero, int x, int y)
        {
            _hero = hero;
            _x = x;
            _y = y;
        }

        private AuthoritativeWorld World => _hero.World;

        private MultiplayerSession Client => _hero.Client;

        private (int X, int Y) Wall => (_x, _y);

        private (int X, int Y) Door => (_x + 1, _y);

        /// <summary>A door needs a wall on both sides.</summary>
        private (int X, int Y) Jamb => (_x + 2, _y);

        private (int X, int Y) Plot => (_x, _y + 2);

        private (int X, int Y) Site => (_x + 2, _y + 2);

        public static async Task<Scene> BuildAsync(bool farm = true, string? heroItem = null)
        {
#pragma warning disable CA2000 // The scene owns the hero and disposes it.
            LiveHero hero = await LiveHero.EnterAsync(
                bag =>
                {
                    if (heroItem is not null)
                    {
                        bag.SetSlot(0, new ItemSlot(ItemRules.LoadShippedDefaults().ItemCatalog.ResolveId(heroItem), 1, Durability: 1000f));
                    }
                },
                farming: true).ConfigureAwait(true);
#pragma warning restore CA2000
            Vector2 spawn = hero.World.DefaultSpawnWorldPosition;

            // Near the spawn, well inside one chunk.
            int chunkX = Chunk2D.ToChunkCoord((int)(spawn.X / 32f));
            int chunkY = Chunk2D.ToChunkCoord((int)(spawn.Y / 32f));
            // The spawn chunk has generated structures, which stay in its delta; without a farm, take a bare one.
            (int x, int y) = farm ? FindOpenGround(hero.World, chunkX, chunkY) : FindBareChunkGround(hero.World, chunkX, chunkY);
            Scene scene = new(hero, x, y);
            scene._tree = scene.FindTree(chunkX, chunkY);
            scene.Enter(Builder, "Builder", creative: true);
            scene.Enter(Settler, "Settler", creative: false);
            // The settler builds by hand, so it is not creative; nothing may kill it while the hero is away.
            scene.PlayerOf(Settler).IsGodMode = true;
            await scene.StepAsync(5).ConfigureAwait(true);
            await scene.WalkAsync(0).ConfigureAwait(true);

            // Level ground under what is built and under the builders beside it: a step would keep their hands off (ADR-174).
            for (int ty = scene.Wall.Y; farm && ty <= scene.Plot.Y; ty++)
            {
                for (int tx = scene.Wall.X; tx <= scene.Jamb.X; tx++)
                {
                    scene.World.Chunks.LayTile(tx, ty, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
                }
            }

            await scene.PlaceAsync(scene.Wall, StructureKind.WoodWall).ConfigureAwait(true);
            await scene.PlaceAsync(scene.Jamb, StructureKind.WoodWall).ConfigureAwait(true);
            await scene.PlaceAsync(scene.Door, StructureKind.WoodDoor).ConfigureAwait(true);
            if (farm)
            {
                await scene.PlaceAsync(scene.Plot, StructureKind.FarmPlot).ConfigureAwait(true);
            }

            await scene.StepAsync(30).ConfigureAwait(true);
            await scene.AssertClientSeesServerAsync().ConfigureAwait(true);
            return scene;
        }

        /// <summary>The settler, whose chop does not fell it at once, strikes the tree; returns the warnings the hero's HUD got for it.</summary>
        public async Task<IReadOnlyList<string>> ChopOnceAsync()
        {
            this.World.TrySelectHotbarSlot(Settler, 0).Should().Be(OpStatus.Ok);
            PlayerState settler = this.PlayerOf(Settler);
            float before = Durability(this.World.Chunks, _tree);
            List<HudNotice> notices = [];
            this.Client.Events.DrainHudNotifications(notices);
            notices.Clear();

            (int X, int Y)[] sides = [(0, 1), (0, -1), (1, 0), (-1, 0)];
            for (int i = 0; i < 60 && Durability(this.World.Chunks, _tree) >= before; i++)
            {
                (int dx, int dy) = sides[i % sides.Length];
                this.World.Simulation.EnqueueCommand(SimulationCommand.Teleport(settler.Entity, new Vector2((_tree.X + dx + 0.5f) * 32f, (_tree.Y + dy + 0.5f) * 32f)));
                await this.StepAsync(2).ConfigureAwait(true);
                _ = this.World.TryHarvestProp(Settler, _tree.X, _tree.Y);
                await this.StepAsync(10).ConfigureAwait(true);
            }

            float after = Durability(this.World.Chunks, _tree);
            after.Should().BeLessThan(before, "the chop landed");
            (await _hero.StepUntilAsync(() => Durability(this.Client.ChunkWorld, _tree) <= after).ConfigureAwait(true))
                .Should().BeTrue("the hero is told of the chop wherever they stand");
            this.Client.Events.DrainHudNotifications(notices);
            return [.. notices.Select(notice => notice.Text).Where(text => text == ToolWarningText.Describe(ToolStrikeOutcome.SwordMisuseOnWood, 0))];
        }

        /// <summary>The hero presses the harvest key two tiles from the tree; returns the warnings that brought.</summary>
        public async Task<IReadOnlyList<string>> HarvestFromTwoTilesAsync()
        {
            await this.MoveHeroAsync(new((_tree.X + 2.5f) * 32f, (_tree.Y + 0.5f) * 32f)).ConfigureAwait(true);
            float before = Durability(this.World.Chunks, _tree);
            List<HudNotice> notices = [];
            this.Client.Events.DrainHudNotifications(notices);
            notices.Clear();

            this.Client.TryHarvestNearbyProp().Should().BeTrue();
            (await _hero.StepUntilAsync(() => Durability(this.Client.ChunkWorld, _tree) < before).ConfigureAwait(true))
                .Should().BeTrue("the key struck the tree");
            this.Client.Events.DrainHudNotifications(notices);
            return [.. notices.Select(notice => notice.Text).Where(text => text == ToolWarningText.Describe(ToolStrikeOutcome.SwordMisuseOnWood, 0))];
        }

        /// <summary>Puts the hero one tile west of the tree.</summary>
        public Task StandByTreeAsync() => this.MoveHeroAsync(new((_tree.X - 0.5f) * 32f, (_tree.Y + 0.5f) * 32f));

        /// <summary>Puts the hero <paramref name="tiles"/> tiles east of the builder and lets the client follow.</summary>
        public Task WalkAsync(int tiles) => this.MoveHeroAsync(new((_x + 1.5f + tiles) * 32f, (_y - 2.5f) * 32f));

        private async Task MoveHeroAsync(Vector2 target)
        {
            PlayerState hero = this.HeroState();
            this.World.Simulation.EnqueueCommand(SimulationCommand.Teleport(hero.Entity, target));
            (await _hero.StepUntilAsync(() => Vector2.Distance(this.Client.LocalPlayerInterpolatedPosition, target) < 8f).ConfigureAwait(true))
                .Should().BeTrue("the client follows the hero");
            await this.StepAsync(30).ConfigureAwait(true);
        }

        public async Task ChangeEverythingAsync()
        {
            await this.GatherBuildersAsync().ConfigureAwait(true);
            (int wx, int wy) = this.Wall;
            await this.DemolishAsync(this.Wall).ConfigureAwait(true);
            await this.PlaceAsync((wx, wy), StructureKind.StoneWall).ConfigureAwait(true);
            this.World.TryToggleDoor(Builder, this.Door.X, this.Door.Y).Status.Should().Be(OpStatus.Ok);
            string standing = Tree(this.World.Chunks, _tree);
            await this.FellTreeAsync().ConfigureAwait(true);
            Tree(this.World.Chunks, _tree).Should().NotBe(standing, "the tree was felled");
            this.World.TrySelectHotbarSlot(Builder, 1).Should().Be(OpStatus.Ok);
            (await this.RunAsync(this.World.SubmitFarmActionAsync(Builder, FarmActionKind.Plant, this.Plot.X, this.Plot.Y).AsTask()).ConfigureAwait(true))
                .Status.Should().Be(OpStatus.Ok);
            await this.GatherBuildersAsync().ConfigureAwait(true);
            OpStatus site = this.World.TryPlaceStructure(Settler, this.Site.X, this.Site.Y, StructureKind.WoodWall).Status;
            for (int attempt = 0; attempt < 60 && site != OpStatus.Ok; attempt++)
            {
                await this.StepAsync(10).ConfigureAwait(true);
                await this.GatherBuildersAsync().ConfigureAwait(true);
                site = this.World.TryPlaceStructure(Settler, this.Site.X, this.Site.Y, StructureKind.WoodWall).Status;
            }

            site.Should().Be(OpStatus.Ok, "the settler starts a site");
            await this.StepAsync(10).ConfigureAwait(true);
        }

        /// <summary>Takes down all that <see cref="BuildAsync"/> put up, which leaves the chunk as generated.</summary>
        public async Task DemolishAllBuiltAsync()
        {
            await this.GatherBuildersAsync().ConfigureAwait(true);
            foreach ((int X, int Y) tile in new[] { this.Door, this.Wall, this.Jamb })
            {
                await this.DemolishAsync(tile).ConfigureAwait(true);
            }

            await this.StepAsync(10).ConfigureAwait(true);
        }

        public async Task DemolishDoorAsync()
        {
            await this.GatherBuildersAsync().ConfigureAwait(true);
            await this.DemolishAsync(this.Door).ConfigureAwait(true);
        }

        public async Task DemolishEverythingAsync()
        {
            await this.GatherBuildersAsync().ConfigureAwait(true);
            this.World.TryDemolishStructure(Settler, this.Site.X, this.Site.Y).Status.Should().Be(OpStatus.Ok);
            await this.DemolishAsync(this.Wall).ConfigureAwait(true);
            await this.DemolishAsync(this.Door).ConfigureAwait(true);
            await this.DemolishAsync(this.Plot).ConfigureAwait(true);
            await this.StepAsync(10).ConfigureAwait(true);
        }

        public async Task AssertClientSeesServerAsync()
        {
            _ = await _hero.StepUntilAsync(() => this.Differences().Length == 0).ConfigureAwait(true);
            this.Differences().Should().BeEmpty();
        }

        public ChunkDelta ServerDelta()
        {
            this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(_x), Chunk2D.ToChunkCoord(_y), out ChunkDelta? delta).Should().BeTrue();
            return delta!;
        }

        public (ChunkDelta Delta, Chunk2D Chunk) HeldChunk()
        {
            int chunkX = Chunk2D.ToChunkCoord(_x);
            int chunkY = Chunk2D.ToChunkCoord(_y);
            this.Client.ChunkWorld.TryGetDelta(chunkX, chunkY, out ChunkDelta? delta).Should().BeTrue();
            this.Client.ChunkWorld.Chunks.TryGet(chunkX, chunkY, out Chunk2D? chunk).Should().BeTrue();
            return (delta!, chunk!);
        }

        public ValueTask DisposeAsync() => _hero.DisposeAsync();

        private string Differences()
        {
            string differences = string.Empty;
            foreach ((string name, (int X, int Y) tile) in new[] { ("wall", this.Wall), ("door", this.Door), ("jamb", this.Jamb), ("plot", this.Plot) })
            {
                string server = Structure(this.World.Chunks, tile);
                string client = Structure(this.Client.ChunkWorld, tile);
                if (server != client)
                {
                    differences += $"{name}: server {server}, client {client}; ";
                }
            }

            // Anchor, rotation and floor beneath of every tile, which the structure push does not carry.
            foreach ((string name, (int X, int Y) tile) in new[] { ("wall", this.Wall), ("door", this.Door), ("jamb", this.Jamb), ("plot", this.Plot) })
            {
                string server = Record(this.World.Chunks, tile);
                string client = Record(this.Client.ChunkWorld, tile);
                if (server != client)
                {
                    differences += $"{name} record: server {server}, client {client}; ";
                }
            }

            bool serverSite = this.World.Chunks.SiteBook.TryGetSiteAt(this.Site.X, this.Site.Y, out _, out _, out _);
            bool clientSite = this.Client.ChunkWorld.SiteBook.TryGetSiteAt(this.Site.X, this.Site.Y, out _, out _, out _);
            if (serverSite != clientSite)
            {
                differences += $"site: server {serverSite}, client {clientSite}; ";
            }

            string serverTree = Tree(this.World.Chunks, _tree);
            string clientTree = Tree(this.Client.ChunkWorld, _tree);
            if (serverTree != clientTree)
            {
                differences += $"tree: server {serverTree}, client {clientTree}; ";
            }

            bool planted = this.World.Chunks.Buildings.TryGetStructure(this.Plot.X, this.Plot.Y, out _);
            bool clientPlot = this.Client.Farming.Plots!.TryGet(this.Plot.X, this.Plot.Y, 0d, out FarmPlotView view);
            if (planted != clientPlot)
            {
                differences += $"crop: server plot {planted}, client plot {clientPlot} {view.Crop}; ";
            }

            return differences;
        }

        private static string Structure(ChunkWorld2D world, (int X, int Y) tile) =>
            world.Buildings.TryGetStructure(tile.X, tile.Y, out StructureTile found) && !found.IsDestroyed
                ? $"{found.Type}/{found.DoorState}"
                : "none";

        private static string Record(ChunkWorld2D world, (int X, int Y) tile) =>
            world.Records.TryGetRecord(tile.X, tile.Y, out StructureRecord record) ? record.ToString() : "none";

        private static float Durability(ChunkWorld2D world, (int X, int Y) tile) =>
            world.Props.TryGetPropAt(tile.X, tile.Y, out MapProp prop) ? prop.Destructibility.CurrentDurability : 0f;

        private static string Tree(ChunkWorld2D world, (int X, int Y) tile) =>
            world.Props.TryGetPropAt(tile.X, tile.Y, out MapProp prop)
                ? $"{prop.Destructibility.IsDestroyed}/{prop.GrowthStage}"
                : "none";

        private static (int X, int Y) FindBareChunkGround(AuthoritativeWorld world, int chunkX, int chunkY)
        {
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    world.Chunks.UpdateAroundPosition(
                        new Vector2((chunkX + dx + 0.5f) * Chunk2D.Size * 32f, (chunkY + dy + 0.5f) * Chunk2D.Size * 32f), chunkRadius: 0, evictionRadius: 16);
                    if ((!world.Chunks.TryGetDelta(chunkX + dx, chunkY + dy, out ChunkDelta? delta) || delta!.IsEmpty) &&
                        TryFindOpenGround(world, chunkX + dx, chunkY + dy, out (int X, int Y) spot))
                    {
                        return spot;
                    }
                }
            }

            throw new InvalidOperationException("No bare chunk near the spawn.");
        }

        private static (int X, int Y) FindOpenGround(AuthoritativeWorld world, int chunkX, int chunkY) =>
            TryFindOpenGround(world, chunkX, chunkY, out (int X, int Y) spot) ? spot : throw new InvalidOperationException("No open ground near the spawn.");

        /// <summary>A spot in the chunk where the four tiles and the builder's row beside them hold no prop.</summary>
        private static bool TryFindOpenGround(AuthoritativeWorld world, int chunkX, int chunkY, out (int X, int Y) spot)
        {
            for (int y = 6; y < Chunk2D.Size - 8; y++)
            {
                for (int x = 6; x < Chunk2D.Size - 8; x++)
                {
                    spot = ((chunkX * Chunk2D.Size) + x, (chunkY * Chunk2D.Size) + y);
                    bool open = true;
                    for (int dy = -2; dy <= 3 && open; dy++)
                    {
                        for (int dx = -1; dx <= 3 && open; dx++)
                        {
                            open = !world.Chunks.Props.TryGetPropAt(spot.X + dx, spot.Y + dy, out _);
                        }
                    }

                    if (open)
                    {
                        return true;
                    }
                }
            }

            spot = default;
            return false;
        }

        private (int X, int Y) FindTree(int chunkX, int chunkY)
        {
            for (int y = 4; y < Chunk2D.Size - 4; y++)
            {
                for (int x = 4; x < Chunk2D.Size - 4; x++)
                {
                    (int X, int Y) tile = ((chunkX * Chunk2D.Size) + x, (chunkY * Chunk2D.Size) + y);
                    if (Math.Abs(tile.X - _x) > 3 && this.World.Chunks.Props.TryGetPropAt(tile.X, tile.Y, out MapProp prop) && MapProp.IsTree(prop.Type))
                    {
                        return tile;
                    }
                }
            }

            throw new InvalidOperationException("No tree near the spawn.");
        }

        private void Enter(ulong connection, string name, bool creative)
        {
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            bag.SetSlot(0, new ItemSlot((ushort)this.Client.Items.Rules.ItemCatalog.ResolveId("iron_axe"), 1, Durability: 1000));
            bag.SetSlot(1, new ItemSlot((ushort)this.Client.Items.Rules.ItemCatalog.ResolveId("wheat_seed"), 8));
            this.World.TryEnterWorld(connection, new CharacterRecord(
                Guid.NewGuid(), Guid.NewGuid(), name, 100UL, default, (_x + 1.5f) * 32f, (_y + 1.5f) * 32f, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch,
                Flags: CharacterTraits.StarterLoadoutGranted | (creative ? CharacterTraits.CreativeMode : default))).Status.Should().Be(OpStatus.Ok);
        }

        /// <summary>Puts both builders back beside the tiles: the world's monsters may have pushed them off.</summary>
        private async Task GatherBuildersAsync()
        {
            Vector2 beside = new((_x + 1.5f) * 32f, (_y + 1.5f) * 32f);
            this.World.Simulation.EnqueueCommand(SimulationCommand.Teleport(this.PlayerOf(Builder).Entity, beside));
            this.World.Simulation.EnqueueCommand(SimulationCommand.Teleport(this.PlayerOf(Settler).Entity, beside));
            await this.StepAsync(2).ConfigureAwait(true);
        }

        private PlayerState PlayerOf(ulong connection)
        {
            this.World.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        private PlayerState HeroState()
        {
            foreach (System.Collections.Generic.KeyValuePair<ulong, PlayerState> pair in this.World.Players)
            {
                if (pair.Key != Builder && pair.Key != Settler)
                {
                    return pair.Value;
                }
            }

            throw new InvalidOperationException("The hero is not in the world.");
        }

        private async Task StepAsync(int ticks) => await _hero.StepAsync(ticks).ConfigureAwait(true);

        private async Task<T> RunAsync<T>(Task<T> command)
        {
            _ = await _hero.StepUntilAsync(() => command.IsCompleted).ConfigureAwait(true);
            return await command.ConfigureAwait(true);
        }

        private async Task PlaceAsync((int X, int Y) tile, StructureKind kind)
        {
            // A wandering monster on the tile refuses the placement until it moves on.
            OpStatus placed = this.World.TryPlaceStructure(Builder, tile.X, tile.Y, kind).Status;
            for (int attempt = 0; attempt < 60 && placed != OpStatus.Ok; attempt++)
            {
                await this.StepAsync(10).ConfigureAwait(true);
                await this.GatherBuildersAsync().ConfigureAwait(true);
                placed = this.World.TryPlaceStructure(Builder, tile.X, tile.Y, kind).Status;
            }

            placed.Should().Be(OpStatus.Ok, "a {0} goes on {1}", kind, tile);
            (await _hero.StepUntilAsync(() => this.World.Chunks.Buildings.TryGetStructure(tile.X, tile.Y, out StructureTile built) && built.Type == kind).ConfigureAwait(true))
                .Should().BeTrue($"the {kind} is built");
        }

        private async Task DemolishAsync((int X, int Y) tile)
        {
            this.World.TryDemolishStructure(Builder, tile.X, tile.Y).Status.Should().Be(OpStatus.Ok);
            (await _hero.StepUntilAsync(() => !this.World.Chunks.Buildings.TryGetStructure(tile.X, tile.Y, out _) &&
                        !this.World.Chunks.SiteBook.TryGetSiteAt(tile.X, tile.Y, out _, out _, out _)).ConfigureAwait(true))
                .Should().BeTrue($"the tile {tile} is cleared");
        }

        private async Task FellTreeAsync()
        {
            PlayerState builder = this.PlayerOf(Builder);
            Vector2 before = this.World.Simulation.Entities.GetTransform(builder.Entity).Position;

            // The side of the tree with a clear line to it depends on the ground, so try each.
            (int X, int Y)[] sides = [(0, 1), (0, -1), (1, 0), (-1, 0)];
            this.World.TrySelectHotbarSlot(Builder, 0).Should().Be(OpStatus.Ok);
            string standing = Tree(this.World.Chunks, _tree);
            for (int i = 0; i < 40 && Tree(this.World.Chunks, _tree) == standing; i++)
            {
                (int dx, int dy) = sides[i / 10 % sides.Length];
                Vector2 side = new((_tree.X + dx + 0.5f) * 32f, (_tree.Y + dy + 0.5f) * 32f);
                this.World.Simulation.EnqueueCommand(SimulationCommand.Teleport(builder.Entity, side));
                await this.StepAsync(2).ConfigureAwait(true);
                _ = this.World.TryHarvestProp(Builder, _tree.X, _tree.Y);
                await this.StepAsync(10).ConfigureAwait(true);
            }

            this.World.Simulation.EnqueueCommand(SimulationCommand.Teleport(builder.Entity, before));
            await this.StepAsync(2).ConfigureAwait(true);
        }
    }
}
