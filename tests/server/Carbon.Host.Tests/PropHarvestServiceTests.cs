// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using System.Linq;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Application.World.Construction.Damage;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Players;
using Carbon.Application.World.Props;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common.Characters;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class PropHarvestServiceTests
{
    private const float TileSize = 32f;
    private const ulong Seed = 1337UL;

    [Fact]
    public void Strike_UntilThePropBreaks_MarksTheChunkDirtyDropsItsHarvestAndGrantsExperience()
    {
        Harness h = new();
        (int tx, int ty, MapProp prop) = h.FindDestructibleProp();
        ItemSlot strongestTool = h.StrongestToolFor(prop);

        PropStrikeOutcome last = default;
        for (int i = 0; i < 200 && !last.Prop.Destructibility.IsDestroyed; i++)
        {
            _ = h.Chunks.Props.TryGetPropAt(tx, ty, out MapProp current);
            last = h.Strikes.Strike(h.Player, tx, ty, in current, in strongestTool, out _);
            last.Damaged.Should().BeTrue("the strongest tool always damages a destructible prop");
        }

        last.Prop.Destructibility.IsDestroyed.Should().BeTrue();
        last.Revision.Should().BeGreaterThan(0U);
        h.DirtyChunks.Should().NotBeEmpty();
        h.ExperienceGrants.Should().ContainSingle().Which.Should().BeGreaterThan(0U);
    }

    [Fact]
    public void Strike_WithBareHandsOnAToughProp_IsBlockedAndChangesNothing()
    {
        Harness h = new();
        (int tx, int ty, MapProp prop) = h.FindDestructibleProp(minimumTier: 2);

        PropStrikeOutcome strike = h.Strikes.Strike(h.Player, tx, ty, in prop, ItemSlot.Empty, out ItemSlot? wear);

        strike.Damaged.Should().BeFalse();
        strike.Prop.Should().Be(prop);
        wear.Should().BeNull("bare hands do not wear");
        h.DirtyChunks.Should().BeEmpty();
        h.ExperienceGrants.Should().BeEmpty();
    }

    [Fact]
    public void SwingAtWorld_WearingTheTool_QueuesTheWornSlot()
    {
        Harness h = new();
        (int tx, int ty, MapProp prop) = h.FindDestructibleProp();
        Vector2 centre = new((tx + 0.5f) * TileSize, (ty + 0.5f) * TileSize);
        h.Simulation.Entities.SetTransform(h.Player.Entity, new Transform2D(centre));
        h.Player.PendingAttackAim = centre;
        ItemSlot tool = h.StrongestToolFor(prop);
        h.Player.Inventory.SetSlot(h.Player.Session.SelectedHotbarSlot, in tool);

        h.Swing.SwingAtWorld(h.Player, centre, Vector2.UnitX, in tool);

        h.Outbound.Pending.SlotChanges.Should().ContainSingle();
    }

    [Theory]
    [InlineData(900UL, true)]
    [InlineData(0UL, false)]
    public void Strike_BreakingTheProp_SchedulesItsConfiguredRegrowth(ulong delayTicks, bool comesBack)
    {
        Harness h = new();
        (int tx, int ty, MapProp prop) = h.FindDestructibleProp(category: PropCategory.Flora);
        h.RegrowAfter(prop.Type, delayTicks);
        ItemSlot tool = h.StrongestToolFor(prop);

        PropStrikeOutcome last = default;
        for (int i = 0; i < 200 && !last.Prop.Destructibility.IsDestroyed; i++)
        {
            _ = h.Chunks.Props.TryGetPropAt(tx, ty, out MapProp current);
            last = h.Strikes.Strike(h.Player, tx, ty, in current, in tool, out _);
        }

        last.Prop.Destructibility.IsDestroyed.Should().BeTrue();
        h.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(tx), Chunk2D.ToChunkCoord(ty), out ChunkDelta? delta).Should().BeTrue();
        bool scheduled = delta!.Props.TryGetRespawnTick(Chunk2D.ToLocalCoord(tx), Chunk2D.ToLocalCoord(ty), out ulong at);
        scheduled.Should().Be(comesBack, "the regrowth delay comes from props.json, 0 meaning never");
        if (comesBack)
        {
            at.Should().Be(100UL + delayTicks, "the prop comes back the configured ticks after it broke");
        }
    }

    [Fact]
    public void Strike_WithAxeMastery_SpeedsUpTreeFellingComparedToRankZero()
    {
        Harness hBase = new();
        Harness hMaster = new();
        (int tx, int ty, MapProp prop) = hBase.FindDestructibleProp(minimumTier: 1, trees: true);
        ItemSlot axe = hBase.StrongestToolFor(prop);
        hMaster.Player.Progression.SetSkillRank(SkillCatalog.AxeMasteryId, 5);

        int baseStrikes = 0;
        PropStrikeOutcome baseOutcome = default;
        while (baseStrikes < 200 && !baseOutcome.Prop.Destructibility.IsDestroyed)
        {
            _ = hBase.Chunks.Props.TryGetPropAt(tx, ty, out MapProp current);
            baseOutcome = hBase.Strikes.Strike(hBase.Player, tx, ty, in current, in axe, out _);
            baseStrikes++;
        }

        int masterStrikes = 0;
        PropStrikeOutcome masterOutcome = default;
        while (masterStrikes < 200 && !masterOutcome.Prop.Destructibility.IsDestroyed)
        {
            _ = hMaster.Chunks.Props.TryGetPropAt(tx, ty, out MapProp current);
            masterOutcome = hMaster.Strikes.Strike(hMaster.Player, tx, ty, in current, in axe, out _);
            masterStrikes++;
        }

        baseOutcome.Prop.Destructibility.IsDestroyed.Should().BeTrue();
        masterOutcome.Prop.Destructibility.IsDestroyed.Should().BeTrue();
        masterStrikes.Should().BeLessThan(baseStrikes, "AxeMastery rank 5 doubles chopping speed (+100%)");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Strike_FellingAMatureTree_RollsItsHarvestBonus(bool treesHaveBonus)
    {
        using System.IO.Stream stream = typeof(PropHarvestTable).Assembly.GetManifestResourceStream(PropRegrowthRules.EmbeddedResourceName)!;
        using System.IO.StreamReader reader = new(stream);
        string props = reader.ReadToEnd();
        if (treesHaveBonus)
        {
            // Every tree gets a certain coconut, whichever tree the seeded world puts nearest.
            props = props.Replace(
                "{ \"item\": \"wood_log\", \"xp\": 15 }",
                "{ \"item\": \"wood_log\", \"xp\": 15, \"bonus\": { \"item\": \"coconut\", \"chance\": 1, \"quantity\": 1 } }",
                StringComparison.Ordinal);
        }

        Harness h = new() { Harvest = PropHarvestTable.LoadFromJson(props) };
        (int tx, int ty, MapProp tree) = h.FindDestructibleProp(minimumTier: 1, trees: true);
        h.Harvest.TryGet(tree.Type, out PropHarvestRule rule).Should().BeTrue();
        ItemSlot axe = h.StrongestToolFor(tree);

        PropStrikeOutcome last = default;
        for (int i = 0; i < 200 && last.Prop.GrowthStage != TreeGrowthStage.Stump; i++)
        {
            _ = h.Chunks.Props.TryGetPropAt(tx, ty, out MapProp current);
            last = h.Strikes.Strike(h.Player, tx, ty, in current, in axe, out _);
        }

        last.Prop.GrowthStage.Should().Be(TreeGrowthStage.Stump, "a felled mature tree leaves a stump");
        uint coconut = h.Rules.ItemCatalog.ResolveId("coconut");
        bool expected = treesHaveBonus || rule.BonusItemCode == "coconut";
        h.DroppedItemIds().Contains(coconut).Should().Be(expected, $"a felled {tree.Type} drops a coconut only when its harvest entry has that bonus");
    }

    [Fact]
    public void Broke_WithNobodyToCredit_StillDropsTheYield()
    {
        Harness h = new();
        (int tx, int ty, MapProp prop) = h.FindDestructibleProp(minimumTier: 1, category: PropCategory.Mineral);
        MapProp broken = prop with { Destructibility = prop.Destructibility.ApplyDamage(float.MaxValue) };

        _ = h.Breaking.Broke(breaker: null, tx, ty, in prop, in broken);

        h.DroppedItemIds().Should().NotBeEmpty("what falls out lies there for anyone");
        h.ExperienceGrants.Should().BeEmpty("nobody broke it");
    }

    [Theory]
    [InlineData(MapPropKind.GreatRock, 1)]
    [InlineData(MapPropKind.Boulder, 0)]
    public void Broke_OpensAGreatRockAndNoOtherProp(MapPropKind kind, int opened)
    {
        Harness h = new();
        (int tx, int ty, MapProp mineral) = h.FindDestructibleProp(category: PropCategory.Mineral);
        MapProp before = mineral with { Type = kind };

        _ = h.Breaking.Broke(h.Player, tx, ty, in before, before with { Destructibility = before.Destructibility.ApplyDamage(float.MaxValue) });

        h.GreatRocks.Opened.Should().HaveCount(opened);
    }

    [Fact]
    public void Broke_TheSameRockTwice_PaysOnce()
    {
        Harness h = new();
        (int tx, int ty, MapProp mineral) = h.FindDestructibleProp(category: PropCategory.Mineral);
        MapProp rock = mineral with { Type = MapPropKind.GreatRock };
        MapProp broken = rock with { Destructibility = rock.Destructibility.ApplyDamage(float.MaxValue) };
        _ = h.Breaking.Broke(h.Player, tx, ty, in rock, in broken);
        int lying = h.DroppedItemIds().Count;

        _ = h.Breaking.Broke(h.Player, tx, ty, in broken, in broken);

        h.GreatRocks.Opened.Should().ContainSingle();
        h.DroppedItemIds().Should().HaveCount(lying);
        h.ExperienceGrants.Should().ContainSingle();
    }

    [Fact]
    public void Strike_UntilAGreatRockBreaks_ItPaysOnceAndNoSwingFindsIt()
    {
        CavernWorldGenerator caverns = new(Seed);
        Harness h = new(caverns);
        (int tx, int ty, MapProp rock) = h.FindGreatRock(caverns);
        ItemSlot pick = h.StrongestToolFor(rock);
        for (int i = 0; i < 400 && h.GreatRocks.Opened.Count == 0; i++)
        {
            _ = h.Chunks.Props.TryGetPropAt(tx, ty, out MapProp current);
            _ = h.Strikes.Strike(h.Player, tx, ty, in current, in pick, out _);
        }

        h.GreatRocks.Opened.Should().ContainSingle();
        h.Reach.TryGetStandingProp(tx, ty, out _).Should().BeFalse("no swing finds what is broken, so it pays once");
        h.ExperienceGrants.Should().ContainSingle();
    }

    [Fact]
    public void ACrackedWall_TakesNothingFromAnyPick_CostsItNothing_AndIsToldAsItStands()
    {
        Harness h = new();
        (int tx, int ty, MapProp wall) = h.LayCrackedWall(4, 4);
        Vector2 centre = new((tx + 0.5f) * TileSize, (ty + 0.5f) * TileSize);
        h.Simulation.Entities.SetTransform(h.Player.Entity, new Transform2D(centre));
        h.Player.PendingAttackAim = centre;
        ItemSlot pick = h.StrongestToolFor(wall);
        h.Player.Inventory.SetSlot(h.Player.Session.SelectedHotbarSlot, in pick);

        PropStrikeOutcome strike = h.Strikes.Strike(h.Player, tx, ty, in wall, in pick, out ItemSlot? wear);
        h.Swing.SwingAtWorld(h.Player, centre, Vector2.UnitX, in pick);

        strike.Damaged.Should().BeFalse("only a blast brings it down");
        wear.Should().BeNull();
        h.Outbound.Pending.SlotChanges.Should().BeEmpty();
        h.DirtyChunks.Should().BeEmpty();
        h.Outbound.Pending.PropChanges.Should().ContainSingle().Which.Durability.Should().Be(wall.Destructibility.MaxDurability);
    }

    [Fact]
    public void ACrackedWall_IsClearedByACreativeStrike_AsEverythingIs()
    {
        Harness h = new();
        (int tx, int ty, MapProp wall) = h.LayCrackedWall(4, 4);
        h.Player.SourceCharacter = h.Player.SourceCharacter with { Flags = h.Player.SourceCharacter.Flags | CharacterTraits.CreativeMode };

        PropStrikeOutcome strike = h.Strikes.Strike(h.Player, tx, ty, in wall, ItemSlot.Empty, out _);

        strike.Damaged.Should().BeTrue();
        strike.Prop.Destructibility.IsDestroyed.Should().BeTrue();
    }

    private sealed class Harness
    {
        private readonly WorldTables _tables = TestTables.Of(ItemRules.LoadShippedDefaults());
        private readonly NetworkIds _ids = new(8000UL);

        public Harness(IWorldGenerator? generator = null)
        {
            this.Chunks = new ChunkWorld2D(generator ?? new ProceduralWorldGenerator(Seed), TileSize, 0.0008f);
            GroundLootRig loot = new(this.Simulation, _tables, _ids, TestClock.At(100UL));
            this.Loot = loot.Book;
            BuildingRig building = new(this.Chunks, this.Simulation, _tables, TileSize, this.Outbound, this.DirtyChunks, loot);
            this.Reach = new PropSwingTarget(this.Chunks, TileSize, (_, _, _) => true);
            PropDamage damage = new(this.Chunks, _tables, TestClock.At(100UL), 30, this.DirtyChunks);
            this.Breaking = new PropBreaking(
                damage,
                _tables,
                new PropHarvestReward(_ => { }, _ => { }, (_, xp) => this.ExperienceGrants.Add(xp)),
                new PropYieldOnGround(_tables, TestGameplayEntropy.Create(Seed), TestClock.At(100UL), loot.Drops, TileSize, _ => 1f),
                this.GreatRocks);
            this.Strikes = new PropStrikeService(
                damage,
                _tables,
                new EquipmentWearService(_tables, this.Outbound, new BagReplicator(this.Outbound), new RecordingCharacterChanges(), new NoWornGear()),
                this.Breaking,
                this.Motherlodes);
            this.Swing = new PropSwing(
                this.Simulation,
                this.Reach,
                new PropBlow(this.Strikes, new PropChangeNotice(this.Outbound, (_, _) => (0, 1), (_, _) => { }), new BagReplicator(this.Outbound)),
                new PropChangeNotice(this.Outbound, (_, _) => (0, 1), (_, _) => { }),
                building.Blows);

            ConnectedPlayerSession session = new(9UL, Guid.NewGuid(), Guid.NewGuid(), "Tester", 900UL, 0, 0);
            CharacterRecord character = new(
                session.CharacterId, session.AccountId, "Tester", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);
            this.Player = new PlayerState(session, this.Simulation.SpawnNetworkEntity(900UL, Vector2.Zero, 7f), character, new InventoryContainer(4));
        }

        public ItemRules Rules => _tables.ItemRules;

        public RecordingMotherlodeBlows Motherlodes { get; } = new();

        public RecordingGreatRocks GreatRocks { get; } = new();

        public PropHarvestTable Harvest
        {
            get => _tables.PropHarvest;
            init => _tables.SwapPropHarvest(value);
        }

        public GroundLootBook Loot { get; private set; } = null!;

        public List<uint> DroppedItemIds()
        {
            List<uint> ids = [];
            for (ulong id = 8001UL; id <= _ids.Last; id++)
            {
                if (this.Loot.TryGet(id, out GroundDrop entry))
                {
                    ids.Add(entry.Item.ItemId);
                }
            }

            return ids;
        }

        /// <summary>Runs the harness on rules under which a destroyed <paramref name="type"/> comes back after the ticks (0 = never).</summary>
        public void RegrowAfter(MapPropKind type, ulong delayTicks)
        {
            string listed = delayTicks == 0UL
                ? string.Empty
                : $"\"{JsonNamingPolicy.CamelCase.ConvertName(type.ToString())}\": {delayTicks / 30UL}";
            string json = $$"""
                {
                  "unseenWithinTiles": 64,
                  "blockedRetrySeconds": 2,
                  "regrowSeconds": { {{listed}} },
                  "trees": {
                    "deferWithinTiles": 0,
                    "stump": { "seconds": 6, "durability": 30, "yield": 1, "saplingChance": 0.5 },
                    "sapling": { "seconds": 4, "durability": 10, "yield": 0 },
                    "young": { "seconds": 20, "durabilityShare": 0.5, "yield": 2 },
                    "mature": { "yield": 3, "saplingChance": 0.2 },
                    "dig": { "bareHandDamage": 4, "axeEfficiency": 0.5 }
                  }
                }
                """;
            _tables.SwapPropRegrowth(PropRegrowthRules.LoadFromJson(json));
        }

        public WorldSimulation Simulation { get; } = new();

        public ChunkWorld2D Chunks { get; }

        public OutboundTickBuffer Outbound { get; } = new();

        public HashSet<long> DirtyChunks { get; } = [];

        public List<uint> ExperienceGrants { get; } = [];

        public PropStrikeService Strikes { get; }

        public PropBreaking Breaking { get; }

        public PropSwingTarget Reach { get; }

        public PropSwing Swing { get; }

        public PlayerState Player { get; }

        public (int TileX, int TileY, MapProp Prop) FindDestructibleProp(byte minimumTier = 0, bool trees = false, PropCategory? category = null)
        {
            for (int r = 0; r <= 96; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == r &&
                            this.Chunks.Props.TryGetPropAt(dx, dy, out MapProp prop) &&
                            prop.Destructibility.IsDestructible &&
                            !prop.Destructibility.IsDestroyed &&
                            prop.Destructibility.HarvestTier >= minimumTier &&
                            MapProp.IsTree(prop.Type) == trees &&
                            (category is null || prop.Category == category))
                        {
                            return (dx, dy, prop);
                        }
                    }
                }
            }

            throw new InvalidOperationException("The seeded world has no matching prop near the origin.");
        }

        public (int TileX, int TileY, MapProp Prop) LayCrackedWall(int tileX, int tileY)
        {
            Chunk2D chunk = this.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY));
            _ = chunk.Props.RemoveAll(static _ => true);
            MapProp wall = MapProp.Create(
                MapPropKind.CrackedWall,
                new PropSite((Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY)), new Vector2((tileX + 0.5f) * TileSize, (tileY + 0.5f) * TileSize)),
                18f,
                isSolid: true,
                default);
            chunk.Props.Add(wall);
            return (tileX, tileY, wall);
        }

        public (int TileX, int TileY, MapProp Prop) FindGreatRock(CavernWorldGenerator caverns)
        {
            CaveEntranceSite site = Enumerable.Range(0, 64)
                .Select(i => caverns.Caves.GetCell((i % 8) - 4, (i / 8) - 4))
                .First(cell => cell.Exists);
            for (int ty = site.TileY - 48; ty < site.TileY + 48; ty++)
            {
                for (int tx = site.TileX - 48; tx < site.TileX + 48; tx++)
                {
                    _ = this.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(tx), Chunk2D.ToChunkCoord(ty));
                    if (this.Chunks.Props.TryGetPropAt(tx, ty, out MapProp prop) && prop.Type == MapPropKind.GreatRock)
                    {
                        return (tx, ty, prop);
                    }
                }
            }

            throw new InvalidOperationException("The pocket holds no great rock.");
        }

        public ItemSlot StrongestToolFor(MapProp prop)
        {
            ItemSlot best = ItemSlot.Empty;
            float bestDamage = 0f;
            ToolTargetKind kind = prop.Category == PropCategory.Mineral ? ToolTargetKind.Mineral : ToolTargetKind.Flora;
            foreach (ItemArchetype item in this.Rules.Items.All)
            {
                ItemSlot candidate = new(item.Id, 1, Durability: item.MaxDurability);
                PropStrikeEvaluation eval = ToolUsagePolicy.EvaluatePropStrike(this.Rules, in candidate, kind, prop.Destructibility.HarvestTier);
                if (eval.Outcome == ToolStrikeOutcome.Optimal && eval.Damage > bestDamage)
                {
                    best = candidate;
                    bestDamage = eval.Damage;
                }
            }

            return best.IsEmpty ? throw new InvalidOperationException("No shipped tool fits the prop.") : best;
        }
    }
}
